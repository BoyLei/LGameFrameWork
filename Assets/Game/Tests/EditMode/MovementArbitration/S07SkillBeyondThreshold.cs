#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 7：技能误差 >0.5m。锁前把 VisualPosition 对齐到 SkillOrigin，再锁；锁期间不移动。
    /// </summary>
    public sealed class S07SkillBeyondThreshold : Scenario
    {
        public override string Name => "s07-skill-beyond-0.5m";

        public override string Requirement => "锁前把 VisualPosition 对齐到 SkillOrigin，再锁；锁期间不移动";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(100f, 0f, 0f));
            rig.RenderFrame(0f);

            rig.Controller.OnSkillCast(new SkillCastMessage(1, 0f, new Vec3(102f, 0f, 0f), 0.5f, true));

            checks.NearXZ(new Vec3(102f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "ClientPosition 应被 SkillOrigin 的 XZ 校正");
            checks.Near(2f, rig.ViewSync.LastSkillAlignment.VisualError, 1e-3f, "视觉误差应为 2m");
            checks.Equal(VisualAlignmentKind.AlignedBeforeLock, rig.ViewSync.LastSkillAlignment.Kind, ">0.5m 应在锁前对齐");
            checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-6f, "对齐后视觉差应为 0");
            checks.True(rig.Controller.IsLocked, "对齐后应进入锁");
            checks.True(
                context.Trace.IndexOf(MovementEventKind.SkillActivated) < context.Trace.IndexOf(MovementEventKind.LockStarted),
                "对齐属于锁前校正：技能激活应先于锁");

            // 锁期间：不移动、不追赶。
            long clientWrites = rig.Motion.ClientPositionWriteCount;
            Vec3 visualAtLock = rig.ViewSync.VisualPosition;
            for (int i = 0; i < 30; i++)
            {
                rig.Controller.Tick(1f / 30f);
                rig.RenderFrame(1f / 60f);
            }

            checks.NearXZ(new Vec3(102f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "锁期间逻辑位置不得变化");
            checks.Equal(clientWrites, rig.Motion.ClientPositionWriteCount, "锁期间不得写 ClientPosition");
            checks.True(rig.ViewSync.VisualPosition.Equals(visualAtLock), "锁期间视觉位置不得变化");
            checks.NearXZ(new Vec3(102f, 0f, 0f), rig.ViewSync.VisualPosition, 1e-4f, "视觉应已对齐到 SkillOrigin");
            checks.True(rig.View!.Transform.Position.Equals(rig.ViewSync.VisualPosition), "Transform 应等于当前视觉位置");
            checks.Note("100→102：锁前把视觉对齐到 SkillOrigin，锁期间不追、不移动。");
        }
    }
}
