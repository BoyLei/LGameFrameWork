using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using AddressableResources;
using LGame.Game.Entities;
using LGame.Game.Views;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    /// <summary>验证会话层实体创建、退役和批量关闭；表现装配由 PlayMode 集成用例覆盖。</summary>
    public sealed class EntitySessionLifecycleTests
    {
        private RecycleFactory recycleFactory;
        private EntitySession session;

        [SetUp]
        public void SetUp()
        {
            SessionEntity.Reset();
            ExceptionService.Init();
            recycleFactory = RecycleFactory.Init();
            session = new EntitySession(new ResourceManager(), recycleFactory);
        }

        [TearDown]
        public void TearDown()
        {
            session?.Close();
            recycleFactory.Release();
            ExceptionService.Instance.Release();
            SessionEntity.Reset();
        }

        [Test]
        public void CreatesAndQueriesConcreteEntitiesWithPositiveAndNegativeIds()
        {
            SessionEntity server = session.Create<SessionEntity>(1001, new Vector3(1f, 2f, 3f));
            SessionEntity local = session.Create<SessionEntity>(-3, new Vector3(-1f, 0f, 1f));

            Assert.That(server.EntityId, Is.EqualTo(1001));
            Assert.That(local.EntityId, Is.EqualTo(-3));
            Assert.That(session.TryGet(1001, out SessionEntity found), Is.True);
            Assert.That(found, Is.SameAs(server));
            Assert.That(session.TryGet<SessionEntity>(-3, out _), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => session.Create<SessionEntity>(0, Vector3.zero));
            Assert.Throws<InvalidOperationException>(() => session.Create<SessionEntity>(1001, Vector3.zero));
        }

        [Test]
        public void TryReleaseRemovesEntityAndEndsItImmediately()
        {
            SessionEntity entity = session.Create<SessionEntity>(2001, Vector3.zero);

            Assert.That(session.TryRelease(2001), Is.True);
            Assert.That(session.TryGet(2001, out _), Is.False);
            Assert.That(entity.EntityId, Is.Zero);
            Assert.That(entity.EndCount, Is.EqualTo(1));
            Assert.That(session.TryRelease(2001), Is.False);
        }

        [Test]
        public void DuplicateViewRequestKeepsTheRegisteredViewAndReleaseKeepsTheEntity()
        {
            const long id = 2100;
            SessionEntity entity = session.Create<SessionEntity>(id, Vector3.zero);
            EntityView registered = AttachView(id, new ViewFactoryTests.TestResource());
            var factory = (EntityFactory)typeof(EntitySession).GetField("entities",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);

            Assert.Throws<InvalidOperationException>(() => session.RequestView(id));
            Assert.That(factory.FindView(id), Is.SameAs(registered));
            Assert.That(session.ReleaseView(id), Is.True);
            Assert.That(factory.FindView(id), Is.Null);
            Assert.That(session.TryGet(id, out SessionEntity active), Is.True);
            Assert.That(active, Is.SameAs(entity));
        }

        [Test]
        public void ReleaseViewWithoutAViewKeepsEntityActive()
        {
            SessionEntity entity = session.Create<SessionEntity>(2101, Vector3.zero);

            Assert.That(session.ReleaseView(2101), Is.False);
            Assert.That(session.TryGet(2101, out SessionEntity found), Is.True);
            Assert.That(found, Is.SameAs(entity));
            Assert.That(entity.EntityId, Is.Not.Zero);
        }

        [Test]
        public void OffscreenEntityDoesNotQueryAppearanceAndFailedResolutionCanRetry()
        {
            const long id = 2150;
            int reads = 0;
            string address = "before-entry";
            var resolver = new EntityViewAddressResolver(entityId =>
            {
                Assert.That(entityId, Is.EqualTo(id));
                reads++;
                return address;
            }, new EntityViewAddressCatalog(true, Array.Empty<string>()));
            var scoped = new EntitySession(new ResourceManager(), recycleFactory, resolver);
            try
            {
                Assert.Throws<InvalidOperationException>(() => scoped.RequestView(id));
                SessionEntity entity = scoped.Create<SessionEntity>(id, Vector3.zero);
                Assert.That(reads, Is.Zero);
                Assert.That(scoped.TryGetView(id, out _), Is.False);
                address = "on-entry";
                Assert.That(Assert.Throws<InvalidOperationException>(() => scoped.RequestView(id)).Message,
                    Does.Contain("on-entry"));
                address = "retry";
                Assert.That(Assert.Throws<InvalidOperationException>(() => scoped.RequestView(id)).Message,
                    Does.Contain("retry"));
                Assert.That(reads, Is.EqualTo(2));
                Assert.That(scoped.TryGet(id, out Entity active), Is.True);
                Assert.That(active, Is.SameAs(entity));
            }
            finally
            {
                scoped.Close();
            }
        }

        [Test]
        public void LogicalOnlySessionRejectsViewWithoutLosingEntity()
        {
            session.Create<SessionEntity>(2153, Vector3.zero);
            Assert.Throws<InvalidOperationException>(() => session.RequestView(2153));
            Assert.That(session.ReleaseView(2153), Is.False);
            Assert.That(session.TryGet(2153, out _), Is.True);
        }

        [Test]
        public void ReleaseViewKeepsEntityAndReusesCoordinatorForAnotherId()
        {
            const long first = 2151;
            const long second = 2152;
            session.Create<SessionEntity>(first, Vector3.zero);
            session.Create<SessionEntity>(second, Vector3.one);
            var resource = new ViewFactoryTests.TestResource();
            EntityView original = AttachView(first, resource);
            Assert.Throws<InvalidOperationException>(() => session.RequestView(first));

            Assert.That(session.ReleaseView(first), Is.True);
            Assert.That(session.ReleaseView(first), Is.False);
            Assert.That(session.TryGet(first, out _), Is.True);
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            recycleFactory.ProcessPendingRecycles();

            EntityView reused = AttachView(second, new ViewFactoryTests.TestResource());
            Assert.That(reused, Is.SameAs(original));
            Assert.That(session.TryRelease(first), Is.True);
            Assert.That(session.ReleaseView(second), Is.True);
        }

        [Test]
        public void MissingViewAddressThrowsBeforeCreatingViewAndKeepsEntity()
        {
            var catalog = new EntityViewAddressCatalog(true, Array.Empty<string>());
            var resolving = new EntitySession(
                new ResourceManager(), recycleFactory, new EntityViewAddressResolver(_ => "missing/view", catalog));
            try
            {
                SessionEntity entity = resolving.Create<SessionEntity>(2201, Vector3.one);

                Assert.Throws<InvalidOperationException>(() => resolving.RequestView(2201));
                Assert.That(resolving.ReleaseView(2201), Is.False);
                Assert.That(resolving.TryGet(2201, out Entity active), Is.True);
                Assert.That(active, Is.SameAs(entity));
                Assert.That(entity.EndCount, Is.Zero);
                Assert.That(resolving.TryGetView(2201, out _), Is.False);
                Assert.DoesNotThrow(() => resolving.Create<SessionEntity>(2202, Vector3.zero));
                Assert.That(resolving.TryRelease(2201), Is.True);
                Assert.That(entity.EndCount, Is.EqualTo(1));
            }
            finally
            {
                resolving.Close();
            }
        }

        [Test]
        public void CreateRollsBackWhenOnCreateClosesTheSession()
        {
            SessionEntity.CreateAction = session.Close;

            Assert.Throws<InvalidOperationException>(() => session.Create<SessionEntity>(6001, Vector3.zero));

            SessionEntity created = SessionEntity.LastCreated;
            Assert.That(created, Is.Not.Null);
            Assert.That(created.EntityId, Is.Zero);
            Assert.That(created.EndCount, Is.EqualTo(1));
            Assert.That(session.TryGet(6001, out _), Is.False);
        }

        [Test]
        public void CloseRetiresAllEntitiesAndIsIdempotent()
        {
            SessionEntity first = session.Create<SessionEntity>(3001, Vector3.zero);
            SessionEntity second = session.Create<SessionEntity>(3002, Vector3.one);
            SessionEntity third = session.Create<SessionEntity>(-4, Vector3.one * 2f);

            session.Close();

            Assert.That(first.EntityId, Is.Zero);
            Assert.That(second.EntityId, Is.Zero);
            Assert.That(third.EntityId, Is.Zero);
            Assert.That(first.EndCount, Is.EqualTo(1));
            Assert.That(second.EndCount, Is.EqualTo(1));
            Assert.That(third.EndCount, Is.EqualTo(1));
            Assert.That(session.TryGet(3001, out _), Is.False);
            Assert.That(session.TryGet(3002, out _), Is.False);
            Assert.That(session.TryGet(-4, out _), Is.False);

            Assert.DoesNotThrow(() => session.Close());
            Assert.Throws<InvalidOperationException>(() => session.Create<SessionEntity>(3003, Vector3.zero));
        }

        [Test]
        public void CloseContinuesAfterEntityCleanupFailure()
        {
            SessionEntity first = session.Create<SessionEntity>(4001, Vector3.zero);
            SessionEntity failing = session.Create<SessionEntity>(4002, Vector3.one);
            SessionEntity last = session.Create<SessionEntity>(4003, Vector3.one * 2f);
            failing.FailEnd = true;
            LogAssert.Expect(LogType.Exception, new Regex("test cleanup failure"));

            session.Close();

            Assert.That(first.EntityId, Is.Zero);
            Assert.That(failing.EntityId, Is.Zero);
            Assert.That(last.EntityId, Is.Zero);
            Assert.That(failing.EndCount, Is.EqualTo(1));
            Assert.That(session.TryGet(4001, out _), Is.False);
            Assert.That(session.TryGet(4002, out _), Is.False);
            Assert.That(session.TryGet(4003, out _), Is.False);
        }

        [Test]
        public void CloseReportsOriginalFailureOnceWithoutRewritingIt()
        {
            var reports = new List<Exception>();
            ExceptionService.Init(reports.Add);
            var failure = new InvalidOperationException("retirement failed");
            SessionEntity entity = session.Create<SessionEntity>(4010, Vector3.one);
            entity.EndAction = () => throw failure;

            session.Close();

            Assert.That(reports, Has.Count.EqualTo(1));
            Assert.That(reports[0], Is.SameAs(failure));
            Assert.That(failure.StackTrace, Does.Contain("OnRelease"));
            Assert.That(failure.Data, Is.Empty);
            Assert.That(entity.EntityId, Is.Zero);
            Assert.That(session.TryGet(4010, out _), Is.False);
        }

        [Test]
        public void TryReleaseQueuesEntityBeforeClosingViewButCannotReuseItUntilFrameEnd()
        {
            const long id = 8100;
            SessionEntity entity = session.Create<SessionEntity>(id, Vector3.one);
            SessionEntity replacement = null;
            var replacementResource = new ViewFactoryTests.TestResource();
            var resource = new ViewFactoryTests.TestResource
            {
                OnRelease = () =>
                {
                    Assert.That(entity.IsEnded, Is.True);
                    Assert.That(entity.IsInUse, Is.False);
                    Assert.That(entity.EntityId, Is.Zero);
                    replacement = session.Create<SessionEntity>(id, Vector3.zero);
                    AttachView(id, replacementResource);
                }
            };
            AttachView(id, resource);

            Assert.That(session.TryRelease(id), Is.True);
            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(replacement, Is.Not.SameAs(entity));
            Assert.That(session.TryGet(id, out Entity active), Is.True);
            Assert.That(active, Is.SameAs(replacement));
            Assert.That(replacementResource.ReleaseCount, Is.Zero);
            Assert.That(session.ReleaseView(id), Is.True);
            Assert.That(replacementResource.ReleaseCount, Is.EqualTo(1));

            recycleFactory.ProcessPendingRecycles();
            Assert.That(session.Create<SessionEntity>(id + 1, Vector3.one), Is.SameAs(entity));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TryReleaseKeepsFirstFailureAndStillClosesView(bool failEntity)
        {
            var reports = new List<Exception>();
            ExceptionService.Init(reports.Add);
            var entityError = new InvalidOperationException("test cleanup failure");
            var viewError = new InvalidOperationException("test related failure");
            const long id = 8101;
            SessionEntity entity = session.Create<SessionEntity>(id, Vector3.one);
            if (failEntity)
            {
                entity.EndAction = () => throw entityError;
            }

            var resource = new ViewFactoryTests.TestResource { OnRelease = () => throw viewError };
            AttachView(id, resource);

            var error = Assert.Throws<InvalidOperationException>(() => session.TryRelease(id));

            Assert.That(resource.ReleaseCount, Is.EqualTo(1));
            Assert.That(session.TryGet(id, out _), Is.False);
            Assert.That(entity.EndCount, Is.EqualTo(1));
            Assert.That(entity.IsInUse, Is.False);
            if (failEntity)
            {
                Assert.That(error, Is.SameAs(entityError));
                Assert.That(error.StackTrace, Does.Contain("OnRelease"));
                Assert.That(reports, Is.EqualTo(new[] { viewError }));
            }
            else
            {
                Assert.That(error, Is.SameAs(viewError));
                Assert.That(reports, Is.Empty);
            }

            recycleFactory.ProcessPendingRecycles();
            SessionEntity next = session.Create<SessionEntity>(id, Vector3.zero);
            Assert.That(ReferenceEquals(next, entity), Is.EqualTo(!failEntity));
        }

        // 只在测试内接入可控凭证。退役经过真实 EntitySession、EntityView 和 ViewFactory，不改生产入口。
        private EntityView AttachView(long id, IViewResource resource)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var views = (ViewFactory)typeof(EntitySession).GetField("views", flags).GetValue(session);
            var factory = (EntityFactory)typeof(EntitySession).GetField("entities", flags).GetValue(session);
            EntityView record = factory.GetOrCreateView(id, new ResourceManager(), views, null, out _);
            PrefabView view = views.Create<PrefabView>();
            Assert.That(views.TrackResource(view, view.LifecycleVersion, resource), Is.True);
            typeof(EntityView).GetField("current", flags).SetValue(record, view);
            return record;
        }

        [Test]
        public void CloseContinuesWhenEntityCleanupReentersClosedSession()
        {
            SessionEntity first = session.Create<SessionEntity>(5001, Vector3.zero);
            SessionEntity reentrant = session.Create<SessionEntity>(5002, Vector3.one);
            SessionEntity last = session.Create<SessionEntity>(5003, Vector3.one * 2f);
            reentrant.EndAction = () =>
            {
                Assert.That(
                    Assert.Throws<InvalidOperationException>(() => session.RequestView(5003)).Message,
                    Does.Contain("The entity session is closed"));
                session.Create<SessionEntity>(5004, Vector3.zero);
            };
            LogAssert.Expect(LogType.Exception, new Regex("The entity session is closed"));

            session.Close();

            Assert.That(first.EntityId, Is.Zero);
            Assert.That(reentrant.EntityId, Is.Zero);
            Assert.That(last.EntityId, Is.Zero);
            Assert.That(session.TryGet(5001, out _), Is.False);
            Assert.That(session.TryGet(5002, out _), Is.False);
            Assert.That(session.TryGet(5003, out _), Is.False);
            Assert.That(session.TryGet(5004, out _), Is.False);
        }

        /// <summary>可注入创建/结束动作并记录次数的会话实体测试类型。</summary>
        public sealed class SessionEntity : Entity
        {
            public static Action CreateAction;
            public static SessionEntity LastCreated;

            public int CreateCount { get; private set; }

            public int EndCount { get; private set; }

            public bool FailEnd { get; set; }

            public Action EndAction { get; set; }

            public static void Reset()
            {
                CreateAction = null;
                LastCreated = null;
            }

            protected override void OnCreate()
            {
                CreateCount++;
                LastCreated = this;
                Action action = CreateAction;
                if (action != null)
                {
                    action();
                }
            }

            protected override void OnRelease()
            {
                EndCount++;
                Action action = EndAction;
                if (action != null)
                {
                    action();
                }

                if (FailEnd)
                {
                    throw new InvalidOperationException("test cleanup failure");
                }
            }
        }
    }
}
