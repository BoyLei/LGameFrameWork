using System;
using System.Collections.Generic;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>装配加载后端并协调资源请求、借还和释放流程。</summary>
    /// <remarks>
    /// 所有 API 仅限 Unity 主线程。宿主负责驱动 Tick，并在停止业务后调用 Shutdown。
    /// Owner 仅保护异步请求，业务负责归还已交付资源。
    /// </remarks>
    public sealed partial class ResourceManager
    {
        /// <summary>Prefab 在实例引用归零后的缓存秒数。</summary>
        public float PrefabIdleSeconds { get; }

        /// <summary>普通资源在使用引用归零后的缓存秒数。</summary>
        public float AssetIdleSeconds { get; }

        /// <summary>空闲池实例的全局默认秒数。</summary>
        public float DefaultPoolInstanceIdleSeconds { get; }

        /// <summary>未配置地址的池容量。</summary>
        public int DefaultPoolCapacity { get; }

        /// <summary>每帧检查真实销毁状态的实例数量上限。</summary>
        public int ScanBudget { get; }

        /// <summary>每帧池清理发起的销毁数量上限。</summary>
        public int DestroyBudget { get; }

        /// <summary>每帧检查的资源缓存项数量上限。</summary>
        public int EntryBudget { get; }

        /// <summary>运行中尚未确认销毁的实例数量，包含池内与正在销毁的实例。关闭时清除追踪记录。</summary>
        public int LiveInstanceCount => runtime.LiveInstanceCount;

        /// <summary>应用配置并在宿主下创建池节点，逐地址预热由首次 Tick 发起。</summary>
        /// <param name="host">由调用方持有的跨场景宿主，服务运行期间保持存活。</param>
        /// <param name="configuration">服务本次启动使用的资源与池参数。</param>
        public ResourceManager(Transform host, ResourceConfiguration configuration)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            PrefabIdleSeconds = configuration.PrefabIdleSeconds;
            AssetIdleSeconds = configuration.AssetIdleSeconds;
            DefaultPoolInstanceIdleSeconds = configuration.DefaultPoolInstanceIdleSeconds;
            DefaultPoolCapacity = configuration.DefaultPoolCapacity;
            ScanBudget = configuration.ScanBudget;
            DestroyBudget = configuration.DestroyBudget;
            EntryBudget = configuration.EntryBudget;
            poolManager = new ObjectPoolManager(runtime, SubmitDestroy, DefaultPoolCapacity);

            var addresses = new HashSet<string>(StringComparer.Ordinal);
            var prewarms = new List<ResourceConfiguration.Pool>();
            foreach (ResourceConfiguration.Pool pool in configuration.Pools)
            {
                if (!addresses.Add(pool.Address))
                {
                    throw new ArgumentException("Duplicate pool address: " + pool.Address, nameof(configuration));
                }

                ConfigurePool(pool.Address, pool.Capacity, pool.IdleSeconds);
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
            try
            {
                InitializeRoots(host);
            }
            catch
            {
                DestroyOwnedRoots();
                throw;
            }
        }

        /// <summary>设置指定地址的池容量和清理阈值。可以调整已有池。预热由 Prewarm 单独发起。</summary>
        /// <param name = "address">稳定的 Prefab 地址。</param>
        /// <param name = "capacity">非负的空闲库存容量，超额由清理入口处理。0 表示后续归还时直接销毁。</param>
        /// <param name = "ttlSeconds">空闲秒数。-1 继承全局默认，其他值必须非负且有限。</param>
        public void ConfigurePool(string address, int capacity, float ttlSeconds = ObjectPoolManager.InheritIdleSeconds)
        {
            EnsureRunning();
            ValidateAddress(address);
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            if (ttlSeconds != ObjectPoolManager.InheritIdleSeconds &&
                (ttlSeconds < 0 || float.IsNaN(ttlSeconds) || float.IsInfinity(ttlSeconds)))
            {
                throw new ArgumentOutOfRangeException(nameof(ttlSeconds));
            }

            poolManager.Configure(address, capacity, ttlSeconds);
        }

        /// <summary>加载或复用 Prefab 实例，在 Addressables 完成回调中交付结果。</summary>
        /// <param name = "address">Prefab 地址。</param>
        /// <param name = "callback">成功后业务负责 Recycle；失败通过 Result.Error 反馈。</param>
        /// <param name = "owner">仅检查存活，不自动回收实例；销毁或取消后不回调。</param>
        public RequestHandle Spawn(string address, Action<Result<SpawnedInstance>> callback, UObject owner = null)
        {
            EnsureRunning();
            ValidateAddress(address);
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            PrefabEntry entry = GetOrCreatePrefabEntry(address);
            return OnLoadCompleted(entry, entry.Handle, owner, request => CompleteSpawn(request, entry, callback));
        }

        /// <summary>同步尝试借出池内有效实例，不加载资源或创建实例。</summary>
        /// <remarks>成功后业务负责 Recycle。不存在可用实例时返回 false。</remarks>
        public bool TrySpawn(string address, out SpawnedInstance instance)
        {
            EnsureRunning();
            ValidateAddress(address);
            instance = default;
            InstanceRecord record = TakeInstanceRecord(address);
            if (record == null)
            {
                return false;
            }

            try
            {
                instance = ActivateBorrowedInstance(record);
                if (isStopping || record.Instance == null || record.State != InstanceState.Borrowed)
                {
                    BeginDestroy(record);
                    instance = default;
                    return false;
                }

                return true;
            }
            catch
            {
                BeginDestroy(record);
                throw;
            }
        }

        /// <summary>归还当前处于借出状态的实例并开始计算空闲时间。容量为零时安排销毁。</summary>
        /// <remarks>调用方在归还后结束对实例的使用。</remarks>
        /// <returns>实例属于本服务且成功归还时返回 true。</returns>
        public bool Recycle(SpawnedInstance instance)
        {
            if (!instance.TryGetBorrowedInstanceRecord(runtime, out InstanceRecord record))
            {
                return false;
            }

            if (record.Instance == null)
            {
                BeginDestroy(record);
                return false;
            }

            // 转换期间先停止接受重复归还，等 Unity 回调结束后再放入空闲库存。
            record.State = InstanceState.Reserved;
            try
            {
                record.Instance.SetActive(false);
                if (isStopping)
                {
                    return true;
                }

                GameObjectPool pool = poolManager.GetOrCreateGameObjectPool(record.Prefab.Key);
                if (record.Instance != null && pool.Capacity != 0)
                {
                    record.Instance.transform.SetParent(poolRoot, false);
                    if (!isStopping && record.Instance != null && pool.Capacity != 0)
                    {
                        PutIdleInstance(pool, record);
                        return true;
                    }
                }
            }
            catch
            {
                BeginDestroy(record);
                throw;
            }

            BeginDestroy(record);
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

            if (poolManager.GetCapacity(address) == 0)
            {
                throw new InvalidOperationException("Prewarm requires a positive pool capacity");
            }

            PrefabEntry entry = GetOrCreatePrefabEntry(address);
            return OnLoadCompleted(entry, entry.Handle, owner, request => BeginPrewarm(request, entry, count, callback));
        }

        /// <summary>立即摘除指定地址的空闲实例，随后按帧销毁。借出实例与请求继续有效。</summary>
        /// <param name="address">Prefab 地址。</param>
        public void ReleasePool(string address)
        {
            EnsureRunning();
            ValidateAddress(address);
            poolManager.ReleasePool(address);
        }

        /// <summary>立即摘除当前全部空闲实例，随后按帧销毁。之后归还的实例可以重新入池。</summary>
        public void ReleaseAllPools()
        {
            EnsureRunning();
            poolManager.ReleaseAllPools();
        }

        /// <summary>分帧清理超出容量或已过期的空闲实例。</summary>
        /// <remarks>运行中的批次会先完成，待处理请求合并到最新截止时间。处理前已借出的实例继续有效。</remarks>
        public void ReleaseExpiredPools()
        {
            EnsureRunning();
            poolManager.ReleaseExpiredPools(CurrentTime, DefaultPoolInstanceIdleSeconds);
        }

        /// <summary>在调用当帧为超出容量或已过期的空闲实例提交销毁，不占用分帧预算。</summary>
        /// <remarks>合并尚未完成的分帧清理。池立即停止提供已选实例，资源引用在 Unity 确认销毁后扣减。</remarks>
        public void ReleaseExpiredPoolsImmediately()
        {
            EnsureRunning();
            poolManager.ReleaseExpiredPoolsImmediately(CurrentTime, DefaultPoolInstanceIdleSeconds);
        }

        /// <summary>合并加载非 Prefab 资源，通过 Addressables 完成回调交付，每次成功交付配对一次 Release。</summary>
        /// <param name = "address">普通资源地址。</param>
        /// <param name = "callback">成功后业务持有一次使用引用；失败通过 Result.Error 反馈。</param>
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

            AssetEntry entry = GetOrCreateAssetEntry<TAsset>(address);
            return OnLoadCompleted(entry, entry.Handle, owner, request => CompleteAssetLoad(request, entry, callback));
        }

        /// <summary>归还一次普通资源使用引用；调用前业务应解除组件中的资源引用。</summary>
        /// <remarks>同对象的共享使用者必须自行配对，框架无法判断归还者身份。</remarks>
        /// <returns>没有匹配的成功交付记录时返回 false。</returns>
        public bool Release(UObject asset)
        {
            // 这里核对账本中的托管引用身份，以便外部销毁后的对象仍能归还使用次数。
            if (ReferenceEquals(asset, null) || !assetDeliveries.TryGetValue(asset, out List<AssetEntry> ledger) || ledger.Count == 0)
            {
                return false;
            }

            int lastIndex = ledger.Count - 1;
            AssetEntry entry = ledger[lastIndex];
            ledger.RemoveAt(lastIndex);
            if (ledger.Count == 0)
            {
                assetDeliveries.Remove(asset);
            }

            if (--entry.RefCount == 0)
            {
                entry.IdleSince = CurrentTime;
            }

            return true;
        }

        /// <summary>停止接单，终止未交付请求，提交实例销毁并归还服务持有的句柄。</summary>
        /// <remarks>调用前先停用业务。销毁与底层加载由 Unity 继续执行；重复调用无效。</remarks>
        public void Shutdown()
        {
            if (isStopping)
            {
                return;
            }

            isStopping = true;
            startupPrewarms = null;
            foreach (HashSet<Request> requests in pendingRequests.Values)
            {
                foreach (Request request in requests)
                {
                    request.DetachLoadCompletion?.Invoke();
                    request.DetachLoadCompletion = null;
                    request.Finish();
                }
            }

            pendingRequests.Clear();
            prewarmRequests.Clear();
            poolManager.Shutdown();
            while (runtime.LiveInstanceCount != 0)
            {
                InstanceRecord record = runtime.GetNextInstanceRecord();
                BeginDestroy(record);
                runtime.UnregisterInstance(record);
                recycleFactory.Release(record);
            }

            DestroyOwnedRoots();
            assetDeliveries.Clear();
            assetEntries.Clear();
            entryCursor = null;
            while (entries.First != null)
            {
                IResourceReference entry = entries.First.Value;
                entries.RemoveFirst();
                try
                {
                    entry.Release();
                }
                catch (Exception exception)
                {
                    ReportException(exception);
                }

                if (entry is PrefabEntry prefab)
                {
                    runtime.UnregisterPrefabEntry(prefab);
                    recycleFactory.Release(prefab);
                }
            }
        }
    }
}
