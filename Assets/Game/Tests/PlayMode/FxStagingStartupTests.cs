using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    public sealed class FxStagingStartupTests
    {
        [UnityTest]
        public IEnumerator AppOwnsOneInactiveFxStagingRootAcrossSceneUnloadAndClosesIt()
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene origin = SceneManager.CreateScene("FX Staging Startup Test");
            SceneManager.SetActiveScene(origin);
            var host = new GameObject("FX staging integration app host");
            GameObject staging = null;
            AppMain app = null;
            try
            {
                Assert.That(AppMain.TryInit(host.transform, out app), Is.True);
                staging = FindRoot();
                Assert.That(staging, Is.Not.Null);
                Assert.That(staging.activeSelf, Is.False);
                Assert.That(staging.activeInHierarchy, Is.False);
                Assert.That(staging.transform.parent, Is.Null);
                Assert.That(staging.scene, Is.Not.EqualTo(origin));
                Assert.That(AppMain.TryInit(host.transform, out _), Is.False);
                Assert.That(FindRoot(), Is.SameAs(staging));

                // Keep the bootstrap host alive while simulating a regular scene unload.
                Object.DontDestroyOnLoad(host);
                SceneManager.SetActiveScene(previous);
                yield return SceneManager.UnloadSceneAsync(origin);
                Assert.That(FindRoot(), Is.SameAs(staging));
                Assert.That(staging.activeSelf, Is.False);

                app.Release();
                app = null;
                yield return null;
                Assert.That(staging == null, Is.True);
            }
            finally
            {
                app?.Release();
                if (host != null)
                {
                    Object.Destroy(host);
                }

                if (previous.IsValid() && previous.isLoaded)
                {
                    SceneManager.SetActiveScene(previous);
                }

                if (origin.IsValid() && origin.isLoaded)
                {
                    SceneManager.UnloadSceneAsync(origin);
                }
            }
        }

        private static GameObject FindRoot() => Resources.FindObjectsOfTypeAll<GameObject>()
            .SingleOrDefault(item => item.name == "FX Pending Model (Hidden)" && item.scene.IsValid());
    }
}
