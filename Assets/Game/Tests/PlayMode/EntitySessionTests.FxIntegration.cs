using System.Collections;
using NUnit.Framework;
using LGame.Game.Entities;
using LGame.Game.Views;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    public sealed partial class EntitySessionTests
    {
        [UnityTest]
        public IEnumerator FxIntegrationUsesInactiveStandbyWithoutInterruptingParticleAndRetiresOnlyExplicitScope()
        {
            const long id = 8801;
            const string slot = "RightHand";
            AoiSession aoi = sessions.CreateAoiSession(17);
            session = aoi;
            var entity = aoi.Create<SessionTestEntity>(id, Vector3.zero);
            modelAddresses[id] = ViewAddress;
            aoi.RequestView(id);
            yield return WaitFor(() => FindView(id) != null, "Initial FX model did not bind.");
            ViewMonoComponent first = FindView(id);
            Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);

            var authored = new GameObject("FxScopedProbeAuthored");
            authored.transform.localPosition = new Vector3(0.1f, 0.2f, 0.3f);
            authored.AddComponent<FxActivationProbe>();
            var emitter = authored.AddComponent<ParticleSystem>();
            var main = emitter.main;
            main.startLifetime = 8f;
            var emission = emitter.emission;
            emission.enabled = false;
            try
            {
                var settings = new FxPlaybackSettings(0f, loop: true, restartWhenSeekUnsupported: true);
                FxHandle scoped = presentation.PlayFollowing(ReuseAddress, Time.timeAsDouble, settings, slot,
                    stopWithPresentation: true);
                yield return WaitFor(() => reuseProvider.HasPending, "Scoped FX provider did not start.");
                reuseProvider.Deliver(authored);
                Transform hand = first.transform.Find(slot);
                yield return WaitFor(() => { resources.Tick(); return hand.childCount == 1 && hand.GetChild(0).childCount == 1; },
                    "Scoped outer mount / FX was not attached.");
                Transform anchor = hand.GetChild(0);
                Transform fxRoot = anchor.GetChild(0);
                FxActivationProbe probe = fxRoot.GetComponent<FxActivationProbe>();
                ParticleSystem particles = fxRoot.GetComponent<ParticleSystem>();
                particles.Emit(7);

                Vector3 worldPoint = new Vector3(20f, 4f, 1f);
                FxHandle world = sessions.Fx.Play(new FxRequest(ReuseAddress, Time.timeAsDouble, settings,
                    worldPoint, Quaternion.identity));
                RefreshModelForTest(id, PendingAddress);
                yield return WaitFor(() => pendingProvider.HasPending, "Next model did not start loading.");
                pendingProvider.Deliver(viewPrefab);
                yield return WaitFor(() => FindView(id) != first && FindView(id) != null,
                    "Next model did not become current.");
                Assert.That(first.gameObject.activeSelf, Is.False);

                int enableCount = probe.EnableCount;
                int count = particles.particleCount;
                float time = particles.time;
                Assert.That(count, Is.GreaterThan(0));
                RefreshModelForTest(id, ViewAddress);
                Assert.That(FindView(id), Is.SameAs(first));
                Assert.That(anchor.parent, Is.SameAs(hand));
                Assert.That(fxRoot.gameObject.activeInHierarchy, Is.True);
                Assert.That(probe.EnableCount, Is.EqualTo(enableCount));
                Assert.That(particles.particleCount, Is.EqualTo(count));
                Assert.That(particles.time, Is.EqualTo(time).Within(0.0001f));
                Assert.That(fxRoot.localPosition, Is.EqualTo(authored.transform.localPosition));

                Assert.That(aoi.SetViewAoiVisible(id, false), Is.True);
                Assert.That(FindView(id), Is.SameAs(first));
                Assert.That(first.gameObject.activeSelf, Is.True);
                Assert.That(aoi.SetViewAoiVisible(id, true), Is.True);
                Assert.That(FindView(id), Is.SameAs(first));

                FxHandle unowned = presentation.PlayFollowing(ReuseAddress, Time.timeAsDouble, settings, slot);
                yield return WaitFor(() => { resources.Tick(); return hand.childCount == 2; },
                    "Unowned following FX did not attach.");
                Transform unownedAnchor = hand.GetChild(1);
                Vector3 unownedPosition = unownedAnchor.position;
                Assert.That(aoi.TryRelease(id), Is.True);
                Assert.That(sessions.Fx.Stop(scoped), Is.False);
                Assert.That(unownedAnchor.parent, Is.Null);
                Assert.That(unownedAnchor.position, Is.EqualTo(unownedPosition));
                Assert.That(sessions.Fx.Stop(unowned), Is.True);
                Assert.That(sessions.Fx.Stop(world), Is.True);
                Assert.That(aoi.TryGet(id, out _), Is.False);
                Assert.That(entity.EntityId, Is.Zero);

                aoi.Create<SessionTestEntity>(id, Vector3.zero);
                aoi.RequestView(id);
                yield return WaitFor(() => FindView(id) != null, "Same ID replacement did not bind.");
                Assert.That(aoi.TryGetPresentation(id, out EntityPresentation replacement), Is.True);
                Assert.That(replacement, Is.Not.SameAs(presentation));
                FxHandle replacementFx = replacement.PlayFollowing(ReuseAddress, Time.timeAsDouble, settings, slot,
                    stopWithPresentation: true);
                Assert.That(replacementFx.IsValid, Is.True);
                Assert.That(sessions.Fx.Stop(scoped), Is.False);
                Assert.That(sessions.Fx.Stop(replacementFx), Is.True);
            }
            finally
            {
                UnityEngine.Object.Destroy(authored);
            }
        }
    }
}
