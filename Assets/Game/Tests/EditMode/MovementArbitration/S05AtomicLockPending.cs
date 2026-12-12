#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 5：原子锁。锁期间服务器坐标与路径只进 pending，不移动；
    /// 击退与技能位移延后；解锁后按顺序应用。
    /// </summary>
    public sealed class S05AtomicLockPending : Scenario
    {
        private const float Tick = 1f / 30f;

        public override string Name => "s05-atomic-lock-pending";

        public override string Requirement => "锁期间服务器坐标/路径只进 pending，不移动；击退/技能位移 deferred；解锁后应用";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));
            rig.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(10f, 0f, 0f) });
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 12; i++)
            {
                rig.Controller.Tick(Tick);
            }

            Vec3 positionBeforeLock = rig.Motion.ClientPosition;
            rig.RenderFrame(0f);
            rig.Controller.SetLocked(true);

            checks.True(rig.Controller.IsLocked, "应进入锁状态");
            checks.True(rig.Motion.ClientPosition.Equals(positionBeforeLock), "锁开始应立即停止，不移动");
            checks.False(rig.Controller.Path.HasPath, "锁开始应取消路径");
            checks.True(rig.ViewSync.IsFrozen, "锁期间 ViewSync 应冻结");
            checks.Equal(MoveMode.Idle, rig.Motion.MoveMode, "锁期间移动模式应为 Idle");

            // 锁期间到达的数据。
            rig.Controller.OnServerPosition(new Vec3(5f, 0f, 0f));
            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(8f, 0f, 0f),
                new Vec3(8f, 0f, 8f)
            });
            rig.Controller.OnPathIndex(1);
            rig.Controller.RequestDisplacement(new DisplacementRequest(DisplacementKind.Knockback, new Vec3(6f, 0f, 0f), 0.2f));
            rig.Controller.RequestDisplacement(new DisplacementRequest(DisplacementKind.SkillMove, new Vec3(7f, 0f, 0f), 0.2f));
            rig.Controller.SetJoystickInput(new Vec3(1f, 0f, 0f));

            long clientWritesBefore = rig.Motion.ClientPositionWriteCount;
            Vec3 visualBefore = rig.ViewSync.VisualPosition;

            for (int i = 0; i < 20; i++)
            {
                rig.Controller.Tick(Tick);
                rig.RenderFrame(1f / 60f);
            }

            checks.True(rig.Motion.ClientPosition.Equals(positionBeforeLock), "锁期间 ClientPosition 不得变化");
            checks.Equal(clientWritesBefore, rig.Motion.ClientPositionWriteCount, "锁期间不得写 ClientPosition");
            checks.True(rig.ViewSync.VisualPosition.Equals(visualBefore), "锁期间视觉位置不得变化");
            checks.True(rig.ViewSync.VisualOffset.LengthXZ <= 1e-6f, "锁期间不得做视觉追赶");
            checks.True(rig.Controller.Pending.HasServerPosition, "服务器坐标应进 pending");
            checks.True(rig.Controller.Pending.HasPath, "路径应进 pending");
            checks.Equal(2, rig.Controller.Pending.Displacements.Count, "击退与技能位移应进 pending");
            checks.Equal(1, rig.Controller.DiscardedInputCount, "锁期间摇杆输入应被丢弃");
            checks.False(rig.Controller.HasActiveDisplacement, "锁期间不得有进行中的位移");

            rig.Controller.SetLocked(false);

            checks.False(rig.Controller.Pending.HasAny, "解锁后 pending 应被清空");
            checks.NearXZ(new Vec3(5f, 0f, 0f), rig.Motion.ClientPosition, 1e-4f, "解锁应先应用最新的服务器坐标");
            checks.True(rig.Controller.HasActiveDisplacement, "deferred 位移应在解锁后开始");
            checks.Equal(MoveMode.Forced, rig.Motion.MoveMode, "应进入强制位移");

            int lockEnded = context.Trace.IndexOf(MovementEventKind.LockEnded);
            int serverApplied = context.Trace.IndexOf(MovementEventKind.ServerPositionApplied, lockEnded);
            int pathApplied = context.Trace.IndexOf(MovementEventKind.PathApplied, lockEnded);
            int displacementStarted = context.Trace.IndexOf(MovementEventKind.DisplacementStarted, lockEnded);
            checks.True(
                lockEnded >= 0 && serverApplied > lockEnded && pathApplied > serverApplied && displacementStarted > pathApplied,
                $"解锁应用顺序应为 服务器坐标 → 路径 → deferred 位移（实际 {lockEnded}/{serverApplied}/{pathApplied}/{displacementStarted}）");

            for (int i = 0; i < 30; i++)
            {
                rig.Controller.Tick(Tick);
            }

            checks.NearXZ(new Vec3(7f, 0f, 0f), rig.Motion.ClientPosition, 1e-3f, "两个 deferred 位移应按到达顺序依次执行");
            checks.Equal(2, context.Trace.CountOf(MovementEventKind.DisplacementFinished), "两个位移都应完成");
            checks.Equal(2, context.Trace.CountOf(MovementEventKind.DisplacementStarted), "锁期间不应提前开始位移，解锁后应恰好开始两次");
            checks.Note("锁期间没有任何 ClientPosition 写入；解锁后按 服务器坐标 → 路径 → deferred 位移 应用。");
        }
    }
}
