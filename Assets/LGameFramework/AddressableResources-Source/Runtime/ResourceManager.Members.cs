using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace AddressableResources
{
    /// <summary>集中声明资源服务使用的字段及对外公开的只读属性。</summary>
    public sealed partial class ResourceManager
    {
        private ResourceRuntime runtime;
        private readonly ObjectPool<Request> requestPool = new ObjectPool<Request>();
        private readonly Dictionary<(string Address, Type AssetType), HashSet<Request>> pendingRequests =
            new Dictionary<(string Address, Type AssetType), HashSet<Request>>();
        private readonly Func<(string Address, Type AssetType), bool> hasPendingRequests;
        private readonly HashSet<(string Address, Type AssetType)> startingLoads = new HashSet<(string, Type)>();
        private readonly List<((string Address, Type AssetType) Key, AsyncOperationHandle Handle, int? CompletedFrame)> retiringLoads =
            new List<((string, Type), AsyncOperationHandle, int?)>();
        private readonly Queue<Action> deferredRetries = new Queue<Action>();
        private readonly Queue<PrewarmRequest> prewarmRequests = new Queue<PrewarmRequest>();

        private PoolManager poolManager;
        private readonly Dictionary<string, GameObjectPool> resourcePools = new Dictionary<string, GameObjectPool>(StringComparer.Ordinal);
        private readonly List<GameObjectPool> poolCleanupOrder = new List<GameObjectPool>();
        private ResourceConfiguration.Pool[] startupPrewarms;
        private Transform poolRoot;
        private Transform staging;
        private int poolCleanupIndex;
        private int lastPoolCleanupFrame = -1;

        /// <summary>Prefab 在实例引用归零后的缓存秒数。</summary>
        public float PrefabIdleSeconds { get; private set; }

        /// <summary>普通资源在使用引用归零后的缓存秒数。</summary>
        public float AssetIdleSeconds { get; private set; }

        /// <summary>空闲池实例的全局默认秒数。</summary>
        public float DefaultPoolInstanceIdleSeconds { get; private set; }

        /// <summary>未配置地址的池容量。</summary>
        public int DefaultPoolCapacity { get; private set; }

        /// <summary>每帧检查真实销毁状态的实例数量上限。</summary>
        public int ScanBudget { get; private set; }

        /// <summary>每帧轮转检查池库存的步骤上限。</summary>
        public int DestroyBudget { get; private set; }

        /// <summary>每帧检查的资源缓存项数量上限。</summary>
        public int EntryBudget { get; private set; }

        private double CurrentTime => Time.realtimeSinceStartupAsDouble;
    }
}
