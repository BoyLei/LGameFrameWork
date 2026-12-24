#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 4：index 先于路径到达。index 先缓存，路径到齐再应用；同一帧多个 index 只保留最后一个。
    /// </summary>
    public sealed class S04IndexBeforePath : Scenario
    {
        private static readonly Vec3[] Path =
        {
            new Vec3(0f, 0f, 0f),
            new Vec3(4f, 0f, 0f),
            new Vec3(4f, 0f, 4f),
            new Vec3(8f, 0f, 4f)
        };

        public override string Name => "s04-index-before-path";

        public override string Requirement => "缓存 index，路径到齐再应用；同帧多个 index 只处理最后一个";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;

            // 情况一：首次进入（AOI 首次创建）：落在服务器坐标，目标为 index 点。
            TestMotionRig fresh = TestMotionRig.Create(new AnalyticTerrain());
            fresh.Controller.Subscribe(context.Trace);
            fresh.Controller.Initialize(new Vec3(0f, 0f, 0f));

            fresh.Controller.OnPathIndex(1);
            fresh.Controller.OnPathIndex(3);

            checks.Equal(3, fresh.Controller.Path.CachedIndexBeforePath, "同一帧多个 index 只应保留最后一个");
            checks.False(fresh.Controller.Path.HasPath, "只有 index 时不应产生路径");
            checks.Equal(2, context.Trace.CountOf(MovementEventKind.PathIndexCached), "应记录两次 index 缓存");

            Vec3 idlePosition = fresh.Motion.ClientPosition;
            for (int i = 0; i < 10; i++)
            {
                fresh.Controller.Tick(1f / 30f);
            }

            checks.True(fresh.Motion.ClientPosition.Equals(idlePosition), "路径未到时不应移动");

            // 服务器坐标先落位，index 3 是当前目标点（8,4）。
            fresh.Controller.OnServerPosition(new Vec3(6f, 0f, 4f));
            checks.NearXZ(new Vec3(6f, 0f, 4f), fresh.Motion.ClientPosition, 1e-4f, "首次进入应落在服务器坐标");

            fresh.Controller.OnPathPoints(Path);

            checks.NearXZ(new Vec3(6f, 0f, 4f), fresh.Motion.ClientPosition, 1e-4f, "收到路径不得瞬移到 index 点");
            checks.Near(fresh.Terrain.SampleHeight(6f, 4f), fresh.Motion.ClientPosition.Y, 1e-4f, "落点 Y 应来自地形");
            checks.Equal(3, fresh.Controller.Path.LastPathIndexHint, "应记录路径携带的 index");
            checks.Equal(-1, fresh.Controller.Path.CachedIndexBeforePath, "缓存的 index 应在路径到齐后消费");
            checks.True(fresh.Controller.Path.HasActiveSegment, "应以 index 点为目标继续走");
            checks.Equal(3, fresh.Controller.Path.SegmentTargetIndex, "目标应为 index 3");
            checks.NearXZ(new Vec3(8f, 0f, 4f), fresh.Controller.Path.SegmentTarget, 1e-4f, "目标点应为 (8,4)");

            int walkIterations = 0;
            while (fresh.Controller.Path.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++walkIterations, checks, "s04 首次进入走向 index 目标"))
                {
                    break;
                }

                fresh.Controller.Tick(1f / 30f);
            }

            checks.NearXZ(new Vec3(8f, 0f, 4f), fresh.Motion.ClientPosition, 1e-3f, "应走到 index 目标点");

            // 情况二：已经在移动的实体：不吸附，按服务器坐标 + index 选前方目标。
            TestMotionRig moving = TestMotionRig.Create(new AnalyticTerrain());
            moving.Controller.Initialize(new Vec3(0f, 0f, 0f));
            moving.Controller.SetJoystickInput(new Vec3(1f, 0f, 0f));
            moving.Controller.Tick(1f / 30f);

            // 摇杆还在时服务器坐标只存不校正，避免把客户端拉回服务器位置。
            moving.Controller.OnServerPosition(new Vec3(0.5f, 0f, 0f));
            moving.Controller.SetJoystickInput(Vec3.Zero);
            Vec3 beforePath = moving.Motion.ClientPosition;

            moving.Controller.OnPathIndex(1);
            checks.Equal(1, moving.Controller.Path.CachedIndexBeforePath, "index 应先缓存");
            moving.Controller.OnPathPoints(Path);

            checks.True(moving.Motion.ClientPosition.Equals(beforePath), "运行中收到路径不得瞬移到 index 点");
            checks.Equal(-1, moving.Controller.Path.ServerIndex, "投影接入时 index 只作参考，不裁剪");
            checks.Equal(1, moving.Controller.Path.LastPathIndexHint, "应记录 index 原始值");
            checks.True(moving.Controller.Path.HasActiveSegment, "应以服务器坐标 + index 选前方目标");
            checks.Equal(1, moving.Controller.Path.SegmentTargetIndex, "目标应为 index 1 的点 (4,0)");
            checks.NearXZ(new Vec3(4f, 0f, 0f), moving.Controller.Path.SegmentTarget, 1e-4f, "目标点应为 (4,0)");

            // 情况三：客户端已越过 index 目标、还没到下一段终点：目标应为 index+1。
            TestMotionRig ahead = TestMotionRig.Create(new AnalyticTerrain());
            ahead.Controller.Initialize(new Vec3(4f, 0f, 1f));
            ahead.Controller.SetJoystickInput(new Vec3(0f, 0f, 1f));
            ahead.Controller.Tick(1f / 30f);
            ahead.Controller.OnServerPosition(new Vec3(2f, 0f, 0f));
            ahead.Controller.SetJoystickInput(Vec3.Zero);
            Vec3 aheadBefore = ahead.Motion.ClientPosition;

            ahead.Controller.OnPathIndex(1);
            ahead.Controller.OnPathPoints(Path);

            checks.True(ahead.Motion.ClientPosition.Equals(aheadBefore), "越过目标时不得瞬移");
            checks.Equal(2, ahead.Controller.Path.SegmentTargetIndex, "客户端已过 index 1，应把 index 2 作为目标");
            checks.NearXZ(new Vec3(4f, 0f, 4f), ahead.Controller.Path.SegmentTarget, 1e-4f, "目标应为 points[2]");

            // 情况四：服务器 index=-1 表示停止并清理路径。
            TestMotionRig stop = TestMotionRig.Create(new AnalyticTerrain());
            stop.Controller.Subscribe(context.Trace);
            stop.Controller.Initialize(new Vec3(0f, 0f, 0f));
            stop.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(10f, 0f, 0f) });
            stop.Controller.OnPathIndex(0);
            for (int i = 0; i < 6; i++)
            {
                stop.Controller.Tick(1f / 30f);
            }

            Vec3 beforeStop = stop.Motion.ClientPosition;
            stop.Controller.OnPathIndex(-1);
            checks.False(stop.Controller.Path.HasPath, "index=-1 应清理路径");
            checks.Equal(-1, stop.Controller.Path.SegmentTargetIndex, "index=-1 应结束当前段");

            for (int i = 0; i < 6; i++)
            {
                stop.Controller.Tick(1f / 30f);
            }

            checks.True(stop.Motion.ClientPosition.Equals(beforeStop), "index=-1 后应停止移动");
            checks.True(context.Trace.CountOf(MovementEventKind.PathCleared) == 1, "应记录 PathCleared");
            checks.Note("首次进入落在服务器坐标后走向 index 目标；运行中不吸附，按服务器坐标和 index 选前方点；index=-1 停止。");
        }
    }
}
