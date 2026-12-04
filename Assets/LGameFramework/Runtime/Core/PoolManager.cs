using System;
using System.Collections.Generic;

namespace LGameFramework.Core
{
    /// <summary>统一登记对象池，并按预算调用支持分帧清理的池。</summary>
    /// <remarks>由应用启动入口创建和驱动。池自行管理库存与对象的释放。</remarks>
    public sealed class PoolManager : ServiceModule<PoolManager>
    {
        private readonly int cleanupBudget;
        private readonly Dictionary<string, IObjectPool> pools = new Dictionary<string, IObjectPool>(StringComparer.Ordinal);
        private readonly LinkedList<IIncrementalPool> poolsPendingRelease = new LinkedList<IIncrementalPool>();
        private readonly Queue<(IIncrementalPool Pool, double Cutoff)> activeCleanup =
            new Queue<(IIncrementalPool Pool, double Cutoff)>();
        private readonly Dictionary<IIncrementalPool, double> pendingCleanup = new Dictionary<IIncrementalPool, double>();

        private PoolManager(int cleanupBudget)
        {
            if (cleanupBudget < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(cleanupBudget));
            }

            this.cleanupBudget = cleanupBudget;
        }

        /// <summary>由宿主在主线程创建并发布全局服务。重复启动会被拒绝。</summary>
        public static PoolManager Start(int cleanupBudget)
        {
            return StartService(() => new PoolManager(cleanupBudget));
        }

        /// <summary>按全局唯一键登记一个池。</summary>
        public void RegisterPool(IObjectPool pool)
        {
            pools.Add(pool.Key, pool);
        }

        /// <summary>按键和对象类型查找池。无匹配时返回 null。</summary>
        public IObjectPool<T> Find<T>(string key) where T : class
        {
            return pools.TryGetValue(key, out IObjectPool pool) ? pool as IObjectPool<T> : null;
        }

        public void ReleasePool(string key)
        {
            if (pools.TryGetValue(key, out IObjectPool pool))
            {
                ReleasePool(pool);
            }
        }

        /// <summary>当次完成所选池的释放工作，并撤销登记。</summary>
        public void ReleaseAndUnregisterPools(IEnumerable<IObjectPool> selectedPools)
        {
            var incrementalPools = new HashSet<IIncrementalPool>();
            foreach (IObjectPool pool in selectedPools)
            {
                if (pools.TryGetValue(pool.Key, out IObjectPool registered) && ReferenceEquals(pool, registered))
                {
                    pools.Remove(pool.Key);
                    pool.Release();
                    if (pool is IIncrementalPool incremental)
                    {
                        incrementalPools.Add(incremental);
                        CompletePendingReleases(incremental);
                    }
                }
            }

            CancelExpiredCleanup(incrementalPools);
        }

        /// <summary>按本轮截止时间调度已登记的池。新请求合并为所选池的最新截止时间。</summary>
        public void ReleaseExpiredPools(IEnumerable<IIncrementalPool> selectedPools, double cutoff)
        {
            foreach (IIncrementalPool pool in selectedPools)
            {
                if (pools.TryGetValue(pool.Key, out IObjectPool registered) && ReferenceEquals(pool, registered))
                {
                    pendingCleanup[pool] = cutoff;
                }
            }

            StartNextCleanupBatch();
        }

        /// <summary>清除所选池的排期，并在当次处理其可释放库存。</summary>
        public void ReleaseExpiredPoolsImmediately(IEnumerable<IIncrementalPool> selectedPools, double cutoff)
        {
            var selected = new HashSet<IIncrementalPool>(selectedPools);
            CancelExpiredCleanup(selected);
            foreach (IIncrementalPool pool in selected)
            {
                if (pools.TryGetValue(pool.Key, out IObjectPool registered) && ReferenceEquals(pool, registered))
                {
                    CompletePendingReleases(pool);
                    while (pool.TryReleaseOldest(cutoff))
                    {
                    }
                }
            }
        }

        /// <summary>取消所选池的过期清理计划。已经显式释放的库存仍会处理。</summary>
        public void CancelExpiredCleanup(IEnumerable<IIncrementalPool> selectedPools)
        {
            var selected = selectedPools as HashSet<IIncrementalPool> ?? new HashSet<IIncrementalPool>(selectedPools);
            foreach (IIncrementalPool pool in selected)
            {
                pendingCleanup.Remove(pool);
            }

            int scheduledCount = activeCleanup.Count;
            for (int index = 0; index < scheduledCount; index++)
            {
                (IIncrementalPool pool, double cutoff) = activeCleanup.Dequeue();
                if (!selected.Contains(pool))
                {
                    activeCleanup.Enqueue((pool, cutoff));
                }
            }
        }

        /// <summary>推进显式释放和过期清理，显式释放优先。</summary>
        public void Tick()
        {
            int budget = cleanupBudget;
            while (budget > 0 && poolsPendingRelease.First != null)
            {
                IIncrementalPool pool = poolsPendingRelease.First.Value;
                poolsPendingRelease.RemoveFirst();
                pool.ProcessPendingRelease();
                if (pool.HasPendingReleases)
                {
                    poolsPendingRelease.AddLast(pool);
                }

                budget--;
            }

            StartNextCleanupBatch();
            while (budget > 0 && activeCleanup.Count != 0)
            {
                (IIncrementalPool pool, double cutoff) = activeCleanup.Dequeue();
                if (pool.TryReleaseOldest(cutoff) && pool.Count != 0)
                {
                    activeCleanup.Enqueue((pool, cutoff));
                }

                budget--;
            }
        }

        /// <summary>关闭时调用所有登记池的释放入口，并完成其待提交的释放操作。</summary>
        protected override void OnShutdown()
        {
            try
            {
                foreach (IObjectPool pool in pools.Values)
                {
                    pool.Release();
                    if (pool is IIncrementalPool incremental)
                    {
                        CompletePendingReleases(incremental);
                    }
                }
            }
            finally
            {
                pools.Clear();
                poolsPendingRelease.Clear();
                activeCleanup.Clear();
                pendingCleanup.Clear();
            }
        }

        private void ReleasePool(IObjectPool pool)
        {
            IIncrementalPool incremental = pool as IIncrementalPool;
            pool.Release();
            if (incremental != null && incremental.HasPendingReleases && !poolsPendingRelease.Contains(incremental))
            {
                poolsPendingRelease.AddLast(incremental);
            }
        }

        private void CompletePendingReleases(IIncrementalPool pool)
        {
            poolsPendingRelease.Remove(pool);
            while (pool.HasPendingReleases)
            {
                pool.ProcessPendingRelease();
            }
        }

        private void StartNextCleanupBatch()
        {
            if (activeCleanup.Count != 0)
            {
                return;
            }

            foreach (KeyValuePair<IIncrementalPool, double> candidate in pendingCleanup)
            {
                if (candidate.Key.Count != 0)
                {
                    activeCleanup.Enqueue((candidate.Key, candidate.Value));
                }
            }

            pendingCleanup.Clear();
        }
    }
}
