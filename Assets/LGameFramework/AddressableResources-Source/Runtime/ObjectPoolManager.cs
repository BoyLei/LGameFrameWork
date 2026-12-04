using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>按资源键管理空闲对象池和清理批次，将摘除的实例交回资源服务销毁。</summary>
    internal sealed class ObjectPoolManager
    {
        internal const float InheritIdleSeconds = -1f;

        private readonly Dictionary<string, IObjectPool> pools = new Dictionary<string, IObjectPool>();
        private readonly Queue<GameObject> releasedPoolObjects = new Queue<GameObject>();
        private readonly Queue<GameObjectPool> poolsPendingCleanup = new Queue<GameObjectPool>();
        private readonly ResourceRuntime runtime;
        private readonly int defaultCapacity;
        private readonly Action<GameObject> submitDestroy;

        private (double Cutoff, float DefaultIdleSeconds) activePoolCleanup;
        private (double Cutoff, float DefaultIdleSeconds)? pendingPoolCleanup;

        internal ObjectPoolManager(ResourceRuntime runtime, Action<GameObject> submitDestroy, int defaultCapacity)
        {
            this.runtime = runtime;
            this.defaultCapacity = defaultCapacity;
            this.submitDestroy = submitDestroy;
        }

        /// <summary>登记一个独立的池。重复的键会被拒绝。</summary>
        internal void RegisterPool(IObjectPool pool)
        {
            pools.Add(pool.Key, pool);
        }

        /// <summary>按键和对象类型查找池，缺少该键或类型不匹配时返回 null。</summary>
        internal IObjectPool<T> Find<T>(string key) where T : class
        {
            return pools.TryGetValue(key, out IObjectPool pool) ? pool as IObjectPool<T> : null;
        }

        internal void Configure(string key, int capacity, float idleSeconds)
        {
            float? idleSecondsOverride = idleSeconds == InheritIdleSeconds ? (float?)null : idleSeconds;
            GameObjectPool pool = GetOrCreateGameObjectPool(key);
            pool.Capacity = capacity;
            pool.IdleSecondsOverride = idleSecondsOverride;
        }

        internal int GetCapacity(string key)
        {
            return pools.TryGetValue(key, out IObjectPool pool) ? RequireGameObjectPool(pool).Capacity : defaultCapacity;
        }

        /// <summary>为指定资源键返回实例所有池，类型冲突时在创建实例前失败。</summary>
        internal GameObjectPool GetOrCreateGameObjectPool(string key)
        {
            if (pools.TryGetValue(key, out IObjectPool existingPool))
            {
                return RequireGameObjectPool(existingPool);
            }

            var pool = new GameObjectPool(key, defaultCapacity);
            RegisterPool(pool);
            return pool;
        }

        private static GameObjectPool RequireGameObjectPool(IObjectPool pool)
        {
            if (pool is GameObjectPool gameObjectPool)
            {
                return gameObjectPool;
            }

            throw new InvalidOperationException("Pool key is already assigned to another pool type: " + pool.Key);
        }

        internal void ReleasePool(string address)
        {
            if (Find<GameObject>(address) is GameObjectPool pool)
            {
                QueuePoolForRelease(pool);
            }
        }

        internal void ReleaseAllPools()
        {
            foreach (IObjectPool pool in pools.Values)
            {
                if (pool is GameObjectPool gameObjectPool)
                {
                    QueuePoolForRelease(gameObjectPool);
                }
                else
                {
                    pool.Release();
                }
            }

            CancelExpiredCleanup();
        }

        /// <summary>关闭时提交全部空闲实例的销毁，并移除池配置。</summary>
        internal void Shutdown()
        {
            ReleaseAllPools();
            ProcessCleanup(int.MaxValue);
            pools.Clear();
        }

        internal void ReleaseExpiredPools(double cutoff, float defaultIdleSeconds)
        {
            if (poolsPendingCleanup.Count != 0)
            {
                pendingPoolCleanup = (cutoff, defaultIdleSeconds);
                return;
            }

            pendingPoolCleanup = null;
            BeginExpiredCleanup(cutoff, defaultIdleSeconds);
        }

        internal void ReleaseExpiredPoolsImmediately(double cutoff, float defaultIdleSeconds)
        {
            CancelExpiredCleanup();
            BeginExpiredCleanup(cutoff, defaultIdleSeconds);
            ProcessCleanup(int.MaxValue);
        }

        internal void RemoveFromPool(InstanceRecord record)
        {
            if (record.State == InstanceState.Pooled)
            {
                var pool = (GameObjectPool)Find<GameObject>(record.Prefab.Key);
                pool.Remove(record.Instance);
                record.IdleSince = -1;
            }
        }

        private void QueuePoolForRelease(GameObjectPool pool)
        {
            while (pool.Count != 0)
            {
                InstanceRecord record = runtime.GetInstanceRecord(pool.Oldest);
                DetachForDestruction(record);
                releasedPoolObjects.Enqueue(record.Instance);
            }
        }

        private void BeginExpiredCleanup(double cutoff, float defaultIdleSeconds)
        {
            activePoolCleanup = (cutoff, defaultIdleSeconds);
            foreach (IObjectPool pool in pools.Values)
            {
                if (pool is GameObjectPool gameObjectPool && gameObjectPool.Count != 0)
                {
                    poolsPendingCleanup.Enqueue(gameObjectPool);
                }
            }
        }

        internal void ProcessCleanup(int budget)
        {
            while (budget > 0 && releasedPoolObjects.Count != 0)
            {
                submitDestroy(releasedPoolObjects.Dequeue());
                budget--;
            }

            if (budget == 0)
            {
                return;
            }

            if (poolsPendingCleanup.Count == 0 && pendingPoolCleanup.HasValue)
            {
                // 当前批次处理完再接受下一轮，连续触发不会让后面的池一直排不到。
                (double cutoff, float defaultIdleSeconds) = pendingPoolCleanup.Value;
                pendingPoolCleanup = null;
                BeginExpiredCleanup(cutoff, defaultIdleSeconds);
            }

            while (budget > 0 && poolsPendingCleanup.Count != 0)
            {
                GameObjectPool pool = poolsPendingCleanup.Dequeue();
                if (TryCleanOldestInstance(pool) && pool.Count != 0)
                {
                    poolsPendingCleanup.Enqueue(pool);
                }

                budget--;
            }
        }

        private bool TryCleanOldestInstance(GameObjectPool pool)
        {
            if (pool.Count == 0)
            {
                return false;
            }

            InstanceRecord record = runtime.GetInstanceRecord(pool.Oldest);
            if (record.Instance == null)
            {
                DetachForDestruction(record);
                return true;
            }

            double cutoff = activePoolCleanup.Cutoff;
            float idleSeconds = pool.IdleSecondsOverride ?? activePoolCleanup.DefaultIdleSeconds;
            if (record.IdleSince > cutoff ||
                (cutoff - record.IdleSince < idleSeconds && !IsOverCapacity(pool)))
            {
                return false;
            }

            DetachForDestruction(record);
            submitDestroy(record.Instance);
            return true;
        }

        private static bool IsOverCapacity(GameObjectPool pool)
        {
            if (pool.Count <= pool.Capacity)
            {
                return false;
            }

            // 销毁扫描可能还未摘除外部销毁的条目，容量只计算存活的空闲实例。
            int liveCount = 0;
            foreach (GameObject instance in pool.IdleInstances)
            {
                if (instance != null && ++liveCount > pool.Capacity)
                {
                    return true;
                }
            }

            return false;
        }

        internal void CancelExpiredCleanup()
        {
            pendingPoolCleanup = null;
            poolsPendingCleanup.Clear();
        }

        private void DetachForDestruction(InstanceRecord record)
        {
            RemoveFromPool(record);
            record.State = InstanceState.Destroying;
        }
    }
}
