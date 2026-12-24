using System.Collections;
using LGame.Game.Entities;
using LGame.Game.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    public sealed partial class EntitySessionTests
    {
        [UnityTest]
        public IEnumerator ExplicitFollowingPlacementReachesOuterAnchorWithoutChangingPrefabPose()
        {
            const long id = 8819;
            const string slot = "RightHand";
            AoiSession aoi = sessions.CreateAoiSession(17);
            session = aoi;
            aoi.Create<SessionTestEntity>(id, Vector3.zero);
            modelAddresses[id] = ViewAddress;
            aoi.RequestView(id);
            yield return WaitFor(() => FindView(id) != null, "FX host did not bind.");
            Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);

            var authored = new GameObject("FxPlacementProbe");
            authored.transform.localPosition = Vector3.up;
            authored.AddComponent<ParticleSystem>();
            try
            {
                var playback = new FxPlaybackSettings(0f, loop: true, restartWhenSeekUnsupported: true);
                Assert.Throws<System.ArgumentException>(() => presentation.PlayFollowing(ReuseAddress,
                    Time.timeAsDouble, playback, default(FxFollowingPlacement)));
                var missingCaster = new FxFollowingPlacement(FxFollowingPosition.RootTranslation,
                    FxFollowingRotation.FaceCaster, slot, Vector3.zero, Quaternion.identity, Quaternion.identity,
                    FxFollowingBodyScale.None, Vector3.one);
                Assert.That(presentation.PlayFollowing(ReuseAddress, Time.timeAsDouble, playback, missingCaster).IsValid,
                    Is.False, "An unresolvable cast target should skip, not throw or begin loading.");
                Assert.That(reuseProvider.HasPending, Is.False);
                var otherContext = new SessionManager(resources, recycling,
                    new EntityViewAddressResolver(entityId => modelAddresses[entityId]));
                try
                {
                    var foreignCaster = new EntityPresentation(8820, new Vector3(5f, 0f, 7f), null, otherContext.Fx);
                    Assert.That(presentation.PlayFollowing(ReuseAddress, Time.timeAsDouble, playback,
                        missingCaster, caster: foreignCaster).IsValid, Is.False);
                    Assert.That(reuseProvider.HasPending, Is.False,
                        "An entity in another runtime must not become a target or start a load.");
                }
                finally
                {
                    otherContext.Close();
                }
                var offset = new Vector3(1f, 2f, 3f);
                var rotation = Quaternion.Euler(15f, 30f, 45f);
                var multiplier = new Vector3(2f, 3f, 4f);
                var placement = new FxFollowingPlacement(FxFollowingPosition.Socket, FxFollowingRotation.Socket, slot,
                    offset, rotation, Quaternion.identity, FxFollowingBodyScale.None, multiplier);
                FxHandle handle = presentation.PlayFollowing(ReuseAddress, Time.timeAsDouble, playback, placement,
                    stopWithPresentation: true);
                Assert.That(handle.IsValid, Is.True);
                yield return WaitFor(() => reuseProvider.HasPending, "FX resource did not start loading.");
                reuseProvider.Deliver(authored);
                Transform hand = FindView(id).transform.Find(slot);
                yield return WaitFor(() => { resources.Tick(); return hand.childCount == 1 && hand.GetChild(0).childCount == 1; },
                    "Explicit FX placement did not reach the host.");
                Transform anchor = hand.GetChild(0);
                Assert.That(anchor.localPosition, Is.EqualTo(offset));
                Assert.That(Quaternion.Angle(anchor.localRotation, rotation), Is.LessThan(.05f));
                Assert.That(anchor.localScale, Is.EqualTo(multiplier));
                Assert.That(anchor.GetChild(0).localPosition, Is.EqualTo(Vector3.up));
                Assert.That(aoi.TryRelease(id), Is.True);
                Assert.That(sessions.Fx.Stop(handle), Is.False, "Explicit ownership must still stop on retirement.");
            }
            finally
            {
                Object.Destroy(authored);
            }
        }

        private static readonly FxWorldAudience[] PrivateAudiences =
        {
            FxWorldAudience.Caster, FxWorldAudience.Owner, FxWorldAudience.CasterOrOwner
        };

        [UnityTest]
        public IEnumerator FollowingVisibilityKeepsHostSourceAndAudienceIndependent(
            [ValueSource(nameof(PrivateAudiences))] FxWorldAudience audienceMode)
        {
            const long hostId = 8824;
            const long sourceId = 8825;
            const long ownerId = 8826;
            const long casterId = 8827;
            const long otherId = 8828;
            const string slot = "RightHand";
            AoiSession aoi = sessions.CreateAoiSession(18);
            session = aoi;
            aoi.Create<SessionTestEntity>(hostId, Vector3.zero);
            modelAddresses[hostId] = ViewAddress;
            aoi.RequestView(hostId);
            yield return WaitFor(() => FindView(hostId) != null, "FX host did not bind.");
            Assert.That(aoi.TryGetPresentation(hostId, out EntityPresentation host), Is.True);

            var source = new EntityPresentation(sourceId, Vector3.zero, null, sessions.Fx);
            var authored = new GameObject("FxVisibilityProbe");
            authored.AddComponent<ParticleSystem>();
            var placement = new FxFollowingPlacement(FxFollowingPosition.Socket, FxFollowingRotation.Socket,
                slot, Vector3.zero, Quaternion.identity, Quaternion.identity, FxFollowingBodyScale.None, Vector3.one);
            var playback = new FxPlaybackSettings(0f, loop: true, restartWhenSeekUnsupported: true);
            FxVisibilitySettings ForViewer(long? self, long? builder, long? owner) =>
                new FxVisibilitySettings(new FxAudienceSelection(audienceMode, self, builder, owner), source);

            var otherContext = new SessionManager(resources, recycling);
            try
            {
                var foreignSource = new EntityPresentation(sourceId, Vector3.zero, null, otherContext.Fx);
                var invalid = new FxVisibilitySettings(foreignSource);
                Assert.Throws<System.ArgumentException>(() => host.PlayFollowingWithVisibility(ReuseAddress,
                    Time.timeAsDouble, playback, placement, invalid));
                Assert.That(reuseProvider.HasPending, Is.False);

                FxHandle PlayFor(long? self, long? builder, long? owner) =>
                    host.PlayFollowingWithVisibility(ReuseAddress, Time.timeAsDouble, playback, placement,
                        ForViewer(self, builder, owner));
                Assert.That(PlayFor(null, casterId, ownerId).IsValid, Is.False);
                Assert.That(PlayFor(otherId, casterId, ownerId).IsValid, Is.False);
                Assert.That(PlayFor(ownerId, null, null).IsValid, Is.False);
                if (audienceMode == FxWorldAudience.Caster)
                {
                    Assert.That(PlayFor(ownerId, casterId, ownerId).IsValid, Is.False);
                }
                else if (audienceMode == FxWorldAudience.Owner)
                {
                    Assert.That(PlayFor(casterId, casterId, ownerId).IsValid, Is.False);
                }
                Assert.That(reuseProvider.HasPending, Is.False);

                long allowed = audienceMode == FxWorldAudience.Caster ? casterId : ownerId;
                FxHandle handle = PlayFor(allowed, casterId, ownerId);
                Assert.That(handle.IsValid, Is.True);
                yield return WaitFor(() => reuseProvider.HasPending, "FX resource did not start loading.");
                reuseProvider.Deliver(authored);
                Transform hand = FindView(hostId).transform.Find(slot);
                yield return WaitFor(() => { resources.Tick(); return hand.childCount == 1 && hand.GetChild(0).childCount == 1; },
                    "Private FX did not attach.");
                Transform anchor = hand.GetChild(0);
                var renderer = anchor.GetChild(0).GetComponent<ParticleSystemRenderer>();
                Assert.That(renderer.enabled, Is.True);
                Assert.That(PlayFor(allowed, otherId, otherId).IsValid, Is.False);
                Assert.That(renderer.enabled, Is.True, "Changes to later Play inputs do not change the first effect.");
                source.SetVisibilityState(true, false);
                Assert.That(renderer.enabled, Is.False);
                source.SetVisibilityState(false, false);
                Assert.That(renderer.enabled, Is.True);
                Assert.That(aoi.SetViewAoiVisible(hostId, false), Is.True);
                Assert.That(renderer.enabled, Is.False);
                Assert.That(aoi.SetViewAoiVisible(hostId, true), Is.True);
                Assert.That(renderer.enabled, Is.True);
                Assert.That(hand.GetChild(0), Is.SameAs(anchor));

                source.SetVisibilityState(true, false);
                source.Close();
                Assert.That(renderer.enabled, Is.False, "Removing the independent source preserves its last gate.");
                Assert.That(sessions.Fx.Stop(handle), Is.True, "The visibility source does not own playback.");
            }
            finally
            {
                if (!source.IsClosed)
                {
                    source.Close();
                }

                otherContext.Close();
                Object.Destroy(authored);
            }
        }
    }
}
