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
            ExceptionService.Init(reported.Add);
            recycleFactory = RecycleFactory.Init();
            viewFactory = new ViewFactory(recycleFactory);
        }

        [TearDown]
        public void TearDown()
        {
            viewFactory?.Close();
            recycleFactory.Release();
            ExceptionService.Instance.Release();
            TrackedView.Reset();
            ThrowingCreateView.Reset();
            SelfReleasingView.Reset();
        }

        [Test]
        public void FactoryContractCreatesConcreteViewsWithoutBusinessArguments()
        {
            IFactory<ViewObject> factory = viewFactory;
            TrackedView.CreateAction = view =>
            {
                Assert.That(view.IsEnded, Is.False);
                Assert.That(view.IsInUse, Is.True);
            };
            TrackedView.EndAction = view =>
            {
                Assert.That(view.IsEnded, Is.True);
                Assert.That(view.IsInUse, Is.True);
                Assert.That(view.HasOwner, Is.True);
            };

            TrackedView first = factory.Create<TrackedView>();
            Assert.That(first.HasOwner, Is.True);
            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(1));
            Assert.That(new ViewFactory(recycleFactory).Release(first), Is.False);
            Assert.That(factory.Release(first), Is.True);
            Assert.That(first.HasOwner, Is.False);
            Assert.That(first.IsInUse, Is.False);
            Assert.That(factory.Release(first), Is.False);
            recycleFactory.ProcessPendingRecycles();
            TrackedView reused = factory.Create<TrackedView>();
            Assert.That(reused, Is.SameAs(first));
            Assert.That(factory.Release(reused), Is.True);
            viewFactory.Close();
            Assert.Throws<InvalidOperationException>(() => factory.Create<TrackedView>());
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

            recycleFactory.ProcessPendingRecycles();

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
            view.Track(normal);
            view.Track(failing);

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Release(view));

            Assert.That(error.Message, Is.EqualTo("test credential failure"));
            Assert.That(failing.ReleaseCount, Is.EqualTo(1));
            Assert.That(normal.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Is.Empty);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
            recycleFactory.ProcessPendingRecycles();
            Assert.That(viewFactory.Create<TrackedView>(), Is.SameAs(view));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ViewCleanupFailureStillEndsCredentialsAndDoesNotReuseDirtyView(bool submittedEarly)
        {
            TrackedView dirty = viewFactory.Create<TrackedView>();
            Assert.Throws<InvalidOperationException>(() => recycleFactory.Recycle(dirty));
            Assert.That(dirty.IsInUse, Is.True);
            var resource = new TestResource();
            dirty.Track(resource);
            dirty.FailEnd = true;
            if (submittedEarly)
            {
                recycleFactory.Submit(dirty);
            }

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Release(dirty));

            Assert.That(error.Message, Is.EqualTo("test view cleanup failure"));
            Assert.That(dirty.Ended, Is.EqualTo(1));
            Assert.That(dirty.IsEnded, Is.True);
            Assert.That(dirty.IsInUse, Is.False);
            Assert.That(dirty.HasOwner, Is.False);
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Is.Empty);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);

            recycleFactory.ProcessPendingRecycles();

            TrackedView created = viewFactory.Create<TrackedView>();
            Assert.That(created, Is.Not.SameAs(dirty));
            Assert.That(created.IsEnded, Is.False);
        }

        [Test]
        public void ViewFailureWinsOverCredentialFailureAndAllCredentialsEnd()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            var last = new TestResource();
            var failing = new TestResource { Fail = true };
            var first = new TestResource();
            view.Track(last);
            view.Track(failing);
            view.Track(first);
            view.FailEnd = true;
            TrackedView.EndAction = target =>
            {
                Assert.That(target.IsEnded, Is.True);
                Assert.That(target.HasOwner, Is.True);
                Assert.That(viewFactory.Release(target), Is.False);
            };

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Release(view));

            Assert.That(error.Message, Is.EqualTo("test view cleanup failure"));
            Assert.That(view.HasOwner, Is.False);
            Assert.That(first.ReleaseCount, Is.EqualTo(1));
            Assert.That(failing.ReleaseCount, Is.EqualTo(1));
            Assert.That(last.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0].Message, Is.EqualTo("test credential failure"));
        }

        [Test]
        public void CreateFailureWinsOverRollbackFailure()
        {
            var resource = new TestResource { Fail = true };
            ThrowingCreateView.TrackedResource = resource;

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Create<ThrowingCreateView>());

            Assert.That(error.Message, Is.EqualTo("test create failure"));
            Assert.That(error.StackTrace, Does.Contain("OnCreate"));
            Assert.That(error.Data, Is.Empty);
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(ThrowingCreateView.Ended, Is.EqualTo(1));
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0].Message, Is.EqualTo("test credential failure"));
        }

        [Test]
        public void RecycleSubmissionFailureIsNotSwallowed()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            var resource = new TestResource();
            view.Track(resource);
            // 模拟错误的提前提交；工厂再次提交时必须暴露重复归还错误。
            recycleFactory.Submit(view);

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Release(view));

            Assert.That(error.Message, Does.Contain("not in use"));
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(view.HasOwner, Is.False);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
            Assert.That(reported, Is.Empty);
        }

        [Test]
        public void CredentialErrorWinsWhenRecycleAlsoFails()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            var resource = new TestResource { Fail = true };
            view.Track(resource);
            recycleFactory.Submit(view);

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Release(view));

            Assert.That(error.Message, Is.EqualTo("test credential failure"));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0].Message, Does.Contain("not in use"));
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
        }

        [Test]
        public void CallbackBoundaryReportsReleaseFailureWithoutFailingNewView()
        {
            TrackedView previous = viewFactory.Create<TrackedView>();
            TrackedView replacement = viewFactory.Create<TrackedView>();
            previous.FailEnd = true;

            Assert.DoesNotThrow(() => viewFactory.ReleaseAndReport(previous));

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0].Message, Is.EqualTo("test view cleanup failure"));
            Assert.That(previous.HasOwner, Is.False);
            Assert.That(replacement.IsEnded, Is.False);
            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(1));
        }

        [Test]
        public void LateRegistrationBeforeAndAfterFrameEndIsEndedImmediately()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            viewFactory.Release(view);

            var beforeFrameEnd = new TestResource();
            Assert.That(view.Track(beforeFrameEnd), Is.False);
            Assert.That(beforeFrameEnd.ReleaseCount, Is.EqualTo(1));

            recycleFactory.ProcessPendingRecycles();

            var afterFrameEnd = new TestResource();
            Assert.That(view.Track(afterFrameEnd), Is.False);
            Assert.That(afterFrameEnd.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public void LateCredentialReleaseFailureIsLoggedAfterOwnerIsCleared()
        {
            TrackedView view = viewFactory.Create<TrackedView>();
            Assert.That(viewFactory.Release(view), Is.True);
            Assert.That(view.HasOwner, Is.False);

            var late = new TestResource { Fail = true };
            Assert.That(view.Track(late), Is.False);
            Assert.That(late.ReleaseCount, Is.EqualTo(1));
            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0].Message, Is.EqualTo("test credential failure"));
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

            recycleFactory.ProcessPendingRecycles();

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

            recycleFactory.ProcessPendingRecycles();

            SelfReleasingView.ShouldRelease = false;
            SelfReleasingView view = viewFactory.Create<SelfReleasingView>();

            Assert.That(view.IsEnded, Is.False);
            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(1));
        }

        [Test]
        public void CreationInsideSelfReleaseBorrowsADifferentViewBeforeFrameEnd()
        {
            SelfReleasingView.Factory = viewFactory;
            SelfReleasingView.ShouldRelease = true;
            SelfReleasingView replacement = null;
            SelfReleasingView.AfterRelease = previous =>
            {
                SelfReleasingView.ShouldRelease = false;
                replacement = viewFactory.Create<SelfReleasingView>();
                Assert.That(replacement, Is.Not.SameAs(previous));
            };

            Assert.Throws<InvalidOperationException>(() => viewFactory.Create<SelfReleasingView>());
            Assert.That(ActiveViewCount(viewFactory), Is.EqualTo(1));
            Assert.That(replacement.IsEnded, Is.False);
            Assert.That(viewFactory.Release(replacement), Is.True);
        }

        // 仅测试友元可提前处理回收队列，模拟同一托管对象被立即复借的极端情况。
        [TestCase(false)]
        [TestCase(true)]
        public void CreateCannotReturnOrRollBackAReborrowedView(bool failAfterReborrow)
        {
            SelfReleasingView.Factory = viewFactory;
            SelfReleasingView.ShouldRelease = true;
            SelfReleasingView replacement = null;
            SelfReleasingView.AfterRelease = previous =>
            {
                SelfReleasingView.ShouldRelease = false;
                recycleFactory.ProcessPendingRecycles();
                replacement = viewFactory.Create<SelfReleasingView>();
                Assert.That(replacement, Is.SameAs(previous));
                if (failAfterReborrow)
                {
                    throw new ArgumentException("outer create failed");
                }
            };

            if (failAfterReborrow)
            {
                Assert.Throws<ArgumentException>(() => viewFactory.Create<SelfReleasingView>());
            }
            else
            {
                Assert.Throws<InvalidOperationException>(() => viewFactory.Create<SelfReleasingView>());
            }

            Assert.That(replacement.IsInUse, Is.True);
            Assert.That(viewFactory.Release(replacement), Is.True);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
        }

        [Test]
        public void LifecycleVersionSeparatesOldCallbacksFromReborrowedView()
        {
            TrackedView first = viewFactory.Create<TrackedView>();
            long oldVersion = first.LifecycleVersion;
            Assert.That(first.IsInUse, Is.True);

            viewFactory.Release(first);
            Assert.That(first.IsInUse, Is.False);
            recycleFactory.ProcessPendingRecycles();

            TrackedView second = viewFactory.Create<TrackedView>();

            Assert.That(second, Is.SameAs(first));
            Assert.That(second.IsInUse, Is.True);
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
            recycleFactory.ProcessPendingRecycles();

            TrackedView second = viewFactory.Create<TrackedView>();
            Assert.That(second, Is.SameAs(first));
            Assert.That(second.IsInUse, Is.True);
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

            var error = Assert.Throws<InvalidOperationException>(() => viewFactory.Close());

            Assert.That(error.Message, Is.EqualTo("test view cleanup failure"));
            Assert.That(first.IsEnded, Is.True);
            Assert.That(failing.IsEnded, Is.True);
            Assert.That(last.IsEnded, Is.True);
            Assert.That(ActiveViewCount(viewFactory), Is.Zero);
            Assert.That(reported, Is.Empty);

            Assert.DoesNotThrow(() => viewFactory.Close());
            Assert.Throws<InvalidOperationException>(() => viewFactory.Create<TrackedView>());
        }

        [Test]
        public void ViewFactoryDoesNotExposeTheSharedPool()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;
            foreach (Type type in new[] { typeof(ViewFactory), typeof(FactoryBase<ViewObject>) })
            {
                foreach (PropertyInfo property in type.GetProperties(flags))
                {
                    if (property.PropertyType == typeof(RecycleFactory))
                    {
                        Assert.That(property.GetGetMethod(true).IsFamily, Is.True);
                    }
                }

                foreach (FieldInfo field in type.GetFields(flags))
                {
                    if (field.FieldType == typeof(RecycleFactory))
                    {
                        Assert.That(field.IsPrivate, Is.True);
                    }
                }
            }
        }

        [Test]
        public void PrefabCredentialRemainsInUseUntilTheLastCallExits()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Type type = typeof(PrefabView).GetNestedType("PrefabResourceUsage", BindingFlags.NonPublic);
            MethodInfo borrow = typeof(ViewFactory).GetMethod("BorrowResource", flags).MakeGenericMethod(type);
            var usage = (IRecycle)borrow.Invoke(viewFactory, null);
            var view = viewFactory.Create<PrefabView>();
            type.GetMethod("BeginLoad", flags).Invoke(usage,
                new object[] { view, null, viewFactory, view.LifecycleVersion, null, null, null });
            Assert.That(usage.IsInUse, Is.True);
            ((IViewResource)usage).Release();
            Assert.That(usage.IsInUse, Is.True);
            type.GetMethod("EndUse", flags).Invoke(usage, null);
            Assert.That(usage.IsInUse, Is.False);
            recycleFactory.ProcessPendingRecycles();
            Assert.That(reported, Is.Empty);
            Assert.That(usage.IsInUse, Is.False);
        }

        [Test]
        public void CredentialsUseTheInjectedPoolEvenWhenReleasedAfterClose()
        {
            var localPool = new RecycleFactory();
            var localViews = new ViewFactory(localPool);
            try
            {
                var seed = localPool.Create<PooledResource>();
                localPool.Recycle(seed);
                localPool.ProcessPendingRecycles();
                PooledResource resource = localViews.BorrowResource<PooledResource>();
                Assert.That(resource, Is.SameAs(seed));
                Assert.That(resource.IsInUse, Is.True);
                localViews.Close();
                Assert.Throws<InvalidOperationException>(() => localViews.BorrowResource<PooledResource>());
                localViews.RecycleResource(resource);
                Assert.That(resource.IsInUse, Is.False);
                recycleFactory.ProcessPendingRecycles();
                Assert.That(resource.RecycleCount, Is.EqualTo(1));
                localPool.ProcessPendingRecycles();
                Assert.That(resource.RecycleCount, Is.EqualTo(2));
                Assert.That(localPool.Create<PooledResource>(), Is.SameAs(resource));
            }
            finally
            {
                localPool.Release();
            }
        }

        /// <summary>观察凭证由哪个回收工厂执行帧末处理。</summary>
        public sealed class PooledResource : Recyclable, IViewResource
        {
            public int RecycleCount { get; private set; }

            public void Release()
            {
            }

            protected override void OnRecycle()
            {
                RecycleCount++;
            }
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

            public bool HasOwner => Owner != null;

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

            protected internal override void OnRelease()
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

            protected internal override void OnRelease()
            {
                Ended++;
            }
        }

        /// <summary>在创建扩展中重入释放自身的 View 测试类型。</summary>
        public sealed class SelfReleasingView : ViewObject
        {
            public static ViewFactory Factory;
            public static bool ShouldRelease;
            public static Action<SelfReleasingView> AfterRelease;

            public static void Reset()
            {
                Factory = null;
                ShouldRelease = false;
                AfterRelease = null;
            }

            protected override void OnCreate()
            {
                if (ShouldRelease)
                {
                    Factory.Release(this);
                    AfterRelease?.Invoke(this);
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
