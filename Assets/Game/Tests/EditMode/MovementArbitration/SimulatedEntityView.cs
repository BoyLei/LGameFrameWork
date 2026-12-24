#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>模拟 Transform：只被 SimulatedEntityView 写入，自己不做任何插值。</summary>
    public sealed class SimulatedTransform
    {
        public Vec3 Position { get; private set; }

        internal void SetPosition(Vec3 position) => Position = position;
    }

    /// <summary>
    /// 模拟的表现层对象：每帧接收 ViewSync 计算出的当前 VisualPosition 并直接应用。
    /// 它不读逻辑位置、不持有逻辑对象、不写回，也不自己 lerp 到目标。
    /// </summary>
    public sealed class SimulatedEntityView
    {
        private readonly SimulatedTransform transform = new SimulatedTransform();

        public SimulatedTransform Transform => transform;

        public long ApplyCount { get; private set; }

        public void ApplyMotion(ViewMotionState state)
        {
            transform.SetPosition(state.VisualPosition);
            ApplyCount++;
        }
    }
}
