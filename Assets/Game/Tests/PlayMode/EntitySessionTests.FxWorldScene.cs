using System.Collections;
using LGame.Game.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    public sealed partial class EntitySessionTests
    {
        [UnityTest]
        public IEnumerator SameSceneKeyReplacementDoesNotReviveOrCloseTheOldFxScope()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene a = SceneManager.CreateScene("FX scope test A");
            Scene b = SceneManager.CreateScene("FX scope test B");
            const string sceneKey = "test-content";
            var settings = new FxPlaybackSettings(10f);
            SceneManager.SetActiveScene(a);
            var first = sessions.CreateSceneContentSession(sceneKey);
            var oldScope = sessions.GetSceneWorldFx(first, a);
            var oldHandle = oldScope.Play(PendingAddress, Time.timeAsDouble, settings,
                Vector3.one, Quaternion.identity);
            Assert.That(oldHandle.IsValid, Is.True);
            yield return WaitFor(() => pendingProvider.HasPending, "Old scene borrow never started.");

            Assert.That(sessions.CloseSceneContentSession(sceneKey), Is.True);
            SceneManager.SetActiveScene(b);
            var current = sessions.CreateSceneContentSession(sceneKey);
            var newScope = sessions.GetSceneWorldFx(current, b);
            Assert.That(newScope, Is.Not.SameAs(oldScope));
            Assert.That(oldScope.Play(ReuseAddress, Time.timeAsDouble, settings,
                Vector3.one, Quaternion.identity).IsValid, Is.False);
            Assert.Throws<System.ArgumentException>(() => sessions.GetSceneWorldFx(first, a));

            var newHandle = newScope.Play(ReuseAddress, Time.timeAsDouble, settings,
                Vector3.one, Quaternion.identity);
            Assert.That(newHandle.IsValid, Is.True);
            Assert.That(sessions.Fx.Stop(oldHandle), Is.False);
            Assert.That(sessions.Fx.Stop(newHandle), Is.True);
            sessions.CloseSceneContentSession(sceneKey);
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(b);
            yield return SceneManager.UnloadSceneAsync(a);
        }
    }
}
