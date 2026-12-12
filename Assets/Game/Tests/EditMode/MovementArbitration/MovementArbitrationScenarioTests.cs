#nullable enable
using System.IO;
using LGame.Game.Entities.Motion;
using NUnit.Framework;

namespace LGame.Game.Tests.MovementArbitration
{
    /// <summary>
    /// 在 Unity EditMode 下运行从 M4 原型迁移过来的全部移动仲裁场景，
    /// 失败时把场景输出的首个/全部失败原因带回 NUnit。
    /// </summary>
    public sealed class MovementArbitrationScenarioTests
    {
        [Test]
        public void AllScenariosPass()
        {
            var output = new StringWriter();
            int exitCode = ScenarioRunner.Run(ScenarioRunner.CreateAll(), false, output);
            Assert.AreEqual(0, exitCode, output.ToString());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UnlockWaitsForAnIndexAndStopDropsTheBufferedPath(bool stop)
        {
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            MovementController controller = rig.Controller;
            controller.Initialize(Vec3.Zero);
            controller.OnPathIndex(0);
            controller.SetLocked(true);
            controller.OnPathPoints(new[] { new Vec3(5f, 0f, 0f) });
            if (stop)
            {
                controller.OnPathIndex(-1);
            }

            controller.SetLocked(false);
            controller.Tick(1f);
            Assert.That(rig.Motion.ClientPosition.X, Is.Zero);
            Assert.That(controller.Path.HasPath, Is.False);

            controller.OnPathIndex(0);
            controller.Tick(1f);
            Assert.That(rig.Motion.ClientPosition.X, Is.EqualTo(stop ? 0f : 5f));
        }

        [Test]
        public void BufferedIndexAppliesOnlyToItsPairedArray()
        {
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            MovementController controller = rig.Controller;
            controller.Initialize(Vec3.Zero);
            controller.SetLocked(true);
            controller.OnPathIndex(0);
            controller.OnPathPoints(new[] { new Vec3(2f, 0f, 0f) });
            controller.OnPathPoints(new[] { new Vec3(5f, 0f, 0f) });
            controller.SetLocked(false);

            Assert.That(controller.Path.HasPath, Is.False);
            controller.OnPathIndex(0);
            controller.Tick(1f);
            Assert.That(rig.Motion.ClientPosition.X, Is.EqualTo(5f));
        }

        [Test]
        public void StrongSyncDuringDisplacementDropsOlderBufferedState()
        {
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            MovementController controller = rig.Controller;
            controller.Initialize(Vec3.Zero);
            controller.RequestDisplacement(new DisplacementRequest(DisplacementKind.Knockback, new Vec3(5f, 0f, 0f), 1f));
            controller.OnServerPosition(new Vec3(6f, 0f, 0f));
            controller.OnStrongSync(new Vec3(10f, 0f, 0f));

            Assert.That(controller.Pending.HasAny, Is.False);
            controller.SetLocked(true);
            controller.SetLocked(false);
            Assert.That(rig.Motion.ClientPosition.X, Is.EqualTo(10f));
        }

        [Test]
        public void StalePrefixDoesNotDiscardAStagedPath()
        {
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            MovementController controller = rig.Controller;
            controller.Initialize(Vec3.Zero);
            controller.OnPathPoints(new[] { Vec3.Zero, new Vec3(10f, 0f, 0f) });
            controller.OnPathIndex(0);
            controller.Tick(0.2f);
            var nextPoint = new Vec3(2f, 0f, 2f);
            controller.OnPathPoints(new[] { nextPoint });
            controller.OnPathPoints(new[] { Vec3.Zero });

            controller.OnPathIndex(0);

            Assert.That(controller.Path.SegmentTarget, Is.EqualTo(nextPoint));
        }

        [Test]
        public void CompletedPathResumesFromItsAppendedTail()
        {
            TestMotionRig rig = TestMotionRig.Create(new AnalyticTerrain());
            MovementController controller = rig.Controller;
            var firstTarget = new Vec3(5f, 0f, 0f);
            var nextTarget = new Vec3(10f, 0f, 0f);
            controller.Initialize(Vec3.Zero);
            controller.OnPathPoints(new[] { Vec3.Zero, firstTarget });
            controller.OnPathIndex(0);
            controller.Tick(2f);
            Assert.That(controller.Path.HasActiveSegment, Is.False);

            controller.OnServerPosition(new Vec3(6f, 0f, 0f));
            controller.OnPathPoints(new[] { Vec3.Zero, firstTarget, nextTarget });

            Assert.That(controller.Path.SegmentTarget, Is.EqualTo(nextTarget));
            Assert.That(rig.Motion.ClientPosition.X, Is.EqualTo(6f));
            controller.Tick(0.2f);
            Assert.That(rig.Motion.ClientPosition.X, Is.EqualTo(7f));
            controller.Tick(1f);
            Assert.That(rig.Motion.ClientPosition.X, Is.EqualTo(nextTarget.X));
        }

        [Test]
        public void DeferredReplanUsesLatestIndexAtTheSafePoint()
        {
            var follower = new PathFollower();
            follower.ApplyPath(new[] { Vec3.Zero, new Vec3(4f, 0f, 0f) }, 0, Vec3.Zero, false, Vec3.Zero, false);
            follower.Advance(2f);
            Vec3[] nextPath = { new Vec3(1f, 0f, 0f), new Vec3(1.5f, 0f, 0f), Vec3.Zero };
            PathMergeResult merge = follower.ApplyPath(nextPath, 0, follower.Position, false, Vec3.Zero, false);
            Assert.That(merge.Kind, Is.EqualTo(PathMergeKind.Deferred));

            follower.ApplyServerIndex(2);
            follower.Advance(2f);

            Assert.That(follower.SegmentTargetIndex, Is.EqualTo(2));
        }

        [Test]
        public void OnlyTheRemainingTailIsASuffix()
        {
            var follower = new PathFollower();
            var second = new Vec3(1f, 0f, 0f);
            var third = new Vec3(2f, 0f, 0f);
            var last = new Vec3(3f, 0f, 0f);
            follower.ApplyPath(new[] { Vec3.Zero, second, third, last }, 0, Vec3.Zero, false, Vec3.Zero, false);

            Assert.That(follower.Preview(new[] { second, third }), Is.EqualTo(PathMergePreview.Different));
            Assert.That(follower.Preview(new[] { third, last }), Is.EqualTo(PathMergePreview.Suffix));
        }
    }
}
