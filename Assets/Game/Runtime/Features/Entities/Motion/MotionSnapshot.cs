#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 只读运动快照。表现层通过它读取逻辑状态，不接触 Entity 或 MovementController 本身。
    /// </summary>
    public readonly struct MotionSnapshot
    {
        public MotionSnapshot(Vec3 clientPosition, MoveMode moveMode, bool isLocked)
        {
            ClientPosition = clientPosition;
            MoveMode = moveMode;
            IsLocked = isLocked;
        }

        public Vec3 ClientPosition { get; }

        public MoveMode MoveMode { get; }

        public bool IsLocked { get; }
    }

    /// <summary>快照来源。ViewSync 只依赖这个接口，不依赖 MovementController。</summary>
    public interface IMotionSnapshotSource
    {
        MotionSnapshot GetSnapshot();
    }
}
