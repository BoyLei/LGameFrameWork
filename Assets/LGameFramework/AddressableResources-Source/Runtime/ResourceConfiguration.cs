using System;
using System.Collections.Generic;

namespace AddressableResources
{
    /// <summary>保存一次资源服务启动时使用的缓存、帧预算和实例池配置。</summary>
    public sealed class ResourceConfiguration
    {
        public float PrefabIdleSeconds { get; }
        public float AssetIdleSeconds { get; }
        public float DefaultPoolInstanceIdleSeconds { get; }
        public int DefaultPoolCapacity { get; }
        public int ScanBudget { get; }
        public int DestroyBudget { get; }
        public int EntryBudget { get; }
        public IReadOnlyList<Pool> Pools { get; }

        /// <summary>创建配置。秒数与默认容量须非负，三个帧预算须为正数。</summary>
        public ResourceConfiguration(
            float prefabIdleSeconds, float assetIdleSeconds, float defaultPoolInstanceIdleSeconds,
            int defaultPoolCapacity, int scanBudget, int destroyBudget, int entryBudget, params Pool[] pools)
        {
            ValidateIdleSeconds(prefabIdleSeconds, nameof(prefabIdleSeconds));
            ValidateIdleSeconds(assetIdleSeconds, nameof(assetIdleSeconds));
            ValidateIdleSeconds(defaultPoolInstanceIdleSeconds, nameof(defaultPoolInstanceIdleSeconds));
            if (defaultPoolCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultPoolCapacity));
            }

            ValidateBudget(scanBudget, nameof(scanBudget));
            ValidateBudget(destroyBudget, nameof(destroyBudget));
            ValidateBudget(entryBudget, nameof(entryBudget));

            PrefabIdleSeconds = prefabIdleSeconds;
            AssetIdleSeconds = assetIdleSeconds;
            DefaultPoolInstanceIdleSeconds = defaultPoolInstanceIdleSeconds;
            DefaultPoolCapacity = defaultPoolCapacity;
            ScanBudget = scanBudget;
            DestroyBudget = destroyBudget;
            EntryBudget = entryBudget;
            Pools = pools == null
                ? throw new ArgumentNullException(nameof(pools))
                : Array.AsReadOnly((Pool[])pools.Clone());
        }

        private static void ValidateIdleSeconds(float seconds, string parameterName)
        {
            if (seconds < 0f || float.IsNaN(seconds) || float.IsInfinity(seconds))
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void ValidateBudget(int budget, string parameterName)
        {
            if (budget < 1)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        /// <summary>保存一个 Prefab 地址的容量、启动预热数量和空闲阈值。</summary>
        public readonly struct Pool
        {
            public string Address { get; }
            public int Capacity { get; }
            public int PrewarmCount { get; }
            public float IdleSeconds { get; }

            /// <summary>设定 Prefab 池参数，空闲秒数为 -1 时继承服务的默认阈值。</summary>
            public Pool(string address, int capacity, int prewarmCount, float idleSeconds)
            {
                Address = address;
                Capacity = capacity;
                PrewarmCount = prewarmCount;
                IdleSeconds = idleSeconds;
            }
        }
    }
}
