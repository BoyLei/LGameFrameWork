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
        public IEnumerator IncomingModelCanCreateItsFirstPresentationInOnEnable()
        {
            const long id = 8891;
            session.Create<SessionTestEntity>(id, Vector3.one);
            modelAddresses[id] = ViewAddress;
            session.RequestView(id);
            yield return WaitFor(() => FindView(id) != null, "Initial model did not bind.");
            ViewMonoComponent first = FindView(id);

            var replacement = new GameObject("FxPresentationReentrantModel");
            replacement.SetActive(false);
            replacement.AddComponent<FxPresentationLazyCreateProbe>();
            EntityPresentation reentered = null;
            FxPresentationLazyCreateProbe.Activated = () => session.TryGetPresentation(id, out reentered);
            try
            {
                RefreshModelForTest(id, PendingAddress);
                yield return WaitFor(() => pendingProvider.HasPending, "Replacement model did not request resources.");
                pendingProvider.Deliver(replacement);
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    return reentered != null && FindView(id) != null && FindView(id) != first;
                }, "Replacement OnEnable did not create the first presentation.");

                Assert.That(first.gameObject.activeSelf, Is.False, "The unregistered old model must still turn off.");
                Assert.That(FindView(id).gameObject.activeInHierarchy, Is.True);
                Assert.That(session.TryGetPresentation(id, out EntityPresentation current), Is.True);
                Assert.That(current, Is.SameAs(reentered));

                RefreshModelForTest(id, ViewAddress);
                Assert.That(FindView(id), Is.SameAs(first));
                Assert.That(first.gameObject.activeInHierarchy, Is.True);
            }
            finally
            {
                FxPresentationLazyCreateProbe.Activated = null;
                UnityEngine.Object.Destroy(replacement);
            }
        }

        [UnityTest]
        public IEnumerator EmptySocketFxStartsAtEntityPositionBeforeFirstModelArrives()
        {
            const long id = 8892;
            const string fxName = "FxEmptySocketBeforeFirstModel";
            Vector3 spawnPosition = new Vector3(14f, 2f, -3f);
            session.Create<SessionTestEntity>(id, spawnPosition);
            modelAddresses[id] = PendingAddress;
            session.RequestView(id);
            yield return WaitFor(() => pendingProvider.HasPending, "Initial model did not enter its delayed load.");
            Assert.That(session.TryGetPresentation(id, out EntityPresentation presentation), Is.True);

            var authored = new GameObject(fxName);
            authored.SetActive(false);
            authored.AddComponent<ParticleSystem>();
            try
            {
                FxHandle handle = presentation.PlayFollowing(ReuseAddress, Time.timeAsDouble,
                    new FxPlaybackSettings(0f, loop: true), socketId: null, stopWithPresentation: true);
                Assert.That(handle.IsValid, Is.True);
                yield return WaitFor(() => reuseProvider.HasPending, "FX did not enter its independent load.");
                reuseProvider.Deliver(authored);

                GameObject effect = null;
                yield return WaitFor(() =>
                {
                    resources.Tick();
                    effect = GameObject.Find(fxName + "(Clone)");
                    return effect != null;
                }, "Empty-slot FX should be visible before the first model completes.");
                Assert.That(FindView(id), Is.Null);
                Assert.That(effect.transform.position, Is.EqualTo(spawnPosition));

                pendingProvider.Deliver(viewPrefab);
                yield return WaitFor(() => FindView(id) != null, "Initial model did not bind.");
                Assert.That(effect.transform.position, Is.EqualTo(spawnPosition), "First model delivery must not move the FX.");
                Assert.That(sessions.Fx.Stop(handle), Is.True);
            }
            finally
            {
                UnityEngine.Object.Destroy(authored);
            }
        }
    }
}
