using System;
using System.Reflection;
using AddressableResources;
using LGame.Game.Settings;
using LGameFramework.Core;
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
                Assert.That(ResourceManager.Instance, Is.SameAs(app.Resources));
                Assert.That(PoolManager.IsStarted, Is.True);
                Assert.That(RecycleFactory.IsStarted, Is.True);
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

            Assert.That(AppMain.IsStarted, Is.False);
            Assert.That(ResourceManager.IsStarted, Is.False);
            Assert.That(PoolManager.IsStarted, Is.False);
            Assert.That(RecycleFactory.IsStarted, Is.False);
        }

        [Test]
        public void RejectsDuplicatePoolAddressesBeforeCreatingRoots()
        {
            var host = new GameObject("Invalid pool configuration test host");
            PoolManager pools = null;
            RecycleFactory factory = null;
            try
            {
                var pool = new ResourceConfiguration.Pool("tests/prefab", 2, 1, -1f);
                var configuration = new ResourceConfiguration(30f, 0f, 60f, 16, 64, 8, 16, pool, pool);

                pools = PoolManager.Start(configuration.DestroyBudget);
                factory = RecycleFactory.Start(Debug.LogException);
                var unrelatedPool = new ObjectPool<object>("tests/unrelated");
                pools.RegisterPool(unrelatedPool);

                Assert.Throws<ArgumentException>(() => ResourceManager.Start(host.transform, configuration));
                Assert.That(host.transform.childCount, Is.Zero);
                Assert.That(ResourceManager.IsStarted, Is.False);
                Assert.That(pools.Find<GameObject>(pool.Address), Is.Null);
                Assert.That(pools.Find<object>(unrelatedPool.Key), Is.SameAs(unrelatedPool));
            }
            finally
            {
                Object.DestroyImmediate(host);
                pools?.Shutdown();
                factory?.Shutdown();
            }
        }

        [Test]
        public void FailedApplicationStartupRollsBackOnlyTheServicesItStarted()
        {
            var host = new GameObject("Conflicting service startup test host");
            PoolManager existing = PoolManager.Start(1);
            try
            {
                MethodInfo tryStart = typeof(AppMain).GetMethod("TryStart", BindingFlags.Static | BindingFlags.NonPublic);
                object[] arguments = { host.transform, null };

                var failure = Assert.Throws<TargetInvocationException>(() => tryStart.Invoke(null, arguments));

                Assert.That(failure.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(AppMain.IsStarted, Is.False);
                Assert.That(ResourceManager.IsStarted, Is.False);
                Assert.That(RecycleFactory.IsStarted, Is.False);
                Assert.That(PoolManager.Instance, Is.SameAs(existing));
            }
            finally
            {
                existing.Shutdown();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ResourceManagerOnlyReleasesItsOwnPools()
        {
            var host = new GameObject("Shared pool test host");
            AppMain app = null;
            try
            {
                MethodInfo tryStart = typeof(AppMain).GetMethod("TryStart", BindingFlags.Static | BindingFlags.NonPublic);
                object[] arguments = { host.transform, null };
                Assert.That(tryStart.Invoke(null, arguments), Is.True);
                app = (AppMain)arguments[1];
                PoolManager pools = PoolManager.Instance;

                const string resourceAddress = "tests/owned-prefab";
                app.Resources.ConfigurePool(resourceAddress, 2);
                Assert.That(pools.Find<GameObject>(resourceAddress), Is.Not.Null);

                var unrelatedPool = new ObjectPool<object>("tests/shared-pool");
                unrelatedPool.Put(new object());
                pools.RegisterPool(unrelatedPool);
                app.Resources.ReleasePool(unrelatedPool.Key);
                app.Resources.ReleaseAllPools();
                Assert.That(unrelatedPool.Count, Is.EqualTo(1));

                Object.DestroyImmediate(host);
                app.Resources.Shutdown();
                Assert.That(pools.Find<GameObject>(resourceAddress), Is.Null);
                Assert.That(pools.Find<object>(unrelatedPool.Key), Is.SameAs(unrelatedPool));
                Assert.That(unrelatedPool.Count, Is.EqualTo(1));

                app.RequestStop();
                Assert.That(pools.Find<object>(unrelatedPool.Key), Is.Null);
                Assert.That(unrelatedPool.Count, Is.Zero);
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                app?.RequestStop();
            }
        }

        [Test]
        public void PoolServiceCanRestartAfterTheCurrentInstanceShutsDown()
        {
            PoolManager first = PoolManager.Start(1);
            PoolManager second = null;
            try
            {
                Assert.That(PoolManager.Instance, Is.SameAs(first));
                Assert.Throws<InvalidOperationException>(() => PoolManager.Start(1));

                first.Shutdown();
                Assert.Throws<InvalidOperationException>(() => _ = PoolManager.Instance);
                second = PoolManager.Start(1);
                first.Shutdown();
                Assert.That(PoolManager.Instance, Is.SameAs(second));
                Assert.That(second, Is.Not.SameAs(first));
            }
            finally
            {
                first.Shutdown();
                second?.Shutdown();
            }
        }
    }
}
