using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using LGame.Game.Views;
using LGameFramework.Core;
using NUnit.Framework;

namespace LGame.Game.Tests
{
    /// <summary>验证通用 View 工厂的借出、清理顺序、凭证接管和按类型复用。</summary>
    public sealed class ViewFactoryTests
    {
        private readonly List<Exception> reported = new List<Exception>();
        private RecycleFactory recycleFactory;
        private ViewFactory viewFactory;

        [SetUp]
        public void SetUp()
        {
            reported.Clear();
            TrackedView.Reset();
            ThrowingCreateView.Reset();
            SelfReleasingView.Reset();
            recycleFactory = RecycleFactory.Init(reported.Add);
            viewFactory = new ViewFactory(recycleFactory, reported.Add);
        }

        [TearDown]
        public void TearDown()
        {
            viewFactory?.Close();
            recycleFactory.Release();
            TrackedView.Reset();
            ThrowingCreateView.Reset();
            SelfReleasingView.Reset();
        }

        [Test]
        public void CreatesAndReusesViewsByConcreteTypeAfterFrameEnd()
        {
            TrackedView first = viewFactory.Create<TrackedView>();
            SecondView other = viewFactory.Create<SecondView>();

            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(2));
            Assert.That(viewFactory.Release(first), Is.True);
            Assert.That(viewFactory.Release(other), Is.True);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);

            recycleFactory.ProcessPendingReleases(reported.Add);

            TrackedView reusedFirst = viewFactory.Create<TrackedView>();
            SecondView reusedOther = viewFactory.Create<SecondView>();

            Assert.That(reusedFirst, Is.SameAs(first));
            Assert.That(reusedOther, Is.SameAs(other));
            Assert.That(reusedFirst, Is.Not.SameAs(reusedOther));
            Assert.That(reusedFirst.Created, Is.EqualTo(2));
        }

        [Test]
        public void ReleaseEndsViewBeforeCredentialsAndEndsEachOnce()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            var first = new TestResource();
            var second = new TestResource();
            view.Track(first);
            view.Track(second);
            first.OnRelease = () => view.Events.Add("credential");

            Assert.That(viewFactory.Release(view), Is.True);

            CollectionAssert.AreEqual(new[] { "create", "end", "credential" }, view.Events);
            Assert.That(first.ReleaseCount, Is.EqualTo(1));
            Assert.That(second.ReleaseCount, Is.EqualTo(1));
            Assert.That(viewFactory.Release(view), Is.False);
            Assert.That(first.ReleaseCount, Is.EqualTo(1));
            Assert.That(second.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Is.Empty);
        }

        [Test]
        public void CredentialFailureDoesNotSkipOtherCredentials()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            var failing = new TestResource { Fail = true };
            var normal = new TestResource();
            view.Track(failing);
            view.Track(normal);

            Assert.That(viewFactory.Release(view), Is.True);

            Assert.That(failing.ReleaseCount, Is.EqualTo(1));
            Assert.That(normal.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
        }

        [Test]
        public void ViewCleanupFailureStillEndsCredentialsAndDoesNotReuseDirtyView()
        {
            TrackedView dirty = viewFactory.Create<TrackedView>();
            var resource = new TestResource();
            dirty.Track(resource);
            dirty.FailEnd = true;

            Assert.That(viewFactory.Release(dirty), Is.True);

            Assert.That(dirty.Ended, Is.EqualTo(1));
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);

            recycleFactory.ProcessPendingReleases(reported.Add);

            TrackedView created = viewFactory.Create<TrackedView>();
            Assert.That(created, Is.Not.SameAs(dirty));
            Assert.That(created.IsEnded, Is.False);
        }

        [Test]
        public void LateRegistrationBeforeAndAfterFrameEndIsEndedImmediately()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            viewFactory.Release(view);

            var beforeFrameEnd = new TestResource();
            Assert.That(view.Track(beforeFrameEnd), Is.False);
            Assert.That(beforeFrameEnd.ReleaseCount, Is.EqualTo(1));

            recycleFactory.ProcessPendingReleases(reported.Add);

            var afterFrameEnd = new TestResource();
            Assert.That(view.Track(afterFrameEnd), Is.False);
            Assert.That(afterFrameEnd.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public void ReentrantRegistrationDuringCleanupIsRejectedAndEnded()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            var late = new TestResource();
            bool accepted = true;
            TrackedView.EndAction = target => accepted = target.Track(late);

            viewFactory.Release(view);

            Assert.That(accepted, Is.False);
            Assert.That(late.ReleaseCount, Is.EqualTo(1));
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
        }

        [Test]
        public void CreateFailureLeavesNoActiveViewAndEndsTrackedResources()
        {
            var resource = new TestResource();
            ThrowingCreateView.TrackedResource = resource;

            Assert.Throws<InvalidOperationException>(() => viewFactory.Create<ThrowingCreateView>());

            Assert.That(ThrowingCreateView.Created, Is.EqualTo(1));
            Assert.That(ThrowingCreateView.Ended, Is.EqualTo(1));
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);

            recycleFactory.ProcessPendingReleases(reported.Add);

            ThrowingCreateView.TrackedResource = null;
            ThrowingCreateView.ShouldThrow = false;
            ThrowingCreateView created = viewFactory.Create<ThrowingCreateView>();

            Assert.That(created.IsEnded, Is.False);
            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(1));
        }

        [Test]
        public void ReleaseDuringCreateIsRejectedWithoutLeavingActiveView()
        {
            SelfReleasingView.Factory = viewFactory;
            SelfReleasingView.ShouldRelease = true;

            Assert.Throws<InvalidOperationException>(() => viewFactory.Create<SelfReleasingView>());

            Assert.That(ActiveViewCount(viewFactory), Is.Zero);

            recycleFactory.ProcessPendingReleases(reported.Add);

            SelfReleasingView.ShouldRelease = false;
            SelfReleasingView view = viewFactory.Create<SelfReleasingView>();

            Assert.That(view.IsEnded, Is.False);
            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(1));
        }

        [Test]
        public void LifecycleVersionSeparatesOldCallbacksFromReborrowedView()
        {
            TrackedView first = viewFactory.Create<TrackedView>();
            long oldVersion = first.LifecycleVersion;

            viewFactory.Release(first);
            recycleFactory.ProcessPendingReleases(reported.Add);

            TrackedView second = viewFactory.Create<TrackedView>();

            Assert.That(second, Is.SameAs(first));
            Assert.That(second.LifecycleVersion, Is.GreaterThan(oldVersion));
            Assert.That(second.IsCurrentFor(oldVersion), Is.False);
            Assert.That(second.IsCurrentFor(second.LifecycleVersion), Is.True);
        }

        [Test]
        public void OldLifecycleVersionCannotRegisterIntoReborrowedView()
        {
            TrackedView first = viewFactory.Create<TrackedView>();
            long oldVersion = first.LifecycleVersion;
            viewFactory.Release(first);
            recycleFactory.ProcessPendingReleases(reported.Add);

            TrackedView second = viewFactory.Create<TrackedView>();
            Assert.That(second, Is.SameAs(first));
            Assert.That(second.LifecycleVersion, Is.GreaterThan(oldVersion));

            var oldResource = new TestResource();
            var newResource = new TestResource();
            Assert.That(second.TrackForVersion(oldResource, oldVersion), Is.False);
            Assert.That(oldResource.ReleaseCount, Is.EqualTo(1));
            Assert.That(second.Track(newResource), Is.True);

            Assert.That(viewFactory.Release(second), Is.True);
            Assert.That(oldResource.ReleaseCount, Is.EqualTo(1));
            Assert.That(newResource.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Is.Empty);
        }

        [Test]
        public void CloseEndsAllViewsContinuesAfterFailureAndIsIdempotent()
        {
            TrackedView first = viewFactory.Create<TrackedView>();
            TrackedView failing = viewFactory.Create<TrackedView>();
            failing.FailEnd = true;
            TrackedView last = viewFactory.Create<TrackedView>();

            viewFactory.Close();

            Assert.That(first.IsEnded, Is.True);
            Assert.That(failing.IsEnded, Is.True);
            Assert.That(last.IsEnded, Is.True);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
            Assert.That(reported, Has.Count.EqualTo(1));

            Assert.DoesNotThrow(() => viewFactory.Close());
            Assert.Throws<InvalidOperationException>(() => viewFactory.Create<TrackedView>());
        }

        [Test]
        public void CoreViewTypesExposeNoEntityOrResourceTypes()
        {
            Type[] coreTypes = { typeof(ViewObject), typeof(ViewFactory), typeof(IViewResource) };
            foreach (Type coreType in coreTypes)
            {
                AssertNoForbiddenTypes(coreType);
                foreach (ConstructorInfo constructor in coreType.GetConstructors(BindingFlags.Instance | BindingFlags.Public))
                {
                    foreach (ParameterInfo parameter in constructor.GetParameters())
                    {
                        AssertNoForbiddenTypes(parameter.ParameterType);
                    }
                }

                foreach (MethodInfo method in coreType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    AssertNoForbiddenTypes(method.ReturnType);
                    foreach (ParameterInfo parameter in method.GetParameters())
                    {
                        AssertNoForbiddenTypes(parameter.ParameterType);
                    }
                }
            }
        }

        /// <summary>读取工厂私有活动集合，仅用于测试观察，不新增 Runtime 入口。</summary>
        private static int ActiveViewCount(ViewFactory factory)
        {
            FieldInfo field = typeof(ViewFactory).GetField(
                "activeViews", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            var views = (IDictionary)field.GetValue(factory);
            return views.Count;
        }

        private static void AssertNoForbiddenTypes(Type type)
        {
            Assert.That(type, Is.Not.Null);
            if (type.IsByRef || type.IsArray)
            {
                AssertNoForbiddenTypes(type.GetElementType());
                return;
            }

            if (type.IsGenericType)
            {
                foreach (Type argument in type.GetGenericArguments())
                {
                    AssertNoForbiddenTypes(argument);
                }
            }

            string typeNamespace = type.Namespace;
            Assert.That(
                typeNamespace == null ||
                (!typeNamespace.StartsWith("AddressableResources") &&
                 !typeNamespace.StartsWith("LGame.Game.Entities")),
                Is.True,
                "Core view type depends on a forbidden namespace: " + type);
        }

        /// <summary>记录生命周期事件并允许注入清理动作的 View 测试类型。</summary>
        public class TrackedView : ViewObject
        {
            public static Action<TrackedView> CreateAction;
            public static Action<TrackedView> EndAction;

            public readonly List<string> Events = new List<string>();

            public int Created { get; private set; }

            public int Ended { get; private set; }

            public bool FailEnd { get; set; }

            public static void Reset()
            {
                CreateAction = null;
                EndAction = null;
            }

            public bool Track(IViewResource resource)
            {
                return TrackResource(resource, LifecycleVersion);
            }

            public bool TrackForVersion(IViewResource resource, long lifecycleVersion)
            {
                return TrackResource(resource, lifecycleVersion);
            }

            public bool IsCurrentFor(long version)
            {
                return IsLifecycleCurrent(version);
            }

            protected override void OnCreate()
            {
                Created++;
                Events.Add("create");
                Action<TrackedView> action = CreateAction;
                if (action != null)
                {
                    action(this);
                }
            }

            protected override void OnEnd()
            {
                Ended++;
                Events.Add("end");
                Action<TrackedView> action = EndAction;
                if (action != null)
                {
                    action(this);
                }

                if (FailEnd)
                {
                    throw new InvalidOperationException("test view cleanup failure");
                }
            }
        }

        /// <summary>用于验证按具体类型复用的第二种 View 测试类型。</summary>
        public sealed class SecondView : ViewObject
        {
        }

        /// <summary>在创建扩展中抛错并可选择登记资源凭证的 View 测试类型。</summary>
        public sealed class ThrowingCreateView : ViewObject
        {
            public static IViewResource TrackedResource;
            public static bool ShouldThrow;
            public static int Created;
            public static int Ended;

            public static void Reset()
            {
                TrackedResource = null;
                ShouldThrow = true;
                Created = 0;
                Ended = 0;
            }

            protected override void OnCreate()
            {
                Created++;
                IViewResource resource = TrackedResource;
                if (resource != null)
                {
                    TrackResource(resource, LifecycleVersion);
                }

                if (ShouldThrow)
                {
                    throw new InvalidOperationException("test create failure");
                }
            }

            protected override void OnEnd()
            {
                Ended++;
            }
        }

        /// <summary>在创建扩展中重入释放自身的 View 测试类型。</summary>
        public sealed class SelfReleasingView : ViewObject
        {
            public static ViewFactory Factory;
            public static bool ShouldRelease;

            public static void Reset()
            {
                Factory = null;
                ShouldRelease = false;
            }

            protected override void OnCreate()
            {
                if (ShouldRelease)
                {
                    Factory.Release(this);
                }
            }
        }

        /// <summary>记录结束次数并支持注入动作或失败的可控资源凭证。</summary>
        public sealed class TestResource : IViewResource
        {
            public int ReleaseCount { get; private set; }

            public bool Fail { get; set; }

            public Action OnRelease { get; set; }

            public void Release()
            {
                ReleaseCount++;
                Action action = OnRelease;
                if (action != null)
                {
                    action();
                }

                if (Fail)
                {
                    throw new InvalidOperationException("test credential failure");
                }
            }
        }
    }
}
