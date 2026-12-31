using WorldSpatial.V1.Contracts;

namespace LGame.Game
{
    /// <summary>真实核心推进结果及桥本批身份账确认状态；Unchanged 本身不表示撤批或成功。</summary>
    internal readonly struct C2SpatialTickReceipt
    {
        internal TickStatus Status { get; }
        internal bool RetainedPending { get; }
        internal bool PublishedOrAdvanced { get; }
        internal long NowTick { get; }
        internal long PublishedVersion { get; }
        internal int PendingCount { get; }

        internal C2SpatialTickReceipt(TickStatus status, bool retainedPending, bool publishedOrAdvanced,
            long nowTick, long publishedVersion, int pendingCount)
        {
            Status = status;
            RetainedPending = retainedPending;
            PublishedOrAdvanced = publishedOrAdvanced;
            NowTick = nowTick;
            PublishedVersion = publishedVersion;
            PendingCount = pendingCount;
        }
    }
}
