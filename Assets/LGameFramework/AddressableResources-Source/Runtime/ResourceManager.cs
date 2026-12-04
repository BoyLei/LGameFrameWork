using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>应用级资源服务入口，装配加载后端并协调资源请求、借还和释放流程。</summary>
    /// <remarks>
    /// 所有 API 仅限 Unity 主线程。组件必须挂在根对象并保持激活。
    /// Owner 仅保护异步请求；业务负责归还已交付资源，关闭时等待 IsShutdownComplete。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed partial class ResourceManager : MonoBehaviour
    {
        [FormerlySerializedAs("PrefabIdleSeconds")]
        [SerializeField, Min(0)]
        private float prefabIdleSeconds = 30f;

        [FormerlySerializedAs("AssetIdleSeconds")]
        [SerializeField, Min(0)]
        private float assetIdleSeconds = 0f;

        [SerializeField, Min(0)]
        private float defaultPoolInstanceIdleSeconds = 60f;

        [SerializeField] private PoolQuality poolQuality = PoolQuality.Medium;

        [SerializeField]
        private PoolConfiguration[] poolConfigurations = Array.Empty<PoolConfiguration>();

        [FormerlySerializedAs("ScanBudget")]
        [SerializeField, Min(1)]
        private int scanBudget = 64;

        [FormerlySerializedAs("DestroyBudget")]
        [SerializeField, Min(1)]
        private int destroyBudget = 8;

        [FormerlySerializedAs("EntryBudget")]
        [SerializeField, Min(1)]
        private int entryBudget = 16;

        /// <summary>Prefab 在实例引用归零后的缓存秒数。仅限主线程修改。</summary>
        public float PrefabIdleSeconds
        {
            get => prefabIdleSeconds;
            set
            {
                if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                prefabIdleSeconds = value;
            }
        }

        /// <summary>普通资源在使用引用归零后的缓存秒数。仅限主线程修改。</summary>
        public float AssetIdleSeconds
        {
            get => assetIdleSeconds;
            set
            {
                if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                assetIdleSeconds = value;
            }
        }

        /// <summary>空闲池实例的全局默认秒数，在发起下一轮池清理时读取。</summary>
        public float DefaultPoolInstanceIdleSeconds
        {
            get => defaultPoolInstanceIdleSeconds;
            set
            {
                if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                defaultPoolInstanceIdleSeconds = value;
            }
        }

        /// <summary>每帧检查真实销毁状态的实例数量上限。仅限主线程修改。</summary>
        public int ScanBudget
        {
            get => scanBudget;
            set
            {
                if (value < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                scanBudget = value;
            }
        }

        /// <summary>每帧池清理发起的销毁数量上限。仅限主线程修改。</summary>
        public int DestroyBudget
        {
            get => destroyBudget;
            set
            {
                if (value < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                destroyBudget = value;
            }
        }

        /// <summary>每帧检查的资源缓存项数量上限。仅限主线程修改。</summary>
        public int EntryBudget
        {
            get => entryBudget;
            set
            {
                if (value < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                entryBudget = value;
            }
        }

        /// <summary>是否已确认全部实例销毁、加载结束且底层引用归还完毕。</summary>
        public bool IsShutdownComplete { get; private set; }

        /// <summary>尚未确认销毁的真实实例数量，包含池内与正在销毁的实例。</summary>
        public int LiveInstanceCount => runtime.LiveInstanceCount;

        private void Awake()
        {
            if (transform.parent != null)
            {
                enabled = false;
                throw new InvalidOperationException("ResourceManager requires a root GameObject");
            }

            poolManager = new ObjectPoolManager(runtime, SubmitDestroy);
            try
            {
                var addresses = new HashSet<string>(StringComparer.Ordinal);
                foreach (PoolConfiguration configuration in poolConfigurations)
                {
                    if (!addresses.Add(configuration.Address))
                    {
                        throw new InvalidOperationException("Duplicate pool address: " + configuration.Address);
                    }

                    (int capacity, int prewarmCount) = configuration.GetCounts(poolQuality);
                    if (capacity >= 0 && (prewarmCount < 0 || prewarmCount > capacity))
                    {
                        throw new InvalidOperationException("Pool prewarm count must be between zero and capacity: " + configuration.Address);
                    }

                    ConfigurePool(configuration.Address, capacity, configuration.IdleSeconds);
                }
            }
            catch
            {
                enabled = false;
                throw;
            }

            DontDestroyOnLoad(gameObject);
            InitializeRoots(transform);
        }

        private void Start()
        {
            foreach (PoolConfiguration configuration in poolConfigurations)
            {
                int prewarmCount = configuration.GetCounts(poolQuality).PrewarmCount;
                ScheduleStartupPrewarm(configuration.Address, prewarmCount);
            }
        }

        private void Update()
        {
            Tick();
        }

        private void OnDestroy()
        {
            if (!IsShutdownComplete && entries.Count != 0)
            {
                Debug.LogError("ResourceManager destroyed before Shutdown completed; live handles retained for safety.", this);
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
            InstanceRecord record = instance.Record;
            if (record == null ||
                !ReferenceEquals(record.Runtime, runtime) ||
                record.State != InstanceState.Borrowed)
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
                GameObjectPool pool = poolManager.GetOrCreateGameObjectPool(record.Prefab.Key);
                if (record.Instance != null && !isStopping && pool.Capacity != 0)
                {
                    record.Instance.transform.SetParent(poolRoot, false);
                    if (record.Instance != null && !isStopping && pool.Capacity != 0)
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

        /// <summary>停止接单并分帧清理。先停用业务，再保持组件激活直到 IsShutdownComplete。</summary>
        /// <remarks>会让普通资源已交付引用失效；等待中的底层加载不会被强制取消。</remarks>
        public void Shutdown()
        {
            if (isStopping)
            {
                return;
            }

            isStopping = true;
            poolManager.CancelExpiredCleanup();
            // 实例确认与资源卸载由后续帧按各自预算完成。
            assetDeliveries.Clear();
            foreach (AssetEntry entry in assetEntries.Values)
            {
                entry.RefCount = 0;
                entry.IdleSince = CurrentTime;
            }
        }

        [Serializable]
        private sealed class PoolConfiguration
        {
            [SerializeField] private string address = string.Empty;
            [SerializeField, Min(0)] private int capacity = ObjectPoolManager.DefaultCapacity;
            [SerializeField, Min(-1)] private float idleSeconds = ObjectPoolManager.InheritIdleSeconds;

            [SerializeField] private bool useQualityOverrides;
            [SerializeField] private QualityCounts low = new QualityCounts(ObjectPoolManager.DefaultCapacity);
            [SerializeField] private QualityCounts medium = new QualityCounts(ObjectPoolManager.DefaultCapacity);
            [SerializeField] private QualityCounts high = new QualityCounts(ObjectPoolManager.DefaultCapacity);

            internal string Address => address;
            internal float IdleSeconds => idleSeconds;

            internal (int Capacity, int PrewarmCount) GetCounts(PoolQuality quality)
            {
                if (!useQualityOverrides)
                {
                    return (capacity, 0);
                }

                QualityCounts counts = quality switch
                {
                    PoolQuality.Low => low,
                    PoolQuality.Medium => medium,
                    PoolQuality.High => high,
                    _ => throw new ArgumentOutOfRangeException(nameof(quality))
                };
                return (counts.Capacity, counts.PrewarmCount);
            }
        }

        [Serializable]
        private struct QualityCounts
        {
            [SerializeField, Min(0)] private int capacity;
            [SerializeField, Min(0)] private int prewarmCount;

            internal int Capacity => capacity;
            internal int PrewarmCount => prewarmCount;

            internal QualityCounts(int capacity)
            {
                this.capacity = capacity;
                prewarmCount = 0;
            }
        }
    }
}
