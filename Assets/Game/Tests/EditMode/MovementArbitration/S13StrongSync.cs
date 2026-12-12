#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 13：强同步。强同步是纠错：取消路径与技能位移补间；锁期间只存 pending。
    /// </summary>
    public sealed class S13StrongSync : Scenario
    {
        public override string Name => "s13-strong-sync";

        public override string Requirement => "强同步取消路径与位移补间并校正；锁期间只存 pending，解锁后应用并丢弃 pending 路径/位移";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;

            // 阶段一：移动中收到强同步。
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));
            rig.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(20f, 0f, 0f) });
            rig.Controller.OnPathIndex(0);
            for (int i = 0; i < 12; i++)
            {
                rig.Controller.Tick(1f / 30f);
            }

            rig.Controller.OnStrongSync(new Vec3(20f, 0f, 20f));

            checks.NearXZ(new Vec3(20f, 0f, 20f), rig.Motion.ClientPosition, 1e-4f, "强同步应校正位置");
            checks.False(rig.Controller.Path.HasPath, "强同步应取消路径");
            checks.Equal(1, rig.Controller.Path.SegmentCancelCount, "应记录一次显式取消");
            checks.Equal("strong-sync", rig.Controller.Path.LastCancelReason, "应记录取消原因");
            checks.Equal(MoveMode.Idle, rig.Motion.MoveMode, "应回到 Idle");
            checks.Equal(1, context.Trace.CountOf(MovementEventKind.StrongSyncApplied), "应记录强同步事件");
            checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-6f, "强同步应直接对齐视觉");

            for (int i = 0; i < 10; i++)
            {
                rig.Controller.Tick(1f / 30f);
            }

            checks.NearXZ(new Vec3(20f, 0f, 20f), rig.Motion.ClientPosition, 1e-4f, "强同步后旧路径不应继续推动位置");

            // 阶段二：锁期间收到强同步。
            TestMotionRig locked = TestMotionRig.Create(new AnalyticTerrain());
            locked.Controller.Initialize(new Vec3(0f, 0f, 0f));
            locked.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(20f, 0f, 0f) });
            locked.Controller.OnPathIndex(0);
            for (int i = 0; i < 6; i++)
            {
                locked.Controller.Tick(1f / 30f);
            }

            locked.Controller.SetLocked(true);
            Vec3 lockedPosition = locked.Motion.ClientPosition;
            locked.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(30f, 0f, 0f) });
            locked.Controller.RequestDisplacement(new DisplacementRequest(DisplacementKind.Knockback, new Vec3(9f, 0f, 0f), 0.2f));
            locked.Controller.OnStrongSync(new Vec3(30f, 0f, 30f));

            checks.True(locked.Controller.Pending.HasStrongSync, "强同步应进 pending");
            checks.True(locked.Controller.Pending.HasPath, "路径应进 pending");
            checks.Equal(1, locked.Controller.Pending.Displacements.Count, "位移应进 pending");
            locked.Controller.Tick(1f / 30f);
            locked.RenderFrame(1f / 60f);
            checks.True(locked.Motion.ClientPosition.Equals(lockedPosition), "锁期间不移动");

            locked.Controller.SetLocked(false);

            checks.NearXZ(new Vec3(30f, 0f, 30f), locked.Motion.ClientPosition, 1e-4f, "解锁后应应用强同步");
            checks.False(locked.Controller.Path.HasPath, "强同步应丢弃 pending 路径");
            checks.False(locked.Controller.HasActiveDisplacement, "强同步应丢弃 pending 位移");
            checks.Equal(MoveMode.Idle, locked.Motion.MoveMode, "应回到 Idle");
            checks.Note("强同步优先于普通坐标和 pending 路径；它是纠错，不是路径。");
        }
    }
}
