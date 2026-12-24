#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 6：技能误差 ≤0.5m。SkillOrigin 校正 ClientPosition，不做强制视觉修正，
    /// 技能立即播放后进入锁。
    /// </summary>
    public sealed class S06SkillWithinThreshold : Scenario
    {
        public override string Name => "s06-skill-within-0.5m";

        public override string Requirement => "SkillOrigin 与 ClientPosition 的 XZ 差 ≤0.5m：不做强制视觉修正，技能立即播放后锁";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(100f, 0f, 0f));
            rig.RenderFrame(0f);

            checks.NearXZ(new Vec3(100f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "初始逻辑位置");
            checks.NearXZ(new Vec3(100f, 0f, 0f), rig.ViewSync.VisualPosition, 1e-4f, "初始视觉位置");

            rig.Controller.OnSkillCast(new SkillCastMessage(1, 12.5f, new Vec3(100.4f, 0f, 0f), 0.5f, true));

            checks.NearXZ(new Vec3(100.4f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "ClientPosition 应被 SkillOrigin 的 XZ 校正");
            checks.Near(rig.Terrain.SampleHeight(100.4f, 0f), rig.Motion.ClientPosition.Y, 1e-4f, "校正后的 Y 应来自地形");
            checks.NearXZ(new Vec3(100.4f, 0f, 0f), rig.Motion.LastSkillOrigin, 1e-4f, "应记录最近一次 SkillOrigin");
            checks.True(rig.Motion.HasSkillOrigin, "应标记已有 SkillOrigin");
            checks.Near(12.5f, rig.Controller.LastSkillCastTime, 1e-6f, "应记录技能释放时间（只有技能消息带时间）");
            checks.Near(0.4f, rig.ViewSync.LastSkillAlignment.VisualError, 1e-3f, "视觉误差应为 0.4m");
            checks.Equal(VisualAlignmentKind.KeptWithinThreshold, rig.ViewSync.LastSkillAlignment.Kind, "≤0.5m 不做强制视觉修正");
            checks.False(rig.ViewSync.LastSkillAlignment.IsDeferred, "不应是降级处理");
            checks.Near(-0.4f, rig.ViewSync.VisualOffset.X, 1e-3f, "视觉差应保留在 VisualOffset");
            checks.True(rig.Controller.IsLocked, "技能播放后应进入锁");
            checks.Equal(1, context.Trace.CountOf(MovementEventKind.SkillActivated), "技能应立即开始，不等待走路");
            int skillActivated = context.Trace.IndexOf(MovementEventKind.SkillActivated);
            int lockStarted = context.Trace.IndexOf(MovementEventKind.LockStarted);
            checks.True(skillActivated >= 0 && lockStarted > skillActivated, "应先技能激活再进入锁");

            // 锁期间：保留 ≤0.5m 视觉差，不追赶、不移动。
            Vec3 visualAtLock = rig.ViewSync.VisualPosition;
            for (int i = 0; i < 30; i++)
            {
                rig.Controller.Tick(1f / 30f);
                rig.RenderFrame(1f / 60f);
            }

            checks.NearXZ(new Vec3(100f, 0f, 0f), rig.ViewSync.VisualPosition, 1e-3f, "锁期间视觉位置应保持，不追赶");
            checks.True(visualAtLock.Equals(rig.ViewSync.VisualPosition), "锁期间视觉位置不得变化");
            checks.Near(-0.4f, rig.ViewSync.VisualOffset.X, 1e-3f, "锁期间视觉差不得衰减");
            checks.NearXZ(new Vec3(100.4f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "锁期间逻辑位置不得变化");

            // 解锁后：视觉差按时间衰减，最终与逻辑位置一致。
            rig.Controller.SetLocked(false);
            for (int i = 0; i < 120; i++)
            {
                rig.RenderFrame(1f / 60f);
            }

            checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-4f, "解锁后视觉差应归零");
            checks.NearXZ(rig.Motion.ClientPosition, rig.ViewSync.VisualPosition, 1e-3f, "归零后视觉与逻辑应一致");
            checks.Note("100→100.4：逻辑位置校正到 SkillOrigin，视觉保留 0.4m 差，锁期间不追赶。");
        }
    }
}
