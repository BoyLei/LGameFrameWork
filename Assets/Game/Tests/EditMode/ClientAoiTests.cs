using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LGame.Game.Tests
{
    public sealed class ClientAoiTests
    {
        private static readonly AoiRanges Ranges = new AoiRanges(10, 12, 20, 23);
        private readonly List<AoiChange> changes = new List<AoiChange>();

        [Test]
        public void InitialRegistrationReturnsAllThreeStatesWithoutProducingChanges()
        {
            var aoi = Create();
            Assert.That(aoi.Register(AoiChannel.Entity, X(0)).InitialState, Is.EqualTo(AoiState.Inside));
            Assert.That(aoi.Register(AoiChannel.Entity, X(13)).InitialState, Is.EqualTo(AoiState.Preview));
            Assert.That(aoi.Register(AoiChannel.WorldFx, X(24)).InitialState, Is.EqualTo(AoiState.Outside));
            Evaluate(aoi);
            Assert.That(changes, Is.Empty);
            aoi.CollectChanges(AoiChannel.WorldFx, changes);
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void BothBoundariesHaveHysteresisAndInclusiveThresholds()
        {
            var aoi = Create();
            AoiHandle handle = aoi.Register(AoiChannel.Entity, X(24)).Handle;
            Expect(aoi, handle, 21, AoiState.Outside);
            Expect(aoi, handle, 20, AoiState.Preview);
            Expect(aoi, handle, 23, AoiState.Preview);
            Expect(aoi, handle, 24, AoiState.Outside);
            Expect(aoi, handle, 10, AoiState.Inside);
            Expect(aoi, handle, 12, AoiState.Inside);
            Expect(aoi, handle, 13, AoiState.Preview);
            Expect(aoi, handle, 11, AoiState.Preview);
            Expect(aoi, handle, 10, AoiState.Inside);
        }

        [Test]
        public void WritesCoalesceAndChannelsAreSeparate()
        {
            var aoi = Create();
            AoiHandle entity = aoi.Register(AoiChannel.Entity, X(0)).Handle;
            AoiHandle world = aoi.Register(AoiChannel.WorldFx, X(0)).Handle;
            Evaluate(aoi);
            aoi.UpdatePosition(entity, X(25));
            aoi.UpdatePosition(entity, X(15));
            aoi.UpdatePosition(world, X(25));
            Evaluate(aoi);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(changes[0].Current, Is.EqualTo(AoiState.Preview));
            aoi.CollectChanges(AoiChannel.WorldFx, changes);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(changes[0].Current, Is.EqualTo(AoiState.Outside));
            Evaluate(aoi);
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void RetiringBeforeConsumptionInvalidatesOldBatchAndReusedSlot()
        {
            var aoi = Create();
            AoiHandle former = aoi.Register(AoiChannel.Entity, X(0)).Handle;
            aoi.UpdatePosition(former, X(25));
            Evaluate(aoi);
            AoiChange stale = changes[0];
            Assert.That(aoi.IsCurrent(stale), Is.True);
            Assert.That(aoi.Unregister(former), Is.True);
            AoiHandle newer = aoi.Register(AoiChannel.Entity, X(2)).Handle;
            Assert.That(aoi.IsCurrent(stale), Is.False);
            Assert.That(aoi.UpdatePosition(former, X(25)), Is.False);
            Assert.That(aoi.Unregister(former), Is.False);
            Assert.That(aoi.TryGetState(newer, out AoiState state), Is.True);
            Assert.That(state, Is.EqualTo(AoiState.Inside));
        }

        [Test]
        public void UnregisteringDirtySlotDoesNotProcessNewOccupantAsOldRegistration()
        {
            var aoi = Create();
            Evaluate(aoi);
            AoiHandle former = aoi.Register(AoiChannel.Entity, X(0)).Handle;
            aoi.UpdatePosition(former, X(40));
            aoi.Unregister(former);
            aoi.Register(AoiChannel.Entity, X(14));
            Evaluate(aoi);
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void ObserverAndRangeChangesRepollUnmovedEntries()
        {
            var aoi = Create();
            AoiHandle handle = aoi.Register(AoiChannel.Entity, X(24)).Handle;
            Evaluate(aoi);
            aoi.Evaluate(X(20), Ranges);
            Assert.That(aoi.TryGetState(handle, out AoiState state), Is.True);
            Assert.That(state, Is.EqualTo(AoiState.Inside));
            aoi.Evaluate(X(20), new AoiRanges(1, 2, 3, 3));
            aoi.CollectChanges(AoiChannel.Entity, changes);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(changes[0].Current, Is.EqualTo(AoiState.Outside));
        }

        [Test]
        public void DefaultsAndNonFiniteInputCannotCreateImplicitPolicy()
        {
            Assert.Throws<ArgumentException>(() => new AoiManager(Vector3.zero, default, AoiDistance.HorizontalXZ));
            Assert.Throws<ArgumentException>(() => new AoiRanges(1, 4, 3, 5));
            var aoi = Create();
            Assert.Throws<ArgumentOutOfRangeException>(() => aoi.Register(AoiChannel.Entity, X(float.NaN)));
            Assert.That(aoi.IsAlive(default), Is.False);
        }

        [Test]
        public void DistanceAxesAreExplicitAndIndependentOfRendering()
        {
            var horizontal = Create();
            var spatial = new AoiManager(Vector3.zero, Ranges, AoiDistance.SpatialXYZ);
            var upper = new Vector3(0, 100, 0);
            Assert.That(horizontal.Register(AoiChannel.Entity, upper).InitialState, Is.EqualTo(AoiState.Inside));
            Assert.That(spatial.Register(AoiChannel.Entity, upper).InitialState, Is.EqualTo(AoiState.Outside));
        }

        [Test]
        public void FullScanKeepsLiveSlotsAfterSwapRemoval()
        {
            var aoi = Create();
            AoiHandle first = aoi.Register(AoiChannel.Entity, X(0)).Handle;
            AoiHandle middle = aoi.Register(AoiChannel.Entity, X(2)).Handle;
            AoiHandle last = aoi.Register(AoiChannel.Entity, X(4)).Handle;
            aoi.Unregister(middle);
            aoi.Unregister(last);
            aoi.Evaluate(X(30), Ranges);
            aoi.CollectChanges(AoiChannel.Entity, changes);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(changes[0].Current, Is.EqualTo(AoiState.Outside));
            Assert.That(aoi.IsAlive(first), Is.True);
            AoiChange oldBatch = changes[0];
            aoi.Evaluate(X(30), Ranges);
            Assert.That(aoi.IsCurrent(oldBatch), Is.False);
        }

        [Test]
        public void HandlesAndSameBatchChangesCannotCrossManagers()
        {
            var a = Create();
            var b = Create();
            AoiHandle left = a.Register(AoiChannel.Entity, X(0)).Handle;
            AoiHandle right = b.Register(AoiChannel.Entity, X(0)).Handle;
            Assert.That(b.UpdatePosition(left, X(25)), Is.False);
            Assert.That(b.Unregister(left), Is.False);
            a.UpdatePosition(left, X(25));
            b.UpdatePosition(right, X(25));
            Evaluate(b);
            AoiChange rightChange = changes[0];
            Evaluate(a);
            AoiChange leftChange = changes[0];
            Assert.That(a.IsCurrent(leftChange), Is.True);
            Assert.That(b.IsCurrent(rightChange), Is.True);
            Assert.That(b.IsCurrent(leftChange), Is.False);
            Assert.That(a.IsCurrent(rightChange), Is.False);
        }

        [Test]
        public void InitialStateIsProvisionalAndDoesNotCauseHysteresisAtFirstEvaluation()
        {
            var aoi = Create();
            Evaluate(aoi);
            AoiRegistration first = aoi.Register(AoiChannel.Entity, X(10));
            Assert.That(first.InitialState, Is.EqualTo(AoiState.Inside));
            aoi.Evaluate(X(-1), Ranges);
            aoi.CollectChanges(AoiChannel.Entity, changes);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(changes[0].Previous, Is.EqualTo(AoiState.Inside));
            Assert.That(changes[0].Current, Is.EqualTo(AoiState.Preview));
            AoiRegistration second = aoi.Register(AoiChannel.Entity, X(9));
            Assert.That(second.InitialState, Is.EqualTo(AoiState.Inside));
            aoi.UpdatePosition(second.Handle, X(10));
            aoi.Evaluate(X(-1), Ranges);
            aoi.CollectChanges(AoiChannel.Entity, changes);
            Assert.That(changes.Count, Is.EqualTo(1));
            Assert.That(changes[0].Current, Is.EqualTo(AoiState.Preview));
        }

        private static AoiManager Create() => new AoiManager(Vector3.zero, Ranges, AoiDistance.HorizontalXZ);
        private static Vector3 X(float x) => new Vector3(x, 0, 0);

        private void Evaluate(AoiManager aoi)
        {
            aoi.Evaluate(Vector3.zero, Ranges);
            aoi.CollectChanges(AoiChannel.Entity, changes);
        }

        private void Expect(AoiManager aoi, AoiHandle handle, float x, AoiState expected)
        {
            Assert.That(aoi.UpdatePosition(handle, X(x)), Is.True);
            Evaluate(aoi);
            Assert.That(aoi.TryGetState(handle, out AoiState actual), Is.True);
            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
