#nullable enable
using LGame.Game.Entities.Motion;

namespace LGame.Game.Views.Motion
{
    /// <summary>表现层每帧收到的视觉状态。VisualPosition 是当前渲染位置，不是终点。</summary>
    public readonly struct ViewMotionState
    {
        public ViewMotionState(Vec3 visualPosition, MoveMode moveMode, bool isFrozen)
        {
            VisualPosition = visualPosition;
            MoveMode = moveMode;
            IsFrozen = isFrozen;
        }

        public Vec3 VisualPosition { get; }

        public MoveMode MoveMode { get; }

        public bool IsFrozen { get; }
    }
}
