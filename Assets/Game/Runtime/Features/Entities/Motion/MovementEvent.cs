#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>仲裁过程的可观测事件类型（实现计划 §4.7 的移动 trace）。</summary>
    public enum MovementEventKind
    {
        ServerPositionApplied,
        ServerPositionPending,
        ServerPositionIgnored,
        StrongSyncApplied,
        StrongSyncPending,
        PathApplied,
        PathPending,
        PathAwaitingIndex,
        PathCleared,
        PathIndexCached,
        PathIndexApplied,
        PathIndexIgnored,
        PathStaleDropped,
        PathReplanDeferred,
        PathReplanned,
        PathCompleted,
        VerticesTrimmed,
        LockStarted,
        LockEnded,
        PendingApplied,
        SkillActivated,
        SkillDegradedWhileLocked,
        SkillEnded,
        DisplacementDeferred,
        DisplacementStarted,
        DisplacementFinished,
        DisplacementCancelled,
        InputDiscarded
    }

    /// <summary>一条仲裁事件。用于 trace 与测试断言，不承载位置权威。</summary>
    public readonly struct MovementEvent
    {
        public MovementEvent(MovementEventKind kind, long tick, string detail, Vec3 position, int index)
        {
            Kind = kind;
            Tick = tick;
            Detail = detail;
            Position = position;
            Index = index;
        }

        public MovementEventKind Kind { get; }

        public long Tick { get; }

        public string Detail { get; }

        public Vec3 Position { get; }

        public int Index { get; }
    }

    /// <summary>仲裁事件观察者。订阅方必须在实体退役或池化归还前退订。</summary>
    public interface IMovementObserver
    {
        void OnMovementEvent(MovementEvent movementEvent);
    }
}
