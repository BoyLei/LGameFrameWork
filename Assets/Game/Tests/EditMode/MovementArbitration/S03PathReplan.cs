#nullable enable
using System;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// BRIEF 场景 3：路径重规划。新数组没有 PathId，按当前位置投影选前方点安全切换，
    /// 不倒退、不切弯，也不从 index 点重启。
    /// </summary>
    public sealed class S03PathReplan : Scenario
    {
        private const float Tick = 1f / 30f;
        private const float Speed = 5f;

        public override string Name => "s03-path-replan";

        public override string Requirement => "新数组（无 PathId）与当前位置投影/前方点安全切换，不倒退、不切弯";

        public override void Run(ScenarioContext context)
        {
            CheckList checks = context.Checks;
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            rig.Controller.Subscribe(context.Trace);
            rig.Controller.MoveSpeed = Speed;
            rig.Controller.Initialize(new Vec3(0f, 0f, 0f));

            Vec3[] pathA =
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(10f, 0f, 0f),
                new Vec3(10f, 0f, 10f)
            };
            rig.Controller.OnPathPoints(pathA);
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 24; i++)
            {
                rig.Controller.Tick(Tick);
            }

            checks.NearXZ(new Vec3(4f, 0f, 0f), rig.Motion.ClientPosition, 1e-2f, "重规划前应位于 (4,0)");

            // 服务器重规划：新数组 + index + 当前服务器坐标。
            rig.Controller.OnServerPosition(new Vec3(2f, 0f, 0f));
            Vec3[] pathB =
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(5f, 0f, 0f),
                new Vec3(5f, 0f, 8f)
            };
            Vec3 positionBefore = rig.Motion.ClientPosition;
            rig.Controller.OnPathPoints(pathB);
            rig.Controller.OnPathIndex(1);

            PathFollower follower = rig.Controller.Path;
            checks.True(rig.Motion.ClientPosition.Equals(positionBefore), "重规划不得瞬移，也不得回到 index 点");
            checks.Equal(1, follower.ReplanSwitchCount, "应记录一次重规划切换");
            checks.Equal(0, follower.SegmentCancelCount, "重规划不得走显式取消路径");
            checks.Equal(-1, follower.ServerIndex, "新路径的 index 只作参考，不裁剪");
            checks.Equal(1, follower.LastPathIndexHint, "应记录服务器 index 原始值");
            checks.Equal(1, follower.SegmentTargetIndex, "应接入投影所在段的终点 points[1]");
            checks.True(follower.IsBridgeSegment, "应以桥接段接入，位置连续");
            checks.NearXZ(new Vec3(5f, 0f, 0f), follower.SegmentTarget, 1e-4f, "桥接目标应为前方点 (5,0)");
            checks.True(context.Trace.CountOf(MovementEventKind.PathReplanned) == 1, "应记录重规划事件");

            float maxStep = 0f;
            bool monotonic = true;
            bool bendRespected = true;
            float previousX = rig.Motion.ClientPosition.X;
            Vec3 previous = rig.Motion.ClientPosition;

            int iterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++iterations, checks, "s03 沿新路径推进"))
                {
                    break;
                }

                rig.Controller.Tick(Tick);
                Vec3 now = rig.Motion.ClientPosition;
                maxStep = MathF.Max(maxStep, Vec3.DistanceXZ(previous, now));
                if (now.X < previousX - 1e-4f)
                {
                    monotonic = false;
                }

                if (now.Z > 1e-3f && MathF.Abs(now.X - 5f) > 1e-3f)
                {
                    bendRespected = false;
                }

                previous = now;
                previousX = now.X;
            }

            checks.True(maxStep <= Speed * Tick + 1e-3f, $"重规划后不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.True(monotonic, "重规划后不得倒退");
            checks.True(bendRespected, "必须先走到弯道顶点 (5,0) 再转向，不得切弯");
            checks.NearXZ(new Vec3(5f, 0f, 8f), rig.Motion.ClientPosition, 1e-3f, "应沿新路径走到终点");
            checks.Note("重规划按当前位置投影选前方点；index=0 不会让客户端回到新路径起点。");
        }
    }
}
