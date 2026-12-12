#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 8：锁已生效后收到技能且误差 >0.5m。不移动、不做视觉追赶，
    /// 等待解锁或服务器强同步；解锁后才校正。
    /// </summary>
    public sealed class S08SkillWhileLocked : Scenario
    {
        public override string Name => "s08-skill-lock-already-active";

        public override string Requirement => "锁已生效 + 技能 >0.5m：不移动；等待解锁/服务器强同步；不做视觉追赶";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;

            // 阶段一：锁期间收到技能，解锁后校正。
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(100f, 0f, 0f));
            rig.Controller.OnPathPoints(new[] { new Vec3(100f, 0f, 0f), new Vec3(120f, 0f, 0f) });
            rig.Controller.OnPathIndex(0);
            for (int i = 0; i < 6; i++)
            {
                rig.Controller.Tick(1f / 30f);
            }

            rig.RenderFrame(0f);
            rig.Controller.SetLocked(true);
            Vec3 lockedClient = rig.Motion.ClientPosition;
            Vec3 lockedVisual = rig.ViewSync.VisualPosition;
            long clientWrites = rig.Motion.ClientPositionWriteCount;

            rig.Controller.OnSkillCast(new SkillCastMessage(1, 0f, new Vec3(102f, 0f, 0f), 0.5f, false));

            checks.True(rig.Motion.ClientPosition.Equals(lockedClient), "锁已生效时收到技能不得移动");
            checks.Equal(clientWrites, rig.Motion.ClientPositionWriteCount, "锁期间不得写 ClientPosition");
            checks.True(rig.ViewSync.VisualPosition.Equals(lockedVisual), "锁期间不得做视觉追赶");
            checks.Equal(VisualAlignmentKind.DeferredWhileLocked, rig.ViewSync.LastSkillAlignment.Kind, "应记录为降级处理");
            checks.True(rig.ViewSync.LastSkillAlignment.IsDeferred, "应标记为延后");
            float expectedVisualError = Vec3.DistanceXZ(lockedVisual, new Vec3(102f, 0f, 0f));
            checks.Near(expectedVisualError, rig.ViewSync.LastSkillAlignment.VisualError, 1e-3f, "应按锁时视觉位置记录视觉误差");
            checks.True(rig.ViewSync.LastSkillAlignment.VisualError > 0.5f, "本场景的视觉误差应大于 0.5m");
            checks.True(rig.Controller.Pending.HasSkillOrigin, "技能原点应进 pending");
            checks.Equal(1, context.Trace.CountOf(MovementEventKind.SkillDegradedWhileLocked), "应记录降级事件");

            for (int i = 0; i < 30; i++)
            {
                rig.Controller.Tick(1f / 30f);
                rig.RenderFrame(1f / 60f);
            }

            checks.True(rig.Motion.ClientPosition.Equals(lockedClient), "锁期间持续不移动");
            checks.True(rig.ViewSync.VisualPosition.Equals(lockedVisual), "锁期间持续不追赶");
            checks.Near(0f, rig.ViewSync.VisualOffset.LengthXZ, 1e-6f, "锁期间不得产生视觉偏移");

            rig.Controller.SetLocked(false);

            checks.NearXZ(new Vec3(102f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "解锁后才把 ClientPosition 校正到 SkillOrigin");
            checks.Equal(VisualAlignmentKind.AlignedBeforeLock, rig.ViewSync.LastSkillAlignment.Kind, "解锁后按阈值对齐");
            checks.False(rig.Controller.Pending.HasAny, "pending 应已清空");

            // 阶段二：锁期间先技能后强同步，按到达顺序应用，后到者覆盖。
            TestMotionRig rig2 = TestMotionRig.Create(new AnalyticTerrain());
            rig2.Controller.Initialize(new Vec3(50f, 0f, 0f));
            rig2.Controller.SetLocked(true);
            rig2.Controller.OnSkillCast(new SkillCastMessage(2, 0f, new Vec3(52f, 0f, 0f), 0.5f, false));
            rig2.Controller.OnStrongSync(new Vec3(60f, 0f, 0f));

            checks.True(rig2.Controller.Pending.HasSkillOrigin && rig2.Controller.Pending.HasStrongSync, "两者都应进 pending");
            checks.NearXZ(new Vec3(50f, 0f, 0f), rig2.Motion.ClientPosition, 1e-4f, "锁期间不移动");

            rig2.Controller.SetLocked(false);

            checks.NearXZ(new Vec3(60f, 0f, 0f), rig2.Motion.ClientPosition, 1e-4f, "后到的强同步应覆盖先到的技能原点");
            checks.Equal(MovementState.Normal, rig2.Controller.State, "强同步后应回到普通状态");
            checks.Note("锁已生效时技能只记录降级；解锁后按到达顺序应用权威校正。");
        }
    }
}
