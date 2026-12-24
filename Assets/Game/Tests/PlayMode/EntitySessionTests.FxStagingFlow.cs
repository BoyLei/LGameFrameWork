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
        public IEnumerator FxArrivesFirstStaysInactiveAndMovesSameLeaseWhenModelFinishes()
            => VerifyStagedFx(instrumentActivation: true);

        [UnityTest]
        public IEnumerator FxStagingDoesNotSimulateAndRealParticlesResumeAtOriginalAge()
            => VerifyStagedFx(instrumentActivation: false);

        private IEnumerator VerifyStagedFx(bool instrumentActivation)
        {
            const long id = 8871;
            const string slot = "RightHand";
            var staging = new GameObject("FX integration hidden staging");
            staging.SetActive(false);
            var authored = new GameObject("authored phased FX");
            authored.SetActive(false);
            authored.transform.localPosition = new Vector3(2f, 3f, 4f);
            if (instrumentActivation)
            {
                authored.AddComponent<FxActivationProbe>();
            }

            var assetParticles = authored.AddComponent<ParticleSystem>();
            var main = assetParticles.main;
            main.duration = 8f;
            main.startLifetime = 8f;
            main.playOnAwake = false;
            double clock = 100d;
            try
            {
                sessions.Close();
                sessions = new SessionManager(resources, recycling, new EntityViewAddressResolver(key => modelAddresses[key]),
                    () => clock, staging.transform);
                var aoi = sessions.CreateAoiSession(99);
                session = aoi;
                aoi.Create<SessionTestEntity>(id, new Vector3(3f, 1f, 7f));
                modelAddresses[id] = PendingAddress;
                aoi.RequestView(id);
                yield return WaitFor(() => pendingProvider.HasPending, "Model did not enter controlled loading.");
                Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);
                var settings = new FxPlaybackSettings(40f, loop: true, restartWhenSeekUnsupported: instrumentActivation);
                FxHandle handle = presentation.PlayFollowing(ReuseAddress, clock, settings, slot);
                Assert.That(handle.IsValid, Is.True);
                yield return WaitFor(() => reuseProvider.HasPending, "FX did not enter controlled loading.");
                reuseProvider.Deliver(authored);
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return staging.transform.childCount == 1 && staging.transform.GetChild(0).childCount == 1;
                }, "FX lease did not attach to the hidden global root.");
                Transform anchor = staging.transform.GetChild(0);
                Transform instance = anchor.GetChild(0);
                var probe = instance.GetComponent<FxActivationProbe>();
                Assert.That(instance.gameObject.activeSelf, Is.False);
                Assert.That(instance.gameObject.activeInHierarchy, Is.False);
                var playedParticles = instance.GetComponent<ParticleSystem>();
                Assert.That(playedParticles.isPlaying, Is.False);
                if (instrumentActivation)
                {
                    Assert.That(probe.EnableCount, Is.Zero);
                }

                clock = 102d;

                Assert.That(aoi.SetViewAoiVisible(id, false), Is.True);
                pendingProvider.Deliver(viewPrefab);
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return FindView(id) != null;
                }, "Model did not activate after controlled delivery.");
                Transform realSocket = FindView(id).transform.Find(slot);
                Assert.That(realSocket, Is.Not.Null);
                Assert.That(staging.transform.childCount, Is.Zero);
                Assert.That(anchor.parent, Is.SameAs(realSocket));
                Assert.That(anchor.GetChild(0), Is.SameAs(instance));
                Assert.That(instance.localPosition, Is.EqualTo(authored.transform.localPosition));
                Assert.That(playedParticles.isPlaying, Is.False, "model readiness cannot bypass AOI");
                if (instrumentActivation)
                {
                    Assert.That(probe.EnableCount, Is.Zero);
                }

                Assert.That(aoi.SetViewAoiVisible(id, true), Is.True);
                if (instrumentActivation)
                {
                    Assert.That(probe.EnableCount, Is.EqualTo(1));
                }
                else
                {
                    Assert.That(playedParticles.time, Is.EqualTo(2f).Within(0.06f));
                }
                Assert.That(sessions.Fx.Stop(handle), Is.True);
                Assert.That(sessions.Fx.Stop(handle), Is.False);
            }
            finally
            {
                sessions.Close();
                Object.Destroy(staging);
                Object.Destroy(authored);
            }
        }
    }
}
