using System;
using System.Reflection;
using System.Text.RegularExpressions;
using AddressableResources;
using LGame.Game.Settings;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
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
                MethodInfo tryInit = typeof(AppMain).GetMethod("TryInit", BindingFlags.Static | BindingFlags.NonPublic);
                object[] arguments = { host.transform, null };
                Assert.That(tryInit.Invoke(null, arguments), Is.True);
                app = (AppMain)arguments[1];

                Assert.That(AppMain.Instance, Is.SameAs(app));
                Assert.That(ResourceManager.Instance, Is.SameAs(app.Resources));
                Assert.That(app.Sessions, Is.Not.Null);
                Assert.That(app.Sessions.Player, Is.Not.Null);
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
                app?.Release();
                GameQualitySettings.SetQualityLevel(previous);
            }

            Assert.That(app.Resources, Is.Null);
            Assert.That(app.Sessions, Is.Null);
        }

        [Test]
        public void BorrowStateChangesAtCreateAndSubmissionNotAtFrameEnd()
        {
            var factory = new RecycleFactory();
            var neverBorrowed = new SuccessfulRecycle();
            Assert.That(neverBorrowed.IsInUse, Is.False);
            Assert.Throws<InvalidOperationException>(() => factory.Recycle(neverBorrowed));

            SuccessfulRecycle item = factory.Create<SuccessfulRecycle>();
            IRecycle loan = item;
            Assert.That(loan.IsInUse, Is.True);
            factory.Recycle(item);
            Assert.That(loan.IsInUse, Is.False);
            Assert.That(item.Completed, Is.False);
            Assert.Throws<InvalidOperationException>(() => factory.Recycle(item));
            factory.ProcessPendingRecycles();
            Assert.That(loan.IsInUse, Is.False);
            Assert.That(item.Completed, Is.True);

            SuccessfulRecycle reused = factory.Create<SuccessfulRecycle>();
            Assert.That(reused, Is.SameAs(item));
            Assert.That(reused.IsInUse, Is.True);
            factory.Recycle(reused);
            factory.Release();
        }

        [Test]
        public void BorrowStateIsReadOnlyAcrossThePublicApi()
        {
            Assert.That(typeof(IRecycle).GetProperty(nameof(IRecycle.IsInUse)).CanWrite, Is.False);
            PropertyInfo state = typeof(Recyclable).GetProperty(nameof(IRecycle.IsInUse));
            Assert.That(state.GetSetMethod(true).IsAssembly, Is.True);
            Assert.That(typeof(IRecycle).GetMethods(BindingFlags.NonPublic | BindingFlags.Instance), Is.Empty);
            Type record = typeof(ResourceManager).Assembly.GetType("AddressableResources.PrefabRecord", true);
            Type usage = typeof(Views.PrefabView).GetNestedType("PrefabResourceUsage", BindingFlags.NonPublic);
            foreach (Type type in new[] { typeof(Entities.Entity), typeof(Views.ViewObject), record, usage })
            {
                PropertyInfo property = type.GetProperty(nameof(IRecycle.IsInUse));
                Assert.That(property.DeclaringType, Is.EqualTo(typeof(Recyclable)), type.Name);
                Assert.That(property.GetSetMethod(), Is.Null, type.Name);
            }
        }

        [Test]
        public void PrefabRecordCanBeReborrowedOnlyAfterFrameEnd()
        {
            var factory = new RecycleFactory();
            Type record = typeof(ResourceManager).Assembly.GetType("AddressableResources.PrefabRecord", true);
            MethodInfo create = typeof(RecycleFactory).GetMethod(nameof(RecycleFactory.Create)).MakeGenericMethod(record);
            var first = (Recyclable)create.Invoke(factory, null);
            Assert.That(first.IsInUse, Is.True);
            factory.Recycle(first);
            Assert.That(first.IsInUse, Is.False);
            var second = (Recyclable)create.Invoke(factory, null);
            Assert.That(second, Is.Not.SameAs(first));
            factory.ProcessPendingRecycles();
            Assert.That(first.IsInUse, Is.False);
            var reused = (Recyclable)create.Invoke(factory, null);
            Assert.That(reused, Is.SameAs(first));
            Assert.That(reused.IsInUse, Is.True);
            factory.Recycle(second);
            factory.Recycle(reused);
            factory.Release();
        }

        [Test]
        public void ApplicationReportsFrameAndShutdownErrorsBeforeClosingExceptionService()
        {
            var host = new GameObject("Exception service integration host");
            AppMain app = null;
            try
            {
                Assert.That(AppMain.TryInit(host.transform, out app), Is.True);
                RecycleFactory factory = RecycleFactory.Instance;
                factory.Recycle(factory.Create<FailedRecycle>());
                var next = factory.Create<SuccessfulRecycle>();
                factory.Recycle(next);
                LogAssert.Expect(LogType.Exception, new Regex("test failed recycle"));
                var driver = host.GetComponent<RecycleFrameDriver>();
                Assert.That(driver, Is.Not.Null);
                Assert.That(driver.enabled, Is.True);
                factory.ProcessPendingRecycles();
                Assert.That(next.Completed, Is.True);

                factory.Recycle(factory.Create<FailedRecycle>());
                LogAssert.Expect(LogType.Exception, new Regex("test failed recycle"));
                Object.DestroyImmediate(host);
                app.Release();
                ExceptionService.Instance.Report(new Exception("service must already be closed"));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                app?.Release();
            }
        }

        [Test]
        public void RecycleFrameDriverIsNotPublicAndOnlyRunsUntilFactoryShutdown()
        {
            Assert.That(typeof(RecycleFactory).GetMethod("ProcessPendingRecycles"), Is.Null);

            var host = new GameObject("Recycle frame driver test host");
            RecycleFactory factory = RecycleFactory.Init(host.transform);
            try
            {
                var driver = host.GetComponent<RecycleFrameDriver>();
                var first = factory.Create<SuccessfulRecycle>();
                factory.Recycle(first);
                var second = factory.Create<SuccessfulRecycle>();
                Assert.That(first.Completed, Is.False);
                Assert.That(second, Is.Not.SameAs(first));

                factory.ProcessPendingRecycles();
                Assert.That(first.Completed, Is.True);
                Assert.That(factory.Create<SuccessfulRecycle>(), Is.SameAs(first));

                factory.Release();
                Assert.That(driver.enabled, Is.False);
                Assert.That(RecycleFactory.Init(host.transform), Is.SameAs(factory));
                Assert.That(driver.enabled, Is.True);
                Assert.That(host.GetComponents<RecycleFrameDriver>().Length, Is.EqualTo(1));
            }
            finally
            {
                factory.Release();
                Object.DestroyImmediate(host);
            }
        }

        /// <summary>模拟帧末回收失败，以验证异常出口和队列继续处理。</summary>
        public sealed class FailedRecycle : Recyclable
        {
            protected override void OnRecycle()
            {
                throw new InvalidOperationException("test failed recycle");
            }
        }

        /// <summary>记录同一帧的后续对象是否被处理。</summary>
        public sealed class SuccessfulRecycle : Recyclable
        {
            public bool Completed { get; private set; }

            protected override void OnRecycle()
            {
                Completed = true;
            }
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

                pools = PoolManager.Init(configuration.DestroyBudget);
                ExceptionService.Init();
                factory = RecycleFactory.Init();
                var unrelatedPool = new ObjectPool<object>("tests/unrelated");
                pools.RegisterPool(unrelatedPool);

                Assert.Throws<ArgumentException>(() => ResourceManager.Init(host.transform, configuration));
                Assert.That(host.transform.childCount, Is.Zero);
                Assert.That(pools.Find<GameObject>(pool.Address), Is.Null);
                Assert.That(pools.Find<object>(unrelatedPool.Key), Is.SameAs(unrelatedPool));
            }
            finally
            {
                Object.DestroyImmediate(host);
                pools?.Release();
                factory?.Release();
                ExceptionService.Instance.Release();
            }
        }

        [Test]
        public void ResourceManagerOnlyReleasesItsOwnPools()
        {
            var host = new GameObject("Shared pool test host");
            AppMain app = null;
            try
            {
                MethodInfo tryInit = typeof(AppMain).GetMethod("TryInit", BindingFlags.Static | BindingFlags.NonPublic);
                object[] arguments = { host.transform, null };
                Assert.That(tryInit.Invoke(null, arguments), Is.True);
                app = (AppMain)arguments[1];
                PoolManager pools = PoolManager.Instance;

                const string resourceAddress = "tests/owned-prefab";
                app.Resources.ConfigurePool(resourceAddress, 2);
                Assert.That(pools.Find<GameObject>(resourceAddress), Is.Null, "资源池不能绕过借用凭证直接 Get / Put");
                var replacement = new ObjectPool<GameObject>(resourceAddress);
                Assert.Throws<ArgumentException>(() => pools.RegisterPool(replacement), "键仍必须由资源池持有");

                var unrelatedPool = new ObjectPool<object>("tests/shared-pool");
                unrelatedPool.Put(new object());
                pools.RegisterPool(unrelatedPool);
                app.Resources.ReleasePool(unrelatedPool.Key);
                app.Resources.ReleaseAllPools();
                Assert.That(unrelatedPool.Count, Is.EqualTo(1));

                Object.DestroyImmediate(host);
                app.Resources.Release();
                pools.RegisterPool(replacement);
                Assert.That(pools.Find<GameObject>(resourceAddress), Is.SameAs(replacement));
                Assert.That(pools.Find<object>(unrelatedPool.Key), Is.SameAs(unrelatedPool));
                Assert.That(unrelatedPool.Count, Is.EqualTo(1));

                app.Release();
                Assert.That(pools.Find<object>(unrelatedPool.Key), Is.Null);
                Assert.That(unrelatedPool.Count, Is.Zero);
            }
            finally
            {
                if (host != null)
                {
                    Object.DestroyImmediate(host);
                }

                app?.Release();
            }
        }

        [Test]
        public void PoolServiceCanInitializeAfterTheCurrentInstanceIsReleased()
        {
            PoolManager pools = PoolManager.Init(1);
            try
            {
                Assert.That(PoolManager.Instance, Is.SameAs(pools));

                pools.Release();
                Assert.That(PoolManager.Instance, Is.SameAs(pools));
                Assert.That(PoolManager.Init(2), Is.SameAs(pools));
            }
            finally
            {
                pools.Release();
            }
        }

        [Test]
        public void ApplicationReusesServiceInstancesWhenInitializedAgain()
        {
            var firstHost = new GameObject("First initialization host");
            var secondHost = new GameObject("Second initialization host");
            AppMain app = null;
            try
            {
                MethodInfo tryInit = typeof(AppMain).GetMethod("TryInit", BindingFlags.Static | BindingFlags.NonPublic);
                object[] arguments = { firstHost.transform, null };
                Assert.That(tryInit.Invoke(null, arguments), Is.True);
                app = (AppMain)arguments[1];
                ResourceManager resources = ResourceManager.Instance;
                PoolManager pools = PoolManager.Instance;
                RecycleFactory factory = RecycleFactory.Instance;
                resources.ConfigurePool("tests/old-pool", 2);

                Object.DestroyImmediate(firstHost);
                app.Release();
                Assert.That(AppMain.Instance, Is.SameAs(app));
                Assert.That(ResourceManager.Instance, Is.SameAs(resources));
                Assert.That(PoolManager.Instance, Is.SameAs(pools));
                Assert.That(RecycleFactory.Instance, Is.SameAs(factory));

                arguments = new object[] { secondHost.transform, null };
                Assert.That(tryInit.Invoke(null, arguments), Is.True);
                Assert.That(arguments[1], Is.SameAs(app));
                Assert.That(app.Resources, Is.SameAs(resources));
                Assert.That(PoolManager.Instance, Is.SameAs(pools));
                Assert.That(RecycleFactory.Instance, Is.SameAs(factory));
                Assert.That(secondHost.transform.childCount, Is.EqualTo(2));
                Assert.That(pools.Find<GameObject>("tests/old-pool"), Is.Null);
            }
            finally
            {
                if (firstHost != null)
                {
                    Object.DestroyImmediate(firstHost);
                }

                Object.DestroyImmediate(secondHost);
                app?.Release();
            }
        }
    }
}
