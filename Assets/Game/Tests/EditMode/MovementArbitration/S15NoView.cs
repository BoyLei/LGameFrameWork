#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 15：没有 View 或中途释放表现时，逻辑移动照常推进。
    /// 移动属于客户端模拟，不被 View 生命周期绑架。
    /// </summary>
    public sealed class S15NoView : Scenario
    {
        private const float Tick = 1f / 30f;

        public override string Name => "s15-no-view";

        public override string Requirement => "没有 View 或释放表现时，逻辑移动继续推进，不产生空引用";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            var terrain = new AnalyticTerrain();

            TestMotionRig noView = TestMotionRig.Create(terrain, false);
            noView.Controller.Initialize(new Vec3(0f, 0f, 0f));
            noView.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(20f, 0f, 0f) });
            noView.Controller.OnPathIndex(0);

            for (int i = 0; i < 30; i++)
            {
                noView.Controller.Tick(Tick);
                noView.RenderFrame(1f / 60f);
            }

            checks.True(noView.View == null, "不应存在表现对象");
            checks.Near(5f, noView.Motion.ClientPosition.X, 1e-2f, "没有 View 时逻辑仍应推进");
            checks.True(noView.Controller.Path.HasActiveSegment, "路径应继续推进");

            TestMotionRig released = TestMotionRig.Create(terrain);
            released.Controller.Initialize(new Vec3(0f, 0f, 0f));
            released.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(20f, 0f, 0f) });
            released.Controller.OnPathIndex(0);
            for (int i = 0; i < 10; i++)
            {
                released.Controller.Tick(Tick);
            }

            released.RenderFrame(0f);
            Vec3 beforeRelease = released.Motion.ClientPosition;
            released.DetachView();

            for (int i = 0; i < 20; i++)
            {
                released.Controller.Tick(Tick);
                released.RenderFrame(1f / 60f);
            }

            checks.True(released.View == null, "表现应已释放");
            checks.True(released.Motion.ClientPosition.X > beforeRelease.X + 1f, "释放表现后移动应继续");
            checks.True(released.Controller.Path.HasActiveSegment, "路径应继续推进");

            released.AttachView();
            released.RenderFrame(1f / 60f);

            checks.True(released.View != null, "应能重新请求表现");
            checks.True(released.View!.Transform.Position.Equals(released.ViewSync.VisualPosition), "重新绑定后应立即应用当前视觉位置");
            checks.Note("移动是客户端模拟，不依赖 View 存在；释放表现只结束表现，重新请求后立即应用当前视觉位置。");
        }
    }
}
