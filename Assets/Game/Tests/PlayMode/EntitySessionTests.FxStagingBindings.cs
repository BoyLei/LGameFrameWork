#if UNITY_EDITOR
using System.Collections;
using System.Text.RegularExpressions;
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
        public IEnumerator FxStagingBindingMigratesSameInstanceOnlyAfterModelAndKeepsAoiGate()
        {
            const long id = 8911;
            GameObject staging = CreateBindingTestStaging(out AoiSession aoi);
            GameObject prefab = CreateBindingTestEffect();
            try
            {
                aoi.Create<SessionTestEntity>(id, new Vector3(5, 2, -3));
                modelAddresses[id] = PendingAddress;
                aoi.RequestView(id);
                yield return WaitFor(() => pendingProvider.HasPending, "First model must be withheld.");
                Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);
                Assert.That(aoi.SetViewAoiVisible(id, false), Is.True);
                FxHandle handle = PlayBindingTestEffect(presentation);
                yield return DeliverBindingTestEffect(prefab, () => staging.transform.childCount == 1);
                Transform outer = staging.transform.GetChild(0);
                Transform art = outer.GetChild(0);
                var probe = art.GetComponent<FxActivationProbe>();
                Assert.That(probe.EnableCount, Is.Zero);
                Assert.That(FindView(id), Is.Null);

                pendingProvider.Deliver(viewPrefab);
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return FindView(id) != null && staging.transform.childCount == 0;
                }, "Ready model must take the same outer anchor even while out of AOI.");
                Assert.That(outer.parent, Is.SameAs(FindView(id).transform.Find("RightHand")));
                Assert.That(outer.GetChild(0), Is.SameAs(art));
                Assert.That(art.localPosition, Is.EqualTo(prefab.transform.localPosition));
                Assert.That(art.localRotation, Is.EqualTo(prefab.transform.localRotation));
                Assert.That(art.localScale, Is.EqualTo(prefab.transform.localScale));
                Assert.That(probe.EnableCount, Is.Zero);

                Assert.That(aoi.SetViewAoiVisible(id, true), Is.True);
                Assert.That(probe.EnableCount, Is.EqualTo(1));
                Assert.That(sessions.Fx.Stop(handle), Is.True);
            }
            finally
            {
                sessions.Close();
                Object.Destroy(prefab);
                Object.Destroy(staging);
            }
        }

        [UnityTest]
        public IEnumerator FxStagingBindingFirstModelFailureEndsTheUnboundedWaitingEffect()
        {
            yield return EndWaitingBindingTestEffect(retire: false);
        }

        [UnityTest]
        public IEnumerator FxStagingBindingRetirementEndsTheUnboundedWaitingEffect()
        {
            yield return EndWaitingBindingTestEffect(retire: true);
        }

        [UnityTest]
        public IEnumerator FxStagingBindingFailedStandbyKeepsVisibleOldBinding()
        {
            const long id = 8912;
            GameObject staging = CreateBindingTestStaging(out AoiSession aoi);
            GameObject prefab = CreateBindingTestEffect();
            try
            {
                aoi.Create<SessionTestEntity>(id, Vector3.zero);
                modelAddresses[id] = ViewAddress;
                aoi.RequestView(id);
                yield return WaitFor(() => FindView(id) != null, "First model must be available.");
                ViewMonoComponent first = FindView(id);
                Transform hand = first.transform.Find("RightHand");
                Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);
                FxHandle handle = PlayBindingTestEffect(presentation);
                yield return DeliverBindingTestEffect(prefab, () => hand.childCount == 1);
                Transform outer = hand.GetChild(0);
                var probe = outer.GetChild(0).GetComponent<FxActivationProbe>();
                Assert.That(probe.EnableCount, Is.EqualTo(1));

                RefreshModelForTest(id, PendingAddress);
                yield return WaitFor(() => pendingProvider.HasPending, "Changing model did not queue a load.");
                Assert.That(staging.transform.childCount, Is.Zero);
                Assert.That(outer.parent, Is.SameAs(hand));
                ExpectBindingTestModelFailure();
                pendingProvider.Deliver(null);
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return ActiveViewCount(session) == 1;
                }, "Failed candidate did not return to the model factory.");

                Assert.That(FindView(id), Is.SameAs(first));
                Assert.That(outer.parent, Is.SameAs(hand));
                Assert.That(outer.gameObject.activeInHierarchy, Is.True);
                Assert.That(probe.EnableCount, Is.EqualTo(1));
                Assert.That(staging.transform.childCount, Is.Zero);
                Assert.That(sessions.Fx.Stop(handle), Is.True);
            }
            finally
            {
                sessions.Close();
                Object.Destroy(prefab);
                Object.Destroy(staging);
            }
        }

        [UnityTest]
        public IEnumerator FxStagingBindingIgnoresSupersededFirstModelDelivery()
        {
            const long id = 8914;
            GameObject staging = CreateBindingTestStaging(out AoiSession aoi);
            GameObject prefab = CreateBindingTestEffect();
            try
            {
                aoi.Create<SessionTestEntity>(id, Vector3.one);
                modelAddresses[id] = PendingAddress;
                aoi.RequestView(id);
                yield return WaitFor(() => pendingProvider.HasPending, "Superseded first model must be withheld.");
                Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);
                FxHandle handle = PlayBindingTestEffect(presentation);
                yield return DeliverBindingTestEffect(prefab, () => staging.transform.childCount == 1);
                Transform outer = staging.transform.GetChild(0);
                var probe = outer.GetChild(0).GetComponent<FxActivationProbe>();

                RefreshModelForTest(id, ViewAddress);
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return FindView(id) != null && staging.transform.childCount == 0;
                }, "Latest model did not accept the same effect.");
                ViewMonoComponent active = FindView(id);
                Transform hand = active.transform.Find("RightHand");
                Assert.That(outer.parent, Is.SameAs(hand));
                Assert.That(probe.EnableCount, Is.EqualTo(1));

                pendingProvider.Deliver(unboundPrefab);
                yield return null;
                resources.Tick();
                yield return null;

                Assert.That(FindView(id), Is.SameAs(active));
                Assert.That(outer.parent, Is.SameAs(hand));
                Assert.That(probe.EnableCount, Is.EqualTo(1));
                Assert.That(staging.transform.childCount, Is.Zero);
                Assert.That(sessions.Fx.Stop(handle), Is.True);
            }
            finally
            {
                sessions.Close();
                Object.Destroy(prefab);
                Object.Destroy(staging);
            }
        }

        private IEnumerator EndWaitingBindingTestEffect(bool retire)
        {
            const long id = 8913;
            GameObject staging = CreateBindingTestStaging(out AoiSession aoi);
            GameObject prefab = CreateBindingTestEffect();
            try
            {
                aoi.Create<SessionTestEntity>(id, Vector3.one);
                modelAddresses[id] = PendingAddress;
                aoi.RequestView(id);
                yield return WaitFor(() => pendingProvider.HasPending, "First model must be withheld.");
                Assert.That(aoi.TryGetPresentation(id, out EntityPresentation presentation), Is.True);
                FxHandle handle = PlayBindingTestEffect(presentation);
                yield return DeliverBindingTestEffect(prefab, () => staging.transform.childCount == 1);
                var probe = staging.transform.GetChild(0).GetChild(0).GetComponent<FxActivationProbe>();
                Assert.That(probe.EnableCount, Is.Zero);

                if (retire)
                {
                    Assert.That(aoi.TryRelease(id), Is.True);
                    pendingProvider.Deliver(viewPrefab);
                }
                else
                {
                    ExpectBindingTestModelFailure();
                    pendingProvider.Deliver(null);
                }

                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return staging.transform.childCount == 0 && ActiveViewCount(session) == 0;
                }, "Unbounded waiting FX or failed model was not reclaimed.");
                Assert.That(sessions.Fx.Stop(handle), Is.False, "The unowned waiting FX has already been stopped.");
                Assert.That(probe.EnableCount, Is.Zero);
                Assert.That(FindView(id), Is.Null);
            }
            finally
            {
                sessions.Close();
                Object.Destroy(prefab);
                Object.Destroy(staging);
            }
        }

        private GameObject CreateBindingTestStaging(out AoiSession aoi)
        {
            var staging = new GameObject("Background FX staging binding-test root");
            staging.SetActive(false);
            sessions.Close();
            sessions = new SessionManager(resources, recycling,
                new EntityViewAddressResolver(id => modelAddresses[id]), () => 0d, staging.transform);
            aoi = sessions.CreateAoiSession(12);
            session = aoi;
            return staging;
        }

        private static GameObject CreateBindingTestEffect()
        {
            var prefab = new GameObject("FxModelWaitingBindingTest");
            prefab.SetActive(false);
            prefab.transform.SetLocalPositionAndRotation(new Vector3(0.2f, 0.3f, 0.4f),
                Quaternion.Euler(12f, 16f, 22f));
            prefab.transform.localScale = new Vector3(0.9f, 1.2f, 1.4f);
            prefab.AddComponent<FxActivationProbe>();
            prefab.AddComponent<ParticleSystem>();
            return prefab;
        }

        private static FxHandle PlayBindingTestEffect(EntityPresentation presentation)
        {
            FxHandle handle = presentation.PlayFollowing(ReuseAddress, 0d,
                new FxPlaybackSettings(0f, loop: true, restartWhenSeekUnsupported: true), "RightHand");
            Assert.That(handle.IsValid, Is.True);
            return handle;
        }

        private IEnumerator DeliverBindingTestEffect(GameObject prefab, System.Func<bool> isAttached)
        {
            yield return WaitFor(() => reuseProvider.HasPending, "FX asset did not request its independent load.");
            reuseProvider.Deliver(prefab);
            yield return WaitFor(() =>
            {
                resources.Tick();
                return isAttached();
            }, "FX did not reach its expected parent.");
        }

        private static void ExpectBindingTestModelFailure()
        {
            LogAssert.Expect(LogType.Exception, new Regex("ArgumentNullException: Value cannot be null"));
            LogAssert.Expect(LogType.Exception, new Regex(Regex.Escape("Wrong or null asset at " + PendingAddress)));
        }
    }
}
#endif
