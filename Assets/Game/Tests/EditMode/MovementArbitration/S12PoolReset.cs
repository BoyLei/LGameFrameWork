#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 12：池化与重置。归还前必须清理路径、锁、pending、VisualOffset 和订阅状态；
    /// 带残留状态的对象不回到库存。
    /// </summary>
    public sealed class S12PoolReset : Scenario
    {
        public override string Name => "s12-pool-reset";

        public override string Requirement => "重置路径、锁、pending、VisualOffset、订阅状态；带残留的对象不回到库存";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            var terrain = new AnalyticTerrain();
            var pool = new TestMotionRigPool(terrain);
            TestMotionRig rig = pool.Rent();
            rig.Controller.Subscribe(context.Trace);

            // 制造一轮完整状态：路径、锁、pending、deferred 位移、摇杆。
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));
            rig.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(10f, 0f, 0f) });
            rig.Controller.OnPathIndex(0);
            rig.Controller.Tick(1f / 30f);
            rig.Controller.SetLocked(true);
            rig.Controller.OnServerPosition(new Vec3(5f, 0f, 0f));
            rig.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(8f, 0f, 8f) });
            rig.Controller.RequestDisplacement(new DisplacementRequest(DisplacementKind.Knockback, new Vec3(6f, 0f, 0f), 0.2f));
            rig.Controller.SetJoystickInput(new Vec3(1f, 0f, 0f));
            rig.RenderFrame(0f);

            checks.True(rig.HasLeftoverState, "应能检测到残留状态");
            checks.False(pool.Return(rig), "带残留状态的对象不应回到库存");
            checks.Equal(0, pool.StockCount, "库存应保持为空");

            // 正确清理：订阅方退订 + 重置。
            rig.Controller.Unsubscribe(context.Trace);
            rig.Reset();

            checks.False(rig.HasLeftoverState, "退订并重置后不应有残留状态");
            checks.True(pool.Return(rig), "干净对象应回到库存");
            checks.Equal(1, pool.StockCount, "库存应有 1 个对象");

            TestMotionRig reused = pool.Rent();
            checks.True(ReferenceEquals(rig, reused), "应复用同一实例");
            checks.Equal(0, reused.Controller.ObserverCount, "订阅应已清空");
            checks.False(reused.Controller.IsLocked, "锁状态应已清空");
            checks.False(reused.Controller.Pending.HasAny, "pending 应已清空");
            checks.False(reused.Controller.Path.HasPath, "路径应已清空");
            checks.False(reused.Controller.HasActiveDisplacement, "位移队列应已清空");
            checks.Near(0f, reused.ViewSync.VisualOffset.LengthXZ, 1e-6f, "VisualOffset 应归零");
            checks.False(reused.ViewSync.IsFrozen, "视觉不应残留冻结");
            checks.NearXZ(Vec3.Zero, reused.Motion.ClientPosition, 1e-6f, "位置应回到重置原点");
            checks.Near(terrain.SampleHeight(0f, 0f), reused.Motion.ClientPosition.Y, 1e-6f, "重置后的 Y 仍来自地形");
            checks.Equal(MoveMode.Idle, reused.Motion.MoveMode, "移动模式应为 Idle");

            // 上一轮观察者不应再收到事件；新一轮应正常工作。
            int oldEventCount = context.Trace.Events.Count;
            var newTrace = new MovementTraceRecorder();
            reused.Controller.Subscribe(newTrace);
            reused.Controller.Initialize(new Vec3(0f, 0f, 0f));
            reused.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(10f, 0f, 0f) });
            reused.Controller.OnPathIndex(0);
            for (int i = 0; i < 30; i++)
            {
                reused.Controller.Tick(1f / 30f);
            }

            checks.Equal(oldEventCount, context.Trace.Events.Count, "上一轮观察者不应再收到事件");
            checks.True(newTrace.Events.Count > 0, "新一轮应正常产生事件");
            checks.Near(5f, reused.Motion.ClientPosition.X, 1e-2f, "复借后应能正常移动");
            checks.True(reused.Controller.Path.HasActiveSegment, "复借后路径应正常推进");
            checks.Note("带残留状态的对象被拒绝归还；退订 + 重置后的对象可安全复借。");
        }
    }
}
