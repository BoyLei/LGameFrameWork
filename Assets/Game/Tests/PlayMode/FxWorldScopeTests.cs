using System;
using System.Collections.Generic;
using AddressableResources;
using LGame.Game.Entities;
using LGame.Game.Views;
using LGameFramework.Core;
using NUnit.Framework;
using System.Collections;
using UnityEngine.TestTools;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LGame.Game.Tests
{
    public sealed class FxWorldScopeTests
    {
        [UnityTest]
        public IEnumerator ScopeCloseRejectsLateLeaseKeepsPersistentAndDoesNotTouchReplacement()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene a = SceneManager.CreateScene("FX test scope");
            Scene b = SceneManager.CreateScene("FX test replacement");
            AsyncOperation unloadA = null;
            AsyncOperation unloadB = null;
            var loader = new Loader();
            RecycleFactory recycle = RecycleFactory.Init();
            var player = new FxPlayer(new ResourceManager(), recycle, loader, () => 1d);
            var oldScope = new FxPlayer.WorldSceneScope(player, a);
            var newScope = new FxPlayer.WorldSceneScope(player, b);
            try
            {
                var settings = new FxPlaybackSettings(10f);
                Vector3 point = new Vector3(3f, 0f, 5f);
                var played = oldScope.Play("active-A", 1d, settings, point, Quaternion.identity);
                var late = oldScope.Play("late-A", 1d, settings, point, Quaternion.identity);
                var persistent = player.Play(new FxRequest("persistent", 1d, settings, point, Quaternion.identity));

                SceneManager.SetActiveScene(b);
                GameObject oldRoot = loader.Deliver(0);
                loader.Deliver(2);
                Assert.That(oldRoot.scene, Is.EqualTo(a));
                Assert.That(oldRoot.activeSelf, Is.True);

                oldScope.Close();
                Assert.That(player.Stop(played), Is.False);
                Assert.That(loader.Returns[0], Is.EqualTo(1));
                Assert.That(loader.Cancellations[1], Is.EqualTo(1));
                Assert.That(loader.Returns[2], Is.Zero);
                Assert.That(oldScope.Play("closed", 1d, settings, point, Quaternion.identity).IsValid, Is.False);

                var replacement = newScope.Play("replacement-B", 1d, settings, point, Quaternion.identity);
                GameObject lateRoot = loader.Deliver(1, monitorActivation: true);
                GameObject replacementRoot = loader.Deliver(3);
                oldScope.Close();
                Assert.That(lateRoot.activeSelf, Is.False);
                Assert.That(lateRoot.GetComponent<FxActivationProbe>().EnableCount, Is.Zero);
                Assert.That(lateRoot.transform.parent, Is.Null);
                Assert.That(loader.Returns[1], Is.EqualTo(1));
                Assert.That(player.Stop(late), Is.False);
                Assert.That(replacementRoot.scene, Is.EqualTo(b));
                Assert.That(replacementRoot.activeSelf, Is.True);
                Assert.That(player.Stop(replacement), Is.True);
                Assert.That(player.Stop(persistent), Is.True);
            }
            finally
            {
                oldScope.Close();
                newScope.Close();
                player.Close();
                recycle.Release();
                foreach (GameObject obj in loader.Roots)
                {
                    if (obj != null)
                    {
                        Object.DestroyImmediate(obj);
                    }
                }

                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }

                unloadB = SceneManager.UnloadSceneAsync(b);
                unloadA = SceneManager.UnloadSceneAsync(a);
            }

            yield return unloadB;
            yield return unloadA;
        }

        [Test]
        public void PublicWorldVisibilityReadsLegacyAudienceOnlyWhenPlaying()
        {
            var loader = new Loader();
            RecycleFactory recycle = RecycleFactory.Init();
            double time = 1d;
            var player = new FxPlayer(new ResourceManager(), recycle, loader, () => time);
            try
            {
                var audience = new FxAudienceSource();
                audience.SetIdentities(7, 8);
                var settings = new FxPlaybackSettings(10f);
                var point = new Vector3(1f, 3f, 2f);
                var visibility = new FxWorldVisibility(audience: FxWorldAudience.Owner, audienceState: audience);
                var request = new FxRequest("restricted", 1d, settings, point, Quaternion.identity, visibility);
                Assert.That(player.Play(request).IsValid, Is.False);
                Assert.That(loader.Returns, Is.Empty);
                audience.SetIdentities(7, 7);
                FxHandle accepted = player.Play(request);
                Assert.That(accepted.IsValid, Is.True);
                audience.SetIdentities(7, 8); // In-flight authorization is frozen.
                GameObject restricted = loader.Deliver(0);
                Assert.That(restricted.activeSelf, Is.True);
                Assert.That(restricted.GetComponent<Renderer>().enabled, Is.True);
                Assert.That(restricted.transform.parent.position, Is.EqualTo(point));
                Assert.That(player.Play(request).IsValid, Is.False);
                Assert.That(loader.Returns.Count, Is.EqualTo(1));
                Assert.That(player.Stop(accepted), Is.True);

                var ordinary = new FxRequest("legacy", 1d, settings, point, Quaternion.identity);
                Assert.That(player.Play(ordinary).IsValid, Is.True);
                Assert.That(loader.Deliver(1).activeSelf, Is.True);
            }
            finally
            {
                player.Close();
                recycle.Release();
                foreach (GameObject obj in loader.Roots)
                {
                    if (obj != null)
                    {
                        Object.DestroyImmediate(obj);
                    }
                }
            }
        }

        private sealed class Loader : IFxResourceLoader
        {
            private readonly List<Action<FxResourceLease>> callbacks = new List<Action<FxResourceLease>>();
            internal readonly List<GameObject> Roots = new List<GameObject>();
            internal readonly List<int> Cancellations = new List<int>();
            internal readonly List<int> Returns = new List<int>();

            public Action Borrow(string address, Action<FxResourceLease> onDelivered)
            {
                int index = callbacks.Count;
                callbacks.Add(onDelivered);
                Cancellations.Add(0);
                Returns.Add(0);
                return () => Cancellations[index]++;
            }

            internal GameObject Deliver(int index, bool monitorActivation = false)
            {
                var root = new GameObject("FX lease probe");
                Roots.Add(root);
                root.SetActive(false);
                root.AddComponent<ParticleSystem>();
                if (monitorActivation)
                {
                    root.AddComponent<FxActivationProbe>();
                }
                callbacks[index](new FxResourceLease(root, () => Returns[index]++));
                return root;
            }
        }
    }
}
