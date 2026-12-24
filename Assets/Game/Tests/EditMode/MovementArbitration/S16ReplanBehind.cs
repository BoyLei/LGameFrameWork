#nullable enable
using System;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 16：新路径整体在当前位置身后。移动中不得切到身后入口倒退，
    /// 应保持当前段，走到段末安全点后再按最近点接入，且必须经过新路径弯点。
    /// </summary>
    public sealed class S16ReplanBehind : Scenario
    {
        private const float Tick = 1f / 30f;
        private const float Speed = 5f;

        public override string Name => "s16-replan-behind";

        public override string Requirement => "新路径整体在身后：移动中不倒退，延后到当前段安全点接入，且不切弯";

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
                new Vec3(100f, 0f, 0f)
            });
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 300; i++)
            {
                rig.Controller.Tick(Tick);
            }

            checks.Near(50f, rig.Motion.ClientPosition.X, 1e-2f, "重规划前应位于 x≈50");

            PathFollower follower = rig.Controller.Path;
            int targetIndexBefore = follower.SegmentTargetIndex;
            int startsBefore = follower.SegmentStartCount;
            Vec3 positionBefore = rig.Motion.ClientPosition;

            // 新路径整体位于身后：最近入口 (40,0) 在 -X 方向。
            rig.Controller.OnServerPosition(new Vec3(0f, 0f, 0f));
            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(40f, 0f, 0f),
                new Vec3(40f, 0f, 10f)
            });
            rig.Controller.OnPathIndex(0);

            checks.True(rig.Motion.ClientPosition.Equals(positionBefore), "收到新路径不得瞬移");
            checks.Equal(2, follower.PointCount, "移动中应保留当前路径数组");
            checks.Equal(targetIndexBefore, follower.SegmentTargetIndex, "应保持当前段目标");
            checks.True(follower.HasDeferredReplan, "整体在身后的重规划应被延后");
            checks.Equal(1, follower.DeferredReplanCount, "应记录一次延后");
            checks.Equal(0, follower.ReplanSwitchCount, "移动中不得切换路径");
            checks.Equal(0, follower.SegmentCancelCount, "延后重规划不得走显式取消路径");
            checks.Equal(startsBefore, follower.SegmentStartCount, "延后重规划不得重启段");
            checks.True(context.Trace.CountOf(MovementEventKind.PathReplanDeferred) == 1, "应记录延后重规划事件");
            checks.True(context.Trace.CountOf(MovementEventKind.PathReplanned) == 0, "安全点前不得应用重规划");

            float maxStep = 0f;
            bool backwardBeforeSafePoint = false;
            bool bendReached = false;
            bool bendRespected = true;
            Vec3 safePointTarget = Vec3.Zero;
            Vec3 previous = rig.Motion.ClientPosition;

            int iterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++iterations, checks, "s16 走到安全点并接入新路径"))
                {
                    break;
                }

                int appliedBeforeTick = follower.DeferredReplanAppliedCount;
                bool beforeSafePoint = appliedBeforeTick == 0;
                rig.Controller.Tick(Tick);
                Vec3 now = rig.Motion.ClientPosition;
                maxStep = MathF.Max(maxStep, Vec3.DistanceXZ(previous, now));

                // 安全点切换发生在这一 tick 内时，切换后的位移不属于“安全点前倒退”。
                if (beforeSafePoint && follower.DeferredReplanAppliedCount == 0 && now.X < previous.X - 1e-4f)
                {
                    backwardBeforeSafePoint = true;
                }

                if (appliedBeforeTick == 0 && follower.DeferredReplanAppliedCount == 1)
                {
                    safePointTarget = follower.SegmentTarget;
                }

                if (MathF.Abs(now.X - 40f) <= 1e-3f && now.Z <= 1e-3f)
                {
                    bendReached = true;
                }

                if (now.Z > 1e-3f && MathF.Abs(now.X - 40f) > 1e-3f)
                {
                    bendRespected = false;
                }

                previous = now;
            }

            checks.False(backwardBeforeSafePoint, "安全点前不得倒退");
            checks.True(bendReached, "接入后必须先经过弯点 (40,0)");
            checks.True(bendRespected, "弯点未到前不得切弯");
            checks.True(maxStep <= Speed * Tick + 1e-3f, $"全程不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.False(follower.HasDeferredReplan, "安全点后延后重规划应已接入");
            checks.Equal(1, follower.DeferredReplanAppliedCount, "应在安全点接入一次延后重规划");
            checks.NearXZ(new Vec3(40f, 0f, 0f), safePointTarget, 1e-4f, "安全点后应接入新路径弯点 (40,0)");
            checks.NearXZ(new Vec3(40f, 0f, 10f), rig.Motion.ClientPosition, 1e-3f, "应沿新路径走到终点");
            checks.True(context.Trace.CountOf(MovementEventKind.PathReplanned) == 1, "安全点接入应记录一次重规划事件");
            checks.Note("新路径整体在身后时不立即桥接；当前段走完后在安全点按最近点接入，并保留弯点 (40,0)。");
        }
    }
}
