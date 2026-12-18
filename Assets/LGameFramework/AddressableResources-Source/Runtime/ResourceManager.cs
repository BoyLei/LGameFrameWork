using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>装配加载后端并协调资源请求、借还和释放流程。</summary>
    /// <remarks>
    /// 所有 API 仅限 Unity 主线程。宿主驱动共享池服务和资源服务，并在停止业务后关闭服务。
    /// Owner 仅保护异步请求，业务负责归还已交付资源。
    /// </remarks>
    public sealed partial class ResourceManager : ServiceModule<ResourceManager>
    {
        /// <summary>由宿主初始化资源服务并创建池节点，逐地址预热由首次 Tick 发起。</summary>
        /// <param name="host">由调用方持有的跨场景宿主，服务运行期间保持存活。</param>
        /// <param name="configuration">服务本次启动使用的资源与池参数。</param>
        /// <remarks>宿主应先启动池服务和回收工厂。</remarks>
        public static ResourceManager Init(Transform host, ResourceConfiguration configuration)
        {
            ResourceManager service = Instance;
            service.Initialize(host, configuration);
            return service;
        }

        public ResourceManager()
        {
            hasPendingRequests = pendingRequests.ContainsKey;
        }

        private void Initialize(Transform host, ResourceConfiguration configuration)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            poolManager = PoolManager.Instance;
            runtime = new ResourceRuntime(RecycleFactory.Instance);
            poolCleanupIndex = 0;
            lastPoolCleanupFrame = -1;
            PrefabIdleSeconds = configuration.PrefabIdleSeconds;
            AssetIdleSeconds = configuration.AssetIdleSeconds;
            DefaultPoolInstanceIdleSeconds = configuration.DefaultPoolInstanceIdleSeconds;
            DefaultPoolCapacity = configuration.DefaultPoolCapacity;
            ScanBudget = configuration.ScanBudget;
            DestroyBudget = configuration.DestroyBudget;
            EntryBudget = configuration.EntryBudget;

            try
            {
                var prewarms = new List<ResourceConfiguration.Pool>();
                foreach (ResourceConfiguration.Pool pool in configuration.Pools)
                {
                    if (resourcePools.ContainsKey(pool.Address))
                    {
                        throw new ArgumentException("Duplicate pool address: " + pool.Address, nameof(configuration));
                    }

                    ApplyPoolConfiguration(pool.Address, pool.Capacity, pool.IdleSeconds);
                    if (pool.PrewarmCount < 0 || pool.PrewarmCount > pool.Capacity)
                    {
                        throw new ArgumentException("Pool prewarm count must be between zero and capacity: " + pool.Address, nameof(configuration));
                    }

                    if (pool.PrewarmCount > 0)
                    {
                        prewarms.Add(pool);
                    }
                }

                startupPrewarms = prewarms.ToArray();
                InitializeRoots(host);
            }
            catch
            {
                ReleaseOwnedPools(runtime);
                DestroyOwnedRoots();
                startupPrewarms = null;
                runtime = null;
                poolManager = null;
                throw;
            }
        }

        /// <summary>设置指定地址的池容量和清理阈值。可以调整已有池。预热由 Prewarm 单独发起。</summary>
        /// <param name = "address">稳定的 Prefab 地址。</param>
        /// <param name = "capacity">非负的空闲库存容量，超额由清理入口处理。0 表示后续归还时直接销毁。</param>
        /// <param name = "ttlSeconds">空闲秒数。-1 继承全局默认，其他值必须非负且有限。</param>
        public void ConfigurePool(string address, int capacity, float ttlSeconds = GameObjectPool.InheritIdleSeconds)
        {
            EnsureRunning();
            ApplyPoolConfiguration(address, capacity, ttlSeconds);
        }

        private void ApplyPoolConfiguration(string address, int capacity, float ttlSeconds)
        {
            ValidateAddress(address);
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            if (ttlSeconds != GameObjectPool.InheritIdleSeconds &&
                (ttlSeconds < 0 || float.IsNaN(ttlSeconds) || float.IsInfinity(ttlSeconds)))
            {
                throw new ArgumentOutOfRangeException(nameof(ttlSeconds));
            }

            GameObjectPool pool = GetOrCreateGameObjectPool(address);
            pool.Capacity = capacity;
            pool.IdleSeconds = ttlSeconds == GameObjectPool.InheritIdleSeconds ? DefaultPoolInstanceIdleSeconds : ttlSeconds;
        }

        /// <summary>加载或复用 Prefab 实例，在 Addressables 完成回调中交付结果。</summary>
        /// <param name = "address">Prefab 地址。</param>
        /// <param name = "callback">成功后业务负责 Recycle；失败交付空实例凭证及 Result.Error。</param>
        /// <param name = "owner">仅检查存活，不自动回收实例；销毁或取消后不回调。</param>
        public RequestHandle Spawn(string address, Action<Result<SpawnedInstance>> callback, UObject owner = null)
        {
            return BeginSpawn(address, callback, owner, activateOnDelivery: true);
        }

        /// <summary>借出未激活的 Prefab 实例，由调用方在准备完成后决定是否激活。</summary>
        /// <remarks>仅改变借出时的激活行为；成功后调用方仍负责按原协议 Recycle。</remarks>
        public RequestHandle SpawnInactive(string address, Action<Result<SpawnedInstance>> callback, UObject owner = null)
        {
            return BeginSpawn(address, callback, owner, activateOnDelivery: false);
        }

        private RequestHandle BeginSpawn(
            string address, Action<Result<SpawnedInstance>> callback, UObject owner, bool activateOnDelivery)
        {
            EnsureRunning();
            ValidateAddress(address);
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            var key = (address, typeof(GameObject));
            return BeginLoad<GameObject, SpawnedInstance>(key, owner,
                (request, handle) => CompleteSpawn(request, address, handle, callback, activateOnDelivery), callback);
        }

        /// <summary>同步尝试借出池内有效实例，不加载资源或创建实例。</summary>
        /// <remarks>成功后业务负责 Recycle。不存在可用实例时返回 false。</remarks>
        public bool TrySpawn(string address, out SpawnedInstance instance)
        {
            EnsureRunning();
            ValidateAddress(address);
            instance = default;
            GameObject gameObject = TakePooledInstance(address);
            if (gameObject == null)
            {
                return false;
            }

            try
            {
                instance = BorrowInstanceForDelivery(gameObject, activateOnDelivery: true);
                if (runtime == null || instance.GameObject == null)
                {
                    BeginDestroy(runtime, gameObject);
                    instance = default;
                    return false;
                }

                return true;
            }
            catch
            {
                BeginDestroy(runtime, gameObject);
                throw;
            }
        }

        /// <summary>归还当前处于借出状态的实例并开始计算空闲时间。容量为零时安排销毁。</summary>
        /// <remarks>调用方在归还后结束对实例的使用。</remarks>
        /// <returns>实例属于本服务且成功归还时返回 true。</returns>
        public bool Recycle(SpawnedInstance instance)
        {
            if (runtime == null || !instance.TryBeginReturn(runtime, out GameObject gameObject, out string address))
            {
                return false;
            }

            if (gameObject == null)
            {
                BeginDestroy(runtime, gameObject);
                return false;
            }

            try
            {
                gameObject.SetActive(false);
                if (runtime == null)
                {
                    return true;
                }

                GameObjectPool pool = GetOrCreateGameObjectPool(address);
                if (gameObject != null && pool.Capacity != 0)
                {
                    gameObject.transform.SetParent(poolRoot, false);
                    if (runtime != null && gameObject != null && pool.Capacity != 0)
                    {
                        PutIdleInstance(pool, gameObject);
                        return true;
                    }
                }
            }
            catch
            {
                BeginDestroy(runtime, gameObject);
                throw;
            }

            BeginDestroy(runtime, gameObject);
            return true;
        }

        /// <summary>按帧新增预热实例，需要正容量；未配置时使用默认容量。取消保留已完成部分。</summary>
        /// <param name = "address">Prefab 地址。</param>
        /// <param name = "count">本请求新增数量，不是池目标数量，必须非负。</param>
        /// <param name = "callback">延迟反馈创建数量或失败；取消后不回调。</param>
        /// <param name = "owner">仅用于未完成请求的存活检查。</param>
        public RequestHandle Prewarm(string address, int count, Action<Result<int>> callback = null, UObject owner = null)
        {
            EnsureRunning();
            ValidateAddress(address);
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (GetPoolCapacity(address) == 0)
            {
                throw new InvalidOperationException("Prewarm requires a positive pool capacity");
            }

            var key = (address, typeof(GameObject));
            return BeginLoad<GameObject, int>(key, owner,
                (request, handle) => BeginPrewarm(request, key, handle, count, callback), callback);
        }

        /// <summary>立即摘除指定地址的空闲实例，随后按帧销毁。借出实例与请求继续有效。</summary>
        /// <param name="address">Prefab 地址。</param>
        public void ReleasePool(string address)
        {
            EnsureRunning();
            ValidateAddress(address);
            if (resourcePools.TryGetValue(address, out GameObjectPool pool))
            {
                pool.Release();
            }
        }

        /// <summary>立即摘除当前全部空闲实例，随后按帧销毁。之后归还的实例可以重新入池。</summary>
        public void ReleaseAllPools()
        {
            EnsureRunning();
            foreach (GameObjectPool pool in resourcePools.Values)
            {
                pool.Release();
            }
        }

        /// <summary>主动推进当前帧的空闲池清理，与 Tick 共用同一份帧预算。</summary>
        public void ReleaseExpiredPools()
        {
            EnsureRunning();
            ProcessPoolCleanup();
        }

        /// <summary>在调用当帧为超出容量或已过期的空闲实例提交销毁，不占用分帧预算。</summary>
        /// <remarks>也会处理已显式摘下的节点。资源引用在 Unity 确认销毁后扣减。</remarks>
        public void ReleaseExpiredPoolsImmediately()
        {
            EnsureRunning();
            double cutoff = CurrentTime;
            foreach (GameObjectPool pool in poolCleanupOrder)
            {
                SubmitPendingPoolReleases(runtime, pool);
                while (pool.TryTakeEvictable(cutoff, out GameObject instance))
                {
                    BeginDestroy(runtime, instance);
                }
            }
        }

        /// <summary>合并加载非 Prefab 资源，通过 Addressables 完成回调交付，每次成功交付配对一次 Release。</summary>
        /// <param name = "address">普通资源地址。</param>
        /// <param name = "callback">成功后业务持有一次使用引用；失败交付 null 及 Result.Error。</param>
        /// <param name = "owner">仅检查存活；销毁或取消未交付请求后不回调。</param>
        /// <typeparam name = "TAsset">具体资源类型，禁止 Object、GameObject、Component。</typeparam>
        public RequestHandle Load<TAsset>(string address, Action<Result<TAsset>> callback, UObject owner = null)
            where TAsset : UObject
        {
            EnsureRunning();
            ValidateAddress(address);
            if (typeof(GameObject).IsAssignableFrom(typeof(TAsset)) ||
                typeof(TAsset) == typeof(UObject) ||
                typeof(Component).IsAssignableFrom(typeof(TAsset)))
            {
                throw new ArgumentException("Load requires a specific non-GameObject type");
            }

            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            var key = (address, typeof(TAsset));
            return BeginLoad<TAsset, TAsset>(key, owner,
                (request, handle) => CompleteAssetLoad(request, key, handle, callback), callback);
        }

        /// <summary>归还一次普通资源使用引用；调用前业务应解除组件中的资源引用。</summary>
        /// <remarks>同对象的共享使用者必须自行配对，框架无法判断归还者身份。</remarks>
        /// <returns>没有匹配的成功交付记录时返回 false。</returns>
        public bool Release(UObject asset)
        {
            return runtime != null && runtime.ReleaseAssetDelivery(asset, CurrentTime);
        }

        /// <summary>停止接单，终止未交付请求，提交实例销毁并归还服务持有的句柄。</summary>
        /// <remarks>调用前先停用业务。销毁与底层加载由 Unity 继续执行。</remarks>
        public override void Release()
        {
            ResourceRuntime releasingRuntime = runtime;
            if (releasingRuntime == null)
            {
                return;
            }

            runtime = null;
            startupPrewarms = null;
            ReleasePendingRequests();
            // Get 可能已跳过失效的池节点，轮扫前账本仍为 Pooled；先处理账本，再注销池。
            while (releasingRuntime.LiveInstanceCount != 0)
            {
                GameObject instance = releasingRuntime.GetNextInstance();
                BeginDestroy(releasingRuntime, instance);
                releasingRuntime.UnregisterInstanceForRelease(instance);
            }

            ReleaseOwnedPools(releasingRuntime);
            DestroyOwnedRoots();
            releasingRuntime.ClearAssetDeliveries();
            poolManager = null;
            // 首个 Provider.Release 就可能重开服务，必须提前保护尚未轮到释放的旧键。
            startingLoads.UnionWith(releasingRuntime.ResourceKeys);
            while (releasingRuntime.TryTakeRemainingResource(out var key, out AsyncOperationHandle handle))
            {
                try
                {
                    ReleasePreviousLoad(key, handle);
                }
                catch (Exception exception)
                {
                    ExceptionService.Instance.Report(exception);
                }
            }
        }

        /// <summary>终结所有待处理请求，清除索引和预热队列，再归还当前不在栈上处理的请求。</summary>
        /// <remarks>处理中的请求由完成回调或预热推进的 finally 独占归还。</remarks>
        private void ReleasePendingRequests()
        {
            var releasing = new List<Request>();
            foreach (HashSet<Request> requests in pendingRequests.Values)
            {
                foreach (Request request in requests)
                {
                    releasing.Add(request);
                    try
                    {
                        request.DetachLoadCompletion?.Invoke();
                    }
                    catch (Exception exception)
                    {
                        ExceptionService.Instance.Report(exception);
                    }
                    finally
                    {
                        request.DetachLoadCompletion = null;
                        request.Finish();
                        request.IsProtected = false;
                    }
                }
            }

            pendingRequests.Clear();
            deferredRetries.Clear();
            prewarmRequests.Clear();
            foreach (Request request in releasing)
            {
                TryReturnRequest(request);
            }
        }
    }
}
