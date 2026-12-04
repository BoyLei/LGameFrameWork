using System;
using System.Reflection;
using AddressableResources;
using LGame.Game.Settings;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LGame.Game.Tests
{
    /// <summary>验证品质档位、配置查询以及应用启动时的资源装配。</summary>
    public sealed class QualityResourceConfigTests
    {
        [TestCase(GameQualityLevel.Low)]
        [TestCase(GameQualityLevel.Medium)]
        [TestCase(GameQualityLevel.High)]
        public void ReadsEachConfiguredQuality(GameQualityLevel level)
        {
            ResourceConfiguration configuration = ResConfig.Get(level);

            Assert.That(ResConfig.Get(level), Is.SameAs(configuration));
            Assert.That(configuration.PrefabIdleSeconds, Is.GreaterThanOrEqualTo(0));
            Assert.That(configuration.AssetIdleSeconds, Is.GreaterThanOrEqualTo(0));
            Assert.That(configuration.DefaultPoolInstanceIdleSeconds, Is.GreaterThanOrEqualTo(0));
            Assert.That(configuration.DefaultPoolCapacity, Is.GreaterThanOrEqualTo(0));
            Assert.That(configuration.ScanBudget, Is.Positive);
            Assert.That(configuration.DestroyBudget, Is.Positive);
            Assert.That(configuration.EntryBudget, Is.Positive);
        }

        [Test]
        public void RejectsUnknownQualityAndKeepsCurrentSelection()
        {
            GameQualityLevel previous = GameQualitySettings.GetQualityLevel();
            try
            {
                GameQualitySettings.SetQualityLevel(GameQualityLevel.High);
                Assert.That(GameQualitySettings.GetQualityLevel(), Is.EqualTo(GameQualityLevel.High));
                Assert.Throws<ArgumentOutOfRangeException>(() => GameQualitySettings.SetQualityLevel((GameQualityLevel)99));
                Assert.That(GameQualitySettings.GetQualityLevel(), Is.EqualTo(GameQualityLevel.High));
                Assert.Throws<ArgumentOutOfRangeException>(() => ResConfig.Get((GameQualityLevel)99));
            }
            finally
            {
                GameQualitySettings.SetQualityLevel(previous);
            }
        }

        [Test]
        public void ApplicationUsesTheSelectedStartupConfigurationAndStopsWhenEmpty()
        {
            GameQualityLevel previous = GameQualitySettings.GetQualityLevel();
            var host = new GameObject("Resource app test host");
            AppMain app = null;
            try
            {
                GameQualitySettings.SetQualityLevel(GameQualityLevel.Low);
                MethodInfo tryStart = typeof(AppMain).GetMethod("TryStart", BindingFlags.Static | BindingFlags.NonPublic);
                object[] arguments = { host.transform, null };
                Assert.That(tryStart.Invoke(null, arguments), Is.True);
                app = (AppMain)arguments[1];

                Assert.That(AppMain.Instance, Is.SameAs(app));
                Assert.That(host.transform.childCount, Is.EqualTo(2));
                ResourceConfiguration configuration = ResConfig.Get(GameQualityLevel.Low);
                GameQualitySettings.SetQualityLevel(GameQualityLevel.High);
                Assert.That(app.Resources.PrefabIdleSeconds, Is.EqualTo(configuration.PrefabIdleSeconds));
                Assert.That(app.Resources.AssetIdleSeconds, Is.EqualTo(configuration.AssetIdleSeconds));
                Assert.That(app.Resources.DefaultPoolInstanceIdleSeconds, Is.EqualTo(configuration.DefaultPoolInstanceIdleSeconds));
                Assert.That(app.Resources.DefaultPoolCapacity, Is.EqualTo(configuration.DefaultPoolCapacity));
                Assert.That(app.Resources.ScanBudget, Is.EqualTo(configuration.ScanBudget));
                Assert.That(app.Resources.DestroyBudget, Is.EqualTo(configuration.DestroyBudget));
                Assert.That(app.Resources.EntryBudget, Is.EqualTo(configuration.EntryBudget));
            }
            finally
            {
                Object.DestroyImmediate(host);
                app?.RequestStop();
                GameQualitySettings.SetQualityLevel(previous);
            }

            Assert.That(app.Resources.IsShutdownComplete, Is.True);
            Assert.That(AppMain.Instance, Is.Null);
        }

        [Test]
        public void RejectsDuplicatePoolAddressesBeforeCreatingRoots()
        {
            var host = new GameObject("Invalid pool configuration test host");
            try
            {
                var pool = new ResourceConfiguration.Pool("tests/prefab", 2, 1, -1f);
                var configuration = new ResourceConfiguration(30f, 0f, 60f, 16, 64, 8, 16, pool, pool);

                Assert.Throws<ArgumentException>(() => new ResourceManager(host.transform, configuration));
                Assert.That(host.transform.childCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
