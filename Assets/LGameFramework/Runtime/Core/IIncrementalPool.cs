namespace LGameFramework.Core
{
    /// <summary>允许调度器分步推进池自身的释放和过期清理。</summary>
    public interface IIncrementalPool : IObjectPool
    {
        bool HasPendingReleases { get; }

        /// <summary>执行一步已经排队的释放。调用前确认池有待处理项。</summary>
        void ProcessPendingRelease();

        /// <summary>按截止时间尝试释放最早符合条件的条目，返回是否完成一步。</summary>
        bool TryReleaseOldest(double cutoff);
    }
}
