#nullable enable
using System;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 2：路径 index 合并。同一条路径 index 前进时只裁剪已消费点，
    /// 不 kill 当前段、不重启、不瞬移。
    /// </summary>
    public sealed class S02PathIndexMerge : Scenario
    {
        private const float Tick = 1f / 30f;
        private const float Speed = 5f;

        public override string Name => "s02-path-index-merge";

        public override string Requirement => "同一条路径 index 前进时只裁剪已消费点，不 kill 当前段、不重启、不瞬移";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.MoveSpeed = Speed;
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));

            Vec3[] path =
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(4f, 0f, 0f),
                new Vec3(8f, 0f, 0f),
                new Vec3(12f, 0f, 0f),
                new Vec3(16f, 0f, 0f)
            };
            rig.Controller.OnPathPoints(path);
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 6; i++)
            {
                rig.Controller.Tick(Tick);
            }

            PathFollower follower = rig.Controller.Path;
            checks.Near(1f, rig.Motion.ClientPosition.X, 1e-2f, "应沿路径前进 1m");
            checks.Equal(1, follower.SegmentTargetIndex, "当前段目标应为 points[1]");

            int targetIndexBefore = follower.SegmentTargetIndex;
            float progressBefore = follower.SegmentProgress;
            Vec3 targetBefore = follower.SegmentTarget;
            int segmentStartsBefore = follower.SegmentStartCount;
            Vec3 positionBefore = rig.Motion.ClientPosition;

            // index 前进：只更新裁剪提示。
            rig.Controller.OnPathIndex(2);

            checks.Equal(targetIndexBefore, follower.SegmentTargetIndex, "index 更新不得改变当前段目标");
            checks.Near(progressBefore, follower.SegmentProgress, 1e-6f, "index 更新不得改变段内进度");
            checks.True(follower.SegmentTarget.Equals(targetBefore), "index 更新不得改变当前段终点");
            checks.Equal(segmentStartsBefore, follower.SegmentStartCount, "index 更新不得重启段");
            checks.Equal(0, follower.InterruptedSegmentCount, "index 更新不得替换未走完的段");
            checks.Equal(0, follower.SegmentCancelCount, "index 更新不得取消段");
            checks.True(rig.Motion.ClientPosition.Equals(positionBefore), "index 更新不得瞬移");
            checks.Equal(2, follower.ServerIndex, "index 前进应记录为裁剪提示");

            // index 相同或落后：忽略。
            rig.Controller.OnPathIndex(2);
            rig.Controller.OnPathIndex(1);
            checks.Equal(2, follower.ServerIndex, "相同或落后的 index 应被忽略");
            checks.Equal(2, context.Trace.CountOf(MovementEventKind.PathIndexIgnored), "相同或落后的 index 应记录为忽略");

            float maxStep = 0f;
            bool monotonic = true;
            float previousX = rig.Motion.ClientPosition.X;

            // 走完当前段：index 只领先到下一个点时不裁剪。
            int firstSegmentIterations = 0;
            while (follower.SegmentTargetIndex == 1)
            {
                if (!ScenarioLoop.ShouldContinue(++firstSegmentIterations, checks, "s02 走完当前段"))
                {
                    break;
                }

                Step(rig, ref maxStep, ref monotonic, ref previousX);
            }

            checks.True(maxStep <= Speed * Tick + 1e-3f, $"移动中不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.True(monotonic, "不得倒退");
            checks.Equal(0, follower.SkippedVertexCount, "index 未超过下一个点时不应裁剪");
            checks.Equal(2, follower.SegmentTargetIndex, "走完当前段后应继续前往 points[2]");
            checks.True(IsAtOrJustPastSegmentEnd(rig.Motion.ClientPosition.X, 4f), "应在当前段终点切换（同一 tick 内可继续走完剩余距离）");

            // index 继续前进到 4：当前段（points[2]）走完后裁剪已消费点 points[3]。
            rig.Controller.OnPathIndex(4);
            checks.Equal(2, follower.SegmentTargetIndex, "index 再次前进仍不得 kill 当前段");
            checks.Equal(0, follower.InterruptedSegmentCount, "index 再次前进不得替换未走完的段");

            int secondSegmentIterations = 0;
            while (follower.SegmentTargetIndex == 2)
            {
                if (!ScenarioLoop.ShouldContinue(++secondSegmentIterations, checks, "s02 走完第二段"))
                {
                    break;
                }

                Step(rig, ref maxStep, ref monotonic, ref previousX);
            }

            checks.True(IsAtOrJustPastSegmentEnd(rig.Motion.ClientPosition.X, 8f), "裁剪应发生在当前段终点");
            checks.Equal(1, follower.SkippedVertexCount, "应裁剪 1 个已消费点");
            checks.Equal(4, follower.SegmentTargetIndex, "裁剪后应直接前往 points[4]");
            checks.Equal(0, follower.InterruptedSegmentCount, "裁剪不得替换未走完的段");

            int tailIterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++tailIterations, checks, "s02 走完剩余路径"))
                {
                    break;
                }

                Step(rig, ref maxStep, ref monotonic, ref previousX);
            }

            checks.NearXZ(new Vec3(16f, 0f, 0f), rig.Motion.ClientPosition, 1e-3f, "应沿路径走到终点");
            checks.True(maxStep <= Speed * Tick + 1e-3f, $"全程不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.True(monotonic, "全程不得倒退");
            checks.Equal(0, follower.SegmentCancelCount, "全程不得取消段");
            checks.Equal(0, follower.ReplanSwitchCount, "同路径 index 更新不得被当成重规划");
            checks.True(context.Trace.CountOf(MovementEventKind.PathCompleted) >= 1, "路径应正常走完");
            checks.Note("裁剪只在当前段走完后生效；index 领先一个点时不裁剪，领先多个点时裁剪已消费点。");
        }

        private static bool IsAtOrJustPastSegmentEnd(float actualX, float segmentEndX) =>
            actualX >= segmentEndX - 1e-3f && actualX <= segmentEndX + Speed * Tick + 1e-3f;

        private static void Step(TestMotionRig rig, ref float maxStep, ref bool monotonic, ref float previousX)
        {
            Vec3 before = rig.Motion.ClientPosition;
            rig.Controller.Tick(Tick);
            Vec3 after = rig.Motion.ClientPosition;
            maxStep = MathF.Max(maxStep, Vec3.DistanceXZ(before, after));
            if (after.X < previousX - 1e-4f)
            {
                monotonic = false;
            }

            previousX = after.X;
        }
    }
}
