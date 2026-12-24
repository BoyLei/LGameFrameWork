#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 测试用运动装配：把逻辑、视觉同步和模拟表现装在一起，替代原型里的 EntityMotionRig。
    /// 生产代码不应引用本类型；真实装配由 EntitySession / Bootstrap 完成。
    /// </summary>
    public sealed class TestMotionRig
    {
        private TestMotionRig(ITerrainHeightProvider terrain, bool withView)
        {
            Terrain = terrain;
            Motion = new EntityMotion();
            Controller = new MovementController(Motion, terrain);
            ViewSync = new ViewSync(Controller, terrain);
            Controller.AttachVisualSink(ViewSync);
            View = withView ? new SimulatedEntityView() : null;
        }

        public ITerrainHeightProvider Terrain { get; }

        public EntityMotion Motion { get; }

        public MovementController Controller { get; }

        public ViewSync ViewSync { get; }

        public SimulatedEntityView? View { get; private set; }

        public static TestMotionRig Create(ITerrainHeightProvider terrain, bool withView = true) =>
            new TestMotionRig(terrain, withView);

        public void AttachView() => View ??= new SimulatedEntityView();

        public void DetachView() => View = null;

        public ViewMotionState RenderFrame(float deltaTime)
        {
            ViewMotionState state = ViewSync.Render(deltaTime);
            View?.ApplyMotion(state);
            return state;
        }

        /// <summary>池化重置；真实实现由 MovementController 统一清理。</summary>
        public void Reset() => Controller.Reset();

        /// <summary>是否仍带上一轮状态；池化归还前必须为 false。</summary>
        public bool HasLeftoverState =>
            Controller.ObserverCount > 0
            || Controller.IsLocked
            || Controller.Pending.HasAny
            || Controller.Path.HasPath
            || Controller.HasActiveDisplacement
            || Controller.HasJoystickInput
            || ViewSync.VisualOffset.LengthXZ > 0f
            || ViewSync.IsFrozen;
    }
}
