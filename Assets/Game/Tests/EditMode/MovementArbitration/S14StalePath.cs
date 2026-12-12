#nullable enable
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 14：无 PathId 时的数组识别。延长数组按同路径处理；
    /// 已消费前缀的旧副本被丢弃，当前段不受影响。
    /// </summary>
    public sealed class S14StalePath : Scenario
    {
        private const float Tick = 1f / 30f;

        public override string Name => "s14-stale-path";

        public override string Requirement => "无 PathId 时靠前缀识别：延长数组按同路径合并，旧副本丢弃，均不得影响当前段";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));

            Vec3[] path =
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(4f, 0f, 0f),
                new Vec3(8f, 0f, 0f),
                new Vec3(12f, 0f, 0f)
            };
            rig.Controller.OnPathPoints(path);
            rig.Controller.OnPathIndex(0);

            // 走到第二段：当前目标 points[2]。
            int warmupIterations = 0;
            while (rig.Controller.Path.SegmentTargetIndex != 2)
            {
                if (!ScenarioLoop.ShouldContinue(++warmupIterations, checks, "s14 走到第二段"))
                {
                    break;
                }

                rig.Controller.Tick(Tick);
            }

            PathFollower follower = rig.Controller.Path;
            int targetBefore = follower.SegmentTargetIndex;
            float progressBefore = follower.SegmentProgress;
            int startsBefore = follower.SegmentStartCount;
            Vec3 positionBefore = rig.Motion.ClientPosition;

            // 旧副本：已消费前缀。
            rig.Controller.OnPathPoints(new[] { new Vec3(0f, 0f, 0f), new Vec3(4f, 0f, 0f) });

            checks.Equal(4, follower.PointCount, "旧副本不得缩短当前路径");
            checks.Equal(targetBefore, follower.SegmentTargetIndex, "旧副本不得改变当前段");
            checks.Near(progressBefore, follower.SegmentProgress, 1e-6f, "旧副本不得改变段内进度");
            checks.Equal(startsBefore, follower.SegmentStartCount, "旧副本不得重启段");
            checks.True(rig.Motion.ClientPosition.Equals(positionBefore), "旧副本不得改变位置");
            checks.Equal(0, follower.SegmentCancelCount, "旧副本不得取消段");
            checks.Equal(1, context.Trace.CountOf(MovementEventKind.PathStaleDropped), "应记录旧副本丢弃");

            // 延长数组：同路径。
            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(4f, 0f, 0f),
                new Vec3(8f, 0f, 0f),
                new Vec3(12f, 0f, 0f),
                new Vec3(16f, 0f, 0f)
            });

            checks.Equal(5, follower.PointCount, "延长数组应被接受");
            checks.Equal(targetBefore, follower.SegmentTargetIndex, "延长数组不得改变当前段");
            checks.Near(progressBefore, follower.SegmentProgress, 1e-6f, "延长数组不得改变段内进度");
            checks.Equal(startsBefore, follower.SegmentStartCount, "延长数组不得重启段");
            checks.Equal(0, follower.ReplanSwitchCount, "延长数组不得被当成重规划");
            checks.Equal(0, follower.InterruptedSegmentCount, "延长数组不得替换未走完的段");

            float maxStep = 0f;
            Vec3 previous = rig.Motion.ClientPosition;
            int tailIterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++tailIterations, checks, "s14 走到路径终点"))
                {
                    break;
                }

                rig.Controller.Tick(Tick);
                Vec3 now = rig.Motion.ClientPosition;
                maxStep = System.MathF.Max(maxStep, Vec3.DistanceXZ(previous, now));
                previous = now;
            }

            checks.NearXZ(new Vec3(16f, 0f, 0f), rig.Motion.ClientPosition, 1e-3f, "应沿延长后的路径走到终点");
            checks.True(maxStep <= 5f * Tick + 1e-3f, $"不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.Note("无 PathId 时：延长按同路径合并，已消费前缀按旧副本丢弃。");
        }
    }
}
