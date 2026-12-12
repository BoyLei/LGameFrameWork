#nullable enable
using System;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 17：重规划入口落在弯点，且新路径带重复点。
    /// 必须把弯点作为入口，重复点不得造成跳过弯道或重启当前段。
    /// </summary>
    public sealed class S17ReplanBendDuplicate : Scenario
    {
        private const float Tick = 1f / 30f;
        private const float Speed = 5f;

        public override string Name => "s17-replan-bend-duplicate";

        public override string Requirement => "投影落在弯点时保留弯点接入；新路径重复点不得切弯或瞬移";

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
                new Vec3(20f, 0f, 0f)
            });
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 12; i++)
            {
                rig.Controller.Tick(Tick);
            }

            checks.Near(2f, rig.Motion.ClientPosition.X, 1e-2f, "重规划前应位于 (2,0)");

            rig.Controller.OnServerPosition(new Vec3(1f, 0f, 0f));
            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(4f, 0f, 0f),
                new Vec3(4f, 0f, 0f),
                new Vec3(4f, 0f, 5f)
            });
            rig.Controller.OnPathIndex(1);

            PathFollower follower = rig.Controller.Path;
            checks.Equal(1, follower.ReplanSwitchCount, "应记录一次重规划");
            checks.Equal(1, follower.InterruptedSegmentCount, "一次重规划只应记一次段替换");
            checks.Equal(1, follower.SegmentTargetIndex, "应把弯点 points[1] 作为入口，不跳过弯点");
            checks.NearXZ(new Vec3(4f, 0f, 0f), follower.SegmentTarget, 1e-4f, "入口目标应为弯点 (4,0)");
            checks.True(follower.IsBridgeSegment, "应以桥接段接入");
            checks.Equal(0, follower.SegmentCancelCount, "重规划不得走显式取消路径");

            float maxStep = 0f;
            bool bendReached = false;
            bool bendRespected = true;
            Vec3 previous = rig.Motion.ClientPosition;

            int iterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++iterations, checks, "s17 沿新路径推进"))
                {
                    break;
                }

                rig.Controller.Tick(Tick);
                Vec3 now = rig.Motion.ClientPosition;
                maxStep = MathF.Max(maxStep, Vec3.DistanceXZ(previous, now));
                if (MathF.Abs(now.X - 4f) <= 1e-3f && now.Z <= 1e-3f)
                {
                    bendReached = true;
                }

                if (now.Z > 1e-3f && MathF.Abs(now.X - 4f) > 1e-3f)
                {
                    bendRespected = false;
                }

                previous = now;
            }

            checks.True(bendReached, "必须先经过弯点 (4,0)");
            checks.True(bendRespected, "弯点未到前不得切弯");
            checks.True(maxStep <= Speed * Tick + 1e-3f, $"重复点不得造成瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.NearXZ(new Vec3(4f, 0f, 5f), rig.Motion.ClientPosition, 1e-3f, "应沿新路径走到终点");
            checks.Note("投影落在弯点时入口取段终点；重复点以零长度段在到达弯点后立即消费。");
        }
    }
}
