#nullable enable
using System;
using LGame.Game.Entities.Motion;
using LGame.Game.Views.Motion;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 附加场景 19：新路径是回环，最近的投影候选包含回到身后的旧位置。
    /// 只能接入前方弯点并按新路径顺序走完回环，不得跳到最近的返回段或倒退。
    /// </summary>
    public sealed class S19ReplanLoop : Scenario
    {
        private const float Tick = 1f / 30f;
        private const float Speed = 5f;

        public override string Name => "s19-replan-loop";

        public override string Requirement => "回环路径按前方弯点接入并顺序走完，不被最近距离拉回返回段";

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
                new Vec3(20f, 0f, 0f),
                new Vec3(30f, 0f, 0f)
            });
            rig.Controller.OnPathIndex(0);

            for (int i = 0; i < 90; i++)
            {
                rig.Controller.Tick(Tick);
            }

            checks.Near(15f, rig.Motion.ClientPosition.X, 1e-2f, "重规划前应位于 (15,0)");

            PathFollower follower = rig.Controller.Path;
            Vec3 positionBefore = rig.Motion.ClientPosition;

            // 回环：第一条边与旧路径同向，返回段 (10,0)→(0,0) 离当前位置也很近。
            rig.Controller.OnServerPosition(new Vec3(10f, 0f, 0f));
            rig.Controller.OnPathPoints(new[]
            {
                new Vec3(0f, 0f, 0f),
                new Vec3(20f, 0f, 0f),
                new Vec3(20f, 0f, -5f),
                new Vec3(10f, 0f, -5f),
                new Vec3(10f, 0f, 0f),
                new Vec3(0f, 0f, 0f)
            });
            rig.Controller.OnPathIndex(1);

            checks.True(rig.Motion.ClientPosition.Equals(positionBefore), "回环重规划不得瞬移");
            checks.Equal(1, follower.ReplanSwitchCount, "应记录一次重规划");
            checks.Equal(0, follower.DeferredReplanCount, "存在前方弯点时不得延后");
            checks.Equal(1, follower.SegmentTargetIndex, "应接入前方弯点 points[1]");
            checks.NearXZ(new Vec3(20f, 0f, 0f), follower.SegmentTarget, 1e-4f, "入口目标应为 (20,0)");

            int[] expectedTargets = { 2, 3, 4, 5 };
            int nextExpected = 0;
            bool orderRespected = true;
            bool bendReached = false;
            float minDistanceToBend = float.MaxValue;
            float maxStep = 0f;
            Vec3 previous = rig.Motion.ClientPosition;

            int iterations = 0;
            while (follower.HasActiveSegment)
            {
                if (!ScenarioLoop.ShouldContinue(++iterations, checks, "s19 走完回环"))
                {
                    break;
                }

                rig.Controller.Tick(Tick);
                Vec3 now = rig.Motion.ClientPosition;
                maxStep = MathF.Max(maxStep, Vec3.DistanceXZ(previous, now));
                minDistanceToBend = MathF.Min(minDistanceToBend, Vec3.DistanceXZ(now, new Vec3(20f, 0f, 0f)));
                if (Vec3.DistanceXZ(now, new Vec3(20f, 0f, 0f)) <= 1e-2f)
                {
                    bendReached = true;
                }

                int target = follower.SegmentTargetIndex;
                if (target != -1 && target != 1)
                {
                    if (nextExpected < expectedTargets.Length && target == expectedTargets[nextExpected])
                    {
                        nextExpected++;
                    }
                    else if (nextExpected < expectedTargets.Length && target > expectedTargets[nextExpected])
                    {
                        orderRespected = false;
                    }
                }

                previous = now;
            }

            checks.True(bendReached, "必须先经过弯点 (20,0)");
            checks.True(minDistanceToBend <= 1e-2f, "路径必须实际经过弯点，不能对角跳过");
            checks.True(orderRespected, "回环段必须按顺序推进，不得跳到返回段");
            checks.Equal(expectedTargets.Length, nextExpected, "应依次经过回环的每个路点");
            checks.True(maxStep <= Speed * Tick + 1e-3f, $"不得瞬移，最大单 tick 位移 {maxStep:F4}");
            checks.NearXZ(new Vec3(0f, 0f, 0f), rig.Motion.ClientPosition, 1e-3f, "应走完回环回到 (0,0)");
            checks.Note("入口守卫只接受前方弯点 (20,0)；回环后续按数组顺序推进，最近的返回段不会抢走当前目标。");
        }
    }
}
