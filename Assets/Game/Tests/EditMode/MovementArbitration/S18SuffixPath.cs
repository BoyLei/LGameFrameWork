#nullable enable
using System;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 18：服务器裁掉已消费前缀，只发送剩余后缀。应按同路径合并，
    /// 保留当前段，把 index 映射到当前数组，不得误判重规划或切弯。
    /// </summary>
    public sealed class S18SuffixPath : Scenario
    {
        private const float Tick = 1f / 30f;
        private const float Speed = 5f;

        public override string Name => "s18-suffix-path";

        public override string Requirement => "服务器只发剩余后缀时按同路径合并，保留当前段并把 index 映射到当前数组";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.MoveSpeed = Speed;
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));

            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(10f, 0f, 0f),
                new Vec3(10f, 0f, 10f),
                new Vec3(10f, 0f, 20f)
            });
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 30; i++)
            {
                rig.Controller.Tick(Tick);
            }

            PathFollower follower = rig.Controller.Path;
            checks.Near(5f, rig.Motion.ClientPosition.X, 1e-2f, "重规划前应位于 (5,0)");
            checks.Equal(1, follower.SegmentTargetIndex, "当前段目标应为 points[1]");

            int targetBefore = follower.SegmentTargetIndex;
            float progressBefore = follower.SegmentProgress;
            int startsBefore = follower.SegmentStartCount;
            Vec3 positionBefore = rig.Motion.ClientPosition;

            // index 先于剩余后缀到达：index 0 相对新数组，应映射为当前数组的 points[1]。
            rig.Controller.OnPathIndex(0);
            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(10f, 0f, 0f),
                new Vec3(10f, 0f, 10f),
                new Vec3(10f, 0f, 20f)
            });

            checks.Equal(4, follower.PointCount, "剩余后缀应合并到当前数组，保留完整路径");
            checks.Equal(targetBefore, follower.SegmentTargetIndex, "后缀合并不得改变当前段目标");
            checks.Near(progressBefore, follower.SegmentProgress, 1e-6f, "后缀合并不得改变段内进度");
            checks.Equal(startsBefore, follower.SegmentStartCount, "后缀合并不得重启段");
            checks.True(rig.Motion.ClientPosition.Equals(positionBefore), "后缀合并不得瞬移");
            checks.Equal(0, follower.ReplanSwitchCount, "后缀不得被当成重规划");
            checks.Equal(0, follower.SegmentCancelCount, "后缀不得取消当前段");
            checks.Equal(0, follower.SkippedVertexCount, "index 未超过下一个点时不得裁剪");
            checks.Equal(1, follower.ServerIndex, "index 0 应映射为当前数组的 points[1]");
            checks.Equal(0, follower.LastPathIndexHint, "应记录数组携带的服务器 index 原始值");
            checks.True(context.Trace.CountOf(MovementEventKind.PathReplanned) == 0, "不得记录重规划事件");

            // 后缀之后再收到 index 1：仍按后缀偏移映射到 points[2]。
            rig.Controller.OnPathIndex(1);
            checks.Equal(2, follower.ServerIndex, "后缀之后的 index 也应按偏移映射");
            checks.Equal(0, follower.SkippedVertexCount, "index 只作裁剪提示，不立即跳点");

            float maxStep = 0f;
            bool bendRespected = true;
            Vec3 previous = rig.Motion.ClientPosition;

            int iterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++iterations, checks, "s18 沿路径走到终点"))
                {
                    break;
                }

                rig.Controller.Tick(Tick);
                Vec3 now = rig.Motion.ClientPosition;
                maxStep = MathF.Max(maxStep, Vec3.DistanceXZ(previous, now));
                if (now.Z > 1e-3f && MathF.Abs(now.X - 10f) > 1e-3f)
                {
                    bendRespected = false;
                }

                previous = now;
            }

            checks.True(bendRespected, "必须先走到弯点 (10,0) 再转向");
            checks.True(maxStep <= Speed * Tick + 1e-3f, $"不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.NearXZ(new Vec3(10f, 0f, 20f), rig.Motion.ClientPosition, 1e-3f, "应沿路径走到终点");
            checks.Note("后缀数组保持当前段；index 0 映射到 points[1]，不裁剪、不切弯。");
        }
    }
}
