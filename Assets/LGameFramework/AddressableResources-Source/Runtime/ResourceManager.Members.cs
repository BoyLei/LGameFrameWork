using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>集中声明资源服务使用的字段及对外公开的只读属性。</summary>
    public sealed partial class ResourceManager
    {
        private readonly ResourceRuntime runtime = new ResourceRuntime();
        private readonly RecycleFactory recycleFactory;
        private readonly Dictionary<(string Address, Type AssetType), AssetEntry> assetEntries =
            new Dictionary<(string Address, Type AssetType), AssetEntry>();
        private readonly LinkedList<IResourceReference> entries = new LinkedList<IResourceReference>();
        private readonly Dictionary<IResourceReference, HashSet<Request>> pendingRequests =
            new Dictionary<IResourceReference, HashSet<Request>>();
        private readonly Queue<PrewarmRequest> prewarmRequests = new Queue<PrewarmRequest>();
        private readonly Dictionary<UObject, List<AssetEntry>> assetDeliveries =
            new Dictionary<UObject, List<AssetEntry>>(ObjectReferenceComparer.Instance);

        private readonly PoolManager poolManager;
        private readonly Dictionary<string, GameObjectPool> resourcePools = new Dictionary<string, GameObjectPool>(StringComparer.Ordinal);
        private ResourceConfiguration.Pool[] startupPrewarms;
        private Transform poolRoot;
        private Transform staging;
        private LinkedListNode<IResourceReference> entryCursor;
        private bool isStopping;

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

        private double CurrentTime => Time.realtimeSinceStartupAsDouble;
    }
}
