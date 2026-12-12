using System;
using System.Text.RegularExpressions;
using LGame.Game.Entities;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    /// <summary>验证实体工厂按具体类型和外部 ID 创建、查询、退役和托管对象复用流程。</summary>
    public sealed class EntityFactoryTests
    {
        private RecycleFactory recycleFactory;
        private EntityFactory entityFactory;

        [SetUp]
        public void SetUp()
        {
            CountingEntity.FailCreate = false;
            CountingEntity.FailEnd = false;
            CountingEntity.Observer = null;
            CountingEntity.LastCreated = null;
            ExceptionService.Init();
            recycleFactory = RecycleFactory.Init();
            entityFactory = new EntityFactory(recycleFactory);
        }

        [TearDown]
        public void TearDown()
        {
            CountingEntity.FailCreate = false;
            CountingEntity.FailEnd = false;
            CountingEntity.Observer = null;
            CountingEntity.LastCreated = null;
            recycleFactory.Release();
            ExceptionService.Instance.Release();
        }

        [Test]
        public void CreatesEntitiesWithExplicitIdsAndKeepsServerAndClientIds()
        {
            ServerEntity server = entityFactory.Create<ServerEntity>(1001, new Vector3(1f, 2f, 3f));
            ClientEntity local = entityFactory.Create<ClientEntity>(-1, new Vector3(-4f, 5f, 6f));

            Assert.That(server.EntityId, Is.EqualTo(1001));
            Assert.That(local.EntityId, Is.EqualTo(-1));
            Assert.That(server.Position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(local.Position, Is.EqualTo(new Vector3(-4f, 5f, 6f)));
            Assert.That(entityFactory.ActiveCount, Is.EqualTo(2));

            Assert.That(entityFactory.TryGet(1001, out Entity found), Is.True);
            Assert.That(found, Is.SameAs(server));
            Assert.That(entityFactory.TryGet(-1, out found), Is.True);
            Assert.That(found, Is.SameAs(local));

            entityFactory.Retire(local);
            Assert.That(entityFactory.TryGet(-1, out _), Is.False);
            Assert.That(entityFactory.TryGet(1001, out _), Is.True);
            Assert.That(entityFactory.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void TryGetReturnsOnlyMatchingConcreteType()
        {
            ServerEntity server = entityFactory.Create<ServerEntity>(1101, Vector3.zero);

            Assert.That(entityFactory.TryGet<ServerEntity>(1101, out ServerEntity typed), Is.True);
            Assert.That(typed, Is.SameAs(server));
            Assert.That(entityFactory.TryGet<ClientEntity>(1101, out _), Is.False);
        }

        [Test]
        public void InitializesAndRegistersOnlyAfterSubclassCreate()
        {
            CountingEntity.Observer = entityFactory;

            CountingEntity entity = entityFactory.Create<CountingEntity>(1201, Vector3.one);

            Assert.That(entity.WasActiveDuringCreate, Is.False);
            Assert.That(entity.CreateCount, Is.EqualTo(1));
            Assert.That(entityFactory.TryGet(1201, out _), Is.True);
        }

        [Test]
        public void RetireRemovesEntityFromIndexImmediately()
        {
            CountingEntity entity = entityFactory.Create<CountingEntity>(2001, Vector3.zero);
            long entityId = entity.EntityId;

            entityFactory.Retire(entity);

            Assert.That(entityFactory.TryGet(entityId, out _), Is.False);
            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(entity.EntityId, Is.Zero);
            Assert.That(entity.IsInUse, Is.False);
        }

        [Test]
        public void RetirementRunsBusinessCleanupImmediatelyAndOnlyOnce()
        {
            CountingEntity entity = entityFactory.Create<CountingEntity>(2101, Vector3.zero);

            Assert.That(entity.EndCount, Is.Zero);
            entityFactory.Retire(entity);
            Assert.That(entity.EndCount, Is.EqualTo(1));

            Assert.Throws<InvalidOperationException>(() => entityFactory.Retire(entity));
            Assert.That(entity.EndCount, Is.EqualTo(1));

            recycleFactory.ProcessPendingRecycles();
            Assert.That(entity.EndCount, Is.EqualTo(1));
        }

        [Test]
        public void RejectsZeroIdWithoutRegisteringEntity()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => entityFactory.Create<CountingEntity>(0, Vector3.zero));

            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(entityFactory.TryGet(0, out _), Is.False);
        }

        [Test]
        public void RejectsDuplicateActiveIdWithoutChangingExistingEntity()
        {
            ServerEntity existing = entityFactory.Create<ServerEntity>(3001, new Vector3(1f, 2f, 3f));

            Assert.Throws<InvalidOperationException>(() => entityFactory.Create<ClientEntity>(3001, Vector3.one));

            Assert.That(entityFactory.ActiveCount, Is.EqualTo(1));
            Assert.That(entityFactory.TryGet(3001, out Entity found), Is.True);
            Assert.That(found, Is.SameAs(existing));
            Assert.That(found.Position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(found.IsInUse, Is.True);
        }

        [Test]
        public void RetiredEntityIsNotReusedBeforeFrameEnd()
        {
            CountingEntity first = entityFactory.Create<CountingEntity>(4001, Vector3.zero);
            entityFactory.Retire(first);

            CountingEntity second = entityFactory.Create<CountingEntity>(4002, Vector3.one);

            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(second.EntityId, Is.EqualTo(4002));
            Assert.That(second.Position, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void ReusesManagedObjectAfterFrameEndWithNewIdAndResetState()
        {
            CountingEntity first = entityFactory.Create<CountingEntity>(5001, new Vector3(7f, 8f, 9f));
            long retiredId = first.EntityId;
            entityFactory.Retire(first);

            recycleFactory.ProcessPendingRecycles();

            CountingEntity reused = entityFactory.Create<CountingEntity>(-2, new Vector3(-1f, -2f, -3f));

            Assert.That(reused, Is.SameAs(first));
            Assert.That(reused.EntityId, Is.EqualTo(-2));
            Assert.That(reused.EntityId, Is.Not.EqualTo(retiredId));
            Assert.That(reused.Position, Is.EqualTo(new Vector3(-1f, -2f, -3f)));
            Assert.That(reused.IsInUse, Is.True);
            Assert.That(reused.EntityId, Is.Not.Zero);
            Assert.That(reused.CreateCount, Is.EqualTo(2));
            Assert.That(entityFactory.TryGet(retiredId, out _), Is.False);
            Assert.That(entityFactory.TryGet(-2, out Entity found), Is.True);
            Assert.That(found, Is.SameAs(reused));

            entityFactory.Retire(reused);
            Assert.That(reused.EndCount, Is.EqualTo(2));
            Assert.That(reused.EntityId, Is.Zero);
        }

        [Test]
        public void ReusesEachConcreteTypeSeparatelyAcrossDerivationLevels()
        {
            ServerEntity server = entityFactory.Create<ServerEntity>(6001, Vector3.zero);
            ClientEntity client = entityFactory.Create<ClientEntity>(6002, Vector3.one);
            DeepClientEntity deep = entityFactory.Create<DeepClientEntity>(6003, Vector3.one * 2f);

            entityFactory.Retire(server);
            entityFactory.Retire(client);
            entityFactory.Retire(deep);
            recycleFactory.ProcessPendingRecycles();

            ServerEntity reusedServer = entityFactory.Create<ServerEntity>(6004, Vector3.zero);
            ClientEntity reusedClient = entityFactory.Create<ClientEntity>(6005, Vector3.zero);
            DeepClientEntity reusedDeep = entityFactory.Create<DeepClientEntity>(6006, Vector3.zero);

            Assert.That(reusedServer, Is.SameAs(server));
            Assert.That(reusedClient, Is.SameAs(client));
            Assert.That(reusedDeep, Is.SameAs(deep));
            Assert.That(reusedServer, Is.Not.SameAs(reusedClient));
            Assert.That(reusedDeep, Is.Not.SameAs(reusedClient));
            Assert.That(reusedDeep.CreateCount, Is.EqualTo(2));
            Assert.That(reusedDeep.DerivedCreateCount, Is.EqualTo(2));
        }

        [Test]
        public void CreationFailureLeavesNoActiveEntityAndReleasesBorrowedObject()
        {
            CountingEntity.FailCreate = true;

            Assert.Throws<InvalidOperationException>(() => entityFactory.Create<CountingEntity>(7001, Vector3.zero));
            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(entityFactory.TryGet(7001, out _), Is.False);
            Assert.That(CountingEntity.LastCreated, Is.Not.Null);
            Assert.That(CountingEntity.LastCreated.EndCount, Is.EqualTo(1));
            Assert.That(CountingEntity.LastCreated.EntityId, Is.Zero);

            recycleFactory.ProcessPendingRecycles();

            CountingEntity.FailCreate = false;
            CountingEntity created = entityFactory.Create<CountingEntity>(7002, Vector3.one);

            Assert.That(created.EntityId, Is.EqualTo(7002));
            Assert.That(created.EntityId, Is.Not.Zero);
            Assert.That(created.IsInUse, Is.True);
            Assert.That(entityFactory.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void FailedCreationDoesNotBlockReusingTheId()
        {
            CountingEntity.FailCreate = true;
            Assert.Throws<InvalidOperationException>(() => entityFactory.Create<CountingEntity>(7101, Vector3.zero));

            CountingEntity.FailCreate = false;
            CountingEntity created = entityFactory.Create<CountingEntity>(7101, Vector3.one);

            Assert.That(created.EntityId, Is.EqualTo(7101));
            Assert.That(entityFactory.TryGet(7101, out _), Is.True);
        }

        [Test]
        public void CleanupFailureDoesNotReturnDirtyEntityToPool()
        {
            CountingEntity dirty = entityFactory.Create<CountingEntity>(8001, Vector3.zero);
            CountingEntity.FailEnd = true;

            Assert.Throws<InvalidOperationException>(() => entityFactory.Retire(dirty));

            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(entityFactory.TryGet(8001, out _), Is.False);
            Assert.That(dirty.EntityId, Is.Zero);
            Assert.That(dirty.EndCount, Is.EqualTo(1));
            Assert.That(dirty.Position, Is.EqualTo(Vector3.zero));

            recycleFactory.ProcessPendingRecycles();

            CountingEntity.FailEnd = false;
            CountingEntity created = entityFactory.Create<CountingEntity>(8002, Vector3.one);

            Assert.That(created, Is.Not.SameAs(dirty));
            Assert.That(created.IsInUse, Is.True);
            Assert.That(created.EntityId, Is.Not.Zero);
        }

        [Test]
        public void EntityCleanupFailureStillReleasesViewAndKeepsFirstError()
        {
            CountingEntity entity = entityFactory.Create<CountingEntity>(8101, Vector3.one);
            CountingEntity.FailEnd = true;
            long removedId = 0;
            LogAssert.Expect(LogType.Exception, new Regex("test related failure"));

            var error = Assert.Throws<InvalidOperationException>(() => entityFactory.Retire(entity, id =>
            {
                removedId = id;
                throw new InvalidOperationException("test related failure");
            }));

            Assert.That(error.Message, Is.EqualTo("test cleanup failure"));
            Assert.That(removedId, Is.EqualTo(8101));
            Assert.That(entity.EntityId, Is.Zero);
            Assert.That(entity.Position, Is.EqualTo(Vector3.zero));
            Assert.That(entity.EndCount, Is.EqualTo(1));
            Assert.That(entityFactory.ActiveCount, Is.Zero);
        }

        [Test]
        public void RelatedFailureRethrowsOriginalAndDoesNotDiscardCleanEntity()
        {
            CountingEntity entity = entityFactory.Create<CountingEntity>(8102, Vector3.one);
            var failure = new InvalidOperationException("test related failure");

            var error = Assert.Throws<InvalidOperationException>(() =>
                entityFactory.Retire(entity, id => throw failure));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(entityFactory.TryGet(8102, out _), Is.False);
            recycleFactory.ProcessPendingRecycles();
            Assert.That(entityFactory.Create<CountingEntity>(8103, Vector3.zero), Is.SameAs(entity));
        }

        [Test]
        public void EndSeesOriginalIdentityAfterIndexRemoval()
        {
            CountingEntity.Observer = entityFactory;
            CountingEntity entity = entityFactory.Create<CountingEntity>(
                9002, new Vector3(4f, 5f, 6f));

            entityFactory.Retire(entity);

            Assert.That(entity.EndObservedId, Is.EqualTo(9002));
            Assert.That(entity.EndObservedPosition, Is.EqualTo(new Vector3(4f, 5f, 6f)));
            Assert.That(entity.EndObservedActive, Is.False);
            Assert.That(entity.EntityId, Is.Zero);
            Assert.That(entity.Position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void DerivedLevelsRunCreateAndEndHooksOnceEach()
        {
            DeepClientEntity deep = entityFactory.Create<DeepClientEntity>(9001, Vector3.zero);

            Assert.That(deep.CreateCount, Is.EqualTo(1));
            Assert.That(deep.DerivedCreateCount, Is.EqualTo(1));

            entityFactory.Retire(deep);

            Assert.That(deep.EndCount, Is.EqualTo(1));
            Assert.That(deep.DerivedEndCount, Is.EqualTo(1));
        }

        /// <summary>测试用实体，记录创建/结束次数、结束期间身份和可控失败状态。</summary>
        public class CountingEntity : Entity
        {
            public static bool FailCreate;
            public static bool FailEnd;
            public static EntityFactory Observer;
            public static CountingEntity LastCreated;

            public int CreateCount { get; private set; }

            public int EndCount { get; private set; }

            public bool WasActiveDuringCreate { get; private set; }

            public long EndObservedId { get; private set; }

            public Vector3 EndObservedPosition { get; private set; }

            public bool EndObservedActive { get; private set; }

            protected override void OnCreate()
            {
                if (Observer != null)
                {
                    WasActiveDuringCreate = Observer.TryGet(EntityId, out _);
                }

                CreateCount++;
                LastCreated = this;
                if (FailCreate)
                {
                    throw new InvalidOperationException("test create failure");
                }
            }

            protected internal override void OnRelease()
            {
                EndObservedId = EntityId;
                EndObservedPosition = Position;
                EndObservedActive = Observer != null && Observer.TryGet(EntityId, out _);
                EndCount++;
                if (FailEnd)
                {
                    throw new InvalidOperationException("test cleanup failure");
                }
            }
        }

        /// <summary>使用服务器正 ID 的具体实体测试类型。</summary>
        public sealed class ServerEntity : CountingEntity
        {
        }

        /// <summary>客户端本地负 ID 的具体实体测试类型，可继续派生。</summary>
        public class ClientEntity : CountingEntity
        {
        }

        /// <summary>验证多层派生复用和创建/结束钩子顺序的实体测试类型。</summary>
        public sealed class DeepClientEntity : ClientEntity
        {
            public int DerivedCreateCount { get; private set; }

            public int DerivedEndCount { get; private set; }

            protected override void OnCreate()
            {
                base.OnCreate();
                DerivedCreateCount++;
            }

            protected internal override void OnRelease()
            {
                DerivedEndCount++;
                base.OnRelease();
            }
        }
    }
}
