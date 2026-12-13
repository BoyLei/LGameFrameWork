using System;
using System.Collections.Generic;
using System.Reflection;
using LGame.Game.Entities;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;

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
        public void OnlyTheViewFactoryOffersParameterlessBusinessCreation()
        {
            Assert.That(typeof(IFactory<Entity>).IsAssignableFrom(typeof(EntityFactory)), Is.False);
            Assert.That(typeof(EntityFactory).GetMethod("Create", Type.EmptyTypes), Is.Null);
            Assert.That(typeof(IFactoryObject).GetMethod("ReleaseInFactory"), Is.Null);
            Assert.Throws<InvalidOperationException>(() => recycleFactory.Create<CountingEntity>());
            Assert.That(typeof(IFactory<Views.ViewObject>).IsAssignableFrom(typeof(Views.ViewFactory)), Is.True);
            Assert.That(typeof(IFactory<Views.ViewObject>).GetMethod("Create").GetParameters(), Is.Empty);

            foreach (Type type in new[] { typeof(EntityFactory), typeof(Views.ViewFactory) })
            {
                var borrow = type.BaseType.GetMethod("Borrow", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(borrow.IsFamily, Is.True);
                Assert.That(borrow.IsVirtual, Is.False);
                Assert.That(borrow.GetParameters(), Is.Empty);
                Assert.That(type.GetMethod("Release").DeclaringType, Is.EqualTo(type));
                Assert.That(type.BaseType.GetGenericTypeDefinition(), Is.EqualTo(typeof(FactoryBase<>)));
                var end = type.BaseType.GetMethod("ReleaseObject", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(end.GetParameters(), Has.Length.EqualTo(1));
            }
        }

        [Test]
        public void FailedCreationAndRollbackKeepSeparateErrorsAndQuarantineDirtyObject()
        {
            var reports = new List<Exception>();
            ExceptionService.Init(reports.Add);
            CountingEntity.FailCreate = true;
            CountingEntity.FailEnd = true;

            var original = Assert.Throws<InvalidOperationException>(
                () => entityFactory.Create<CountingEntity>(-7010, Vector3.one));

            CountingEntity dirty = CountingEntity.LastCreated;
            Assert.That(original.Message, Is.EqualTo("test create failure"));
            Assert.That(original.StackTrace, Does.Contain("OnCreate"));
            Assert.That(original.Data, Is.Empty);
            Assert.That(reports, Has.Count.EqualTo(1));
            Assert.That(reports[0].Message, Is.EqualTo("test cleanup failure"));
            Assert.That(reports[0].StackTrace, Does.Contain("OnRelease"));
            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(dirty.EntityId, Is.Zero);
            Assert.That(dirty.IsEnded, Is.True);
            Assert.That(dirty.IsInUse, Is.False);
            Assert.That(FailedReleases(recycleFactory).Peek(), Is.SameAs(dirty));

            CountingEntity.FailCreate = false;
            CountingEntity.FailEnd = false;
            recycleFactory.ProcessPendingRecycles();
            Assert.That(entityFactory.Create<CountingEntity>(-7010, Vector3.zero), Is.Not.SameAs(dirty));
        }

        [Test]
        public void TypedCreateAndReleaseRespectTheOwningFactoryEvenWhenIdsMatch()
        {
            CountingEntity first = entityFactory.Create<CountingEntity>(101, Vector3.one);
            var other = new EntityFactory(recycleFactory);
            CountingEntity sameId = other.Create<CountingEntity>(101, Vector3.zero);
            IFactoryObject item = first;
            Assert.That(item.IsEnded, Is.False);
            Assert.That(item.IsInUse, Is.True);
            Assert.That(first.EntityId, Is.EqualTo(101));
            Assert.That(first.Position, Is.EqualTo(Vector3.one));
            Assert.That(other.Release(first), Is.False);
            Assert.That(entityFactory.Release(sameId), Is.False);
            Assert.That(other.TryGet(101, out Entity active), Is.True);
            Assert.That(active, Is.SameAs(sameId));
            Assert.That(item.IsEnded, Is.False);

            Assert.That(entityFactory.Release(first), Is.True);
            Assert.That(first.EndObservedEnded, Is.True);
            Assert.That(first.EndObservedInUse, Is.True);
            Assert.That(first.EntityId, Is.Zero);
            Assert.That(item.IsEnded, Is.True);
            Assert.That(item.IsInUse, Is.False);
            Assert.That(entityFactory.Release(first), Is.False);
            Assert.That(first.EndCount, Is.EqualTo(1));

            recycleFactory.ProcessPendingRecycles();
            CountingEntity reused = entityFactory.Create<CountingEntity>(-101, Vector3.zero);
            Assert.That(reused, Is.SameAs(first));
            Assert.That(reused.CreateObservedEnded, Is.False);
            Assert.That(entityFactory.Release(reused), Is.True);
            Assert.That(other.Release(sameId), Is.True);
        }

        [Test]
        public void BusinessStateIsPubliclyReadOnlyAndNotPartOfOrdinaryPoolObjects()
        {
            Assert.That(typeof(IFactoryObject).GetProperty(nameof(IFactoryObject.IsEnded)).CanWrite, Is.False);
            Assert.That(typeof(Recyclable).GetProperty(nameof(IFactoryObject.IsEnded)), Is.Null);
            foreach (Type type in new[] { typeof(Entity), typeof(Views.ViewObject) })
            {
                var property = type.GetProperty(nameof(IFactoryObject.IsEnded));
                Assert.That(property.DeclaringType, Is.EqualTo(typeof(FactoryObject)));
                Assert.That(property.GetSetMethod(), Is.Null);
                Assert.That(property.GetSetMethod(true).IsAssembly, Is.True);
            }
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

            Assert.That(entityFactory.Release(local), Is.True);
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
        public void ReleaseRemovesEntityFromIndexImmediately()
        {
            CountingEntity entity = entityFactory.Create<CountingEntity>(2001, Vector3.zero);
            long entityId = entity.EntityId;

            Assert.That(entityFactory.Release(entity), Is.True);

            Assert.That(entityFactory.TryGet(entityId, out _), Is.False);
            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(entity.EntityId, Is.Zero);
            Assert.That(entity.IsInUse, Is.False);
        }

        [Test]
        public void ReleaseRunsBusinessCleanupImmediatelyAndOnlyOnce()
        {
            CountingEntity entity = entityFactory.Create<CountingEntity>(2101, Vector3.zero);

            Assert.That(entity.EndCount, Is.Zero);
            Assert.That(entityFactory.Release(entity), Is.True);
            Assert.That(entity.EndCount, Is.EqualTo(1));

            Assert.That(entityFactory.Release(entity), Is.False);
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
            Assert.That(entityFactory.Release(first), Is.True);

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
            Assert.That(entityFactory.Release(first), Is.True);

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

            Assert.That(entityFactory.Release(reused), Is.True);
            Assert.That(reused.EndCount, Is.EqualTo(2));
            Assert.That(reused.EntityId, Is.Zero);
        }

        [Test]
        public void ReusesEachConcreteTypeSeparatelyAcrossDerivationLevels()
        {
            ServerEntity server = entityFactory.Create<ServerEntity>(6001, Vector3.zero);
            ClientEntity client = entityFactory.Create<ClientEntity>(6002, Vector3.one);
            DeepClientEntity deep = entityFactory.Create<DeepClientEntity>(6003, Vector3.one * 2f);

            Assert.That(entityFactory.Release(server), Is.True);
            Assert.That(entityFactory.Release(client), Is.True);
            Assert.That(entityFactory.Release(deep), Is.True);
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
            Assert.That(CountingEntity.LastCreated.IsEnded, Is.True);
            Assert.That(CountingEntity.LastCreated.IsInUse, Is.False);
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

        [TestCase(false)]
        [TestCase(true)]
        public void CleanupFailureDoesNotReturnDirtyEntityToPool(bool submittedEarly)
        {
            CountingEntity dirty = entityFactory.Create<CountingEntity>(8001, Vector3.zero);
            CountingEntity.FailEnd = true;
            if (submittedEarly)
            {
                // 公共入口先拒绝；仅在测试中通过内部入口模拟队列污染，保留隔离检查。
                Assert.Throws<InvalidOperationException>(() => recycleFactory.Recycle(dirty));
                Assert.That(dirty.IsInUse, Is.True);
                recycleFactory.Submit(dirty);
            }

            var error = Assert.Throws<InvalidOperationException>(() => entityFactory.Release(dirty));

            Assert.That(error.Message, Is.EqualTo("test cleanup failure"));
            Assert.That(error.StackTrace, Does.Contain("OnRelease"));

            Assert.That(entityFactory.ActiveCount, Is.Zero);
            Assert.That(entityFactory.TryGet(8001, out _), Is.False);
            Assert.That(dirty.EntityId, Is.Zero);
            Assert.That(dirty.IsEnded, Is.True);
            Assert.That(dirty.IsInUse, Is.False);
            Assert.That(FailedReleases(recycleFactory).Peek(), Is.SameAs(dirty));
            Assert.That(dirty.EndCount, Is.EqualTo(1));
            Assert.That(dirty.Position, Is.EqualTo(Vector3.zero));
            Assert.Throws<InvalidOperationException>(() => recycleFactory.Recycle(dirty));

            recycleFactory.ProcessPendingRecycles();
            Assert.That(FailedReleases(recycleFactory), Is.Empty);
            Assert.That(dirty.EndCount, Is.EqualTo(1));

            CountingEntity.FailEnd = false;
            CountingEntity created = entityFactory.Create<CountingEntity>(8002, Vector3.one);

            Assert.That(created, Is.Not.SameAs(dirty));
            Assert.That(created.IsInUse, Is.True);
            Assert.That(created.EntityId, Is.Not.Zero);
        }

        [Test]
        public void CleanupFailureDuringFrameDrainStaysQuarantinedUntilNextBatch()
        {
            CountingEntity dirty = entityFactory.Create<CountingEntity>(8004, Vector3.zero);
            RecycleCallback trigger = recycleFactory.Create<RecycleCallback>();
            trigger.Callback = () =>
            {
                recycleFactory.Submit(dirty);
                CountingEntity.FailEnd = true;
                Assert.Throws<InvalidOperationException>(() => entityFactory.Release(dirty));
            };
            recycleFactory.Recycle(trigger);

            recycleFactory.ProcessPendingRecycles();
            Assert.That(FailedReleases(recycleFactory).Peek(), Is.SameAs(dirty));

            recycleFactory.ProcessPendingRecycles();
            Assert.That(FailedReleases(recycleFactory), Is.Empty);
            CountingEntity.FailEnd = false;
            Assert.That(entityFactory.Create<CountingEntity>(8005, Vector3.zero), Is.Not.SameAs(dirty));
        }

        public sealed class RecycleCallback : Recyclable
        {
            public Action Callback { get; set; }

            protected override void OnRecycle()
            {
                Action callback = Callback;
                Callback = null;
                callback();
            }
        }

        [Test]
        public void QuarantineBelongsToTheInjectedPoolAndIsClearedOnShutdown()
        {
            var local = new RecycleFactory();
            var factory = new EntityFactory(local);
            CountingEntity dirty = factory.Create<CountingEntity>(8003, Vector3.zero);
            CountingEntity.FailEnd = true;

            Assert.Throws<InvalidOperationException>(() => factory.Release(dirty));
            Assert.That(FailedReleases(local).Peek(), Is.SameAs(dirty));
            Assert.That(FailedReleases(recycleFactory), Is.Empty);

            local.Release();
            Assert.That(FailedReleases(local), Is.Empty);
            Assert.That(dirty.EndCount, Is.EqualTo(1));
        }

        // 仅在测试中观察隔离队列，不为业务公开提取异常对象的入口。
        private static Queue<FactoryObject> FailedReleases(RecycleFactory factory)
        {
            return (Queue<FactoryObject>)typeof(RecycleFactory)
                .GetField("failedReleases", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(factory);
        }

        [Test]
        public void EndSeesOriginalIdentityAfterIndexRemoval()
        {
            CountingEntity.Observer = entityFactory;
            CountingEntity entity = entityFactory.Create<CountingEntity>(
                9002, new Vector3(4f, 5f, 6f));

            Assert.That(entityFactory.Release(entity), Is.True);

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

            Assert.That(entityFactory.Release(deep), Is.True);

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

            public bool CreateObservedEnded { get; private set; }

            public bool EndObservedEnded { get; private set; }

            public bool EndObservedInUse { get; private set; }

            public long EndObservedId { get; private set; }

            public Vector3 EndObservedPosition { get; private set; }

            public bool EndObservedActive { get; private set; }

            protected override void OnCreate()
            {
                CreateObservedEnded = IsEnded;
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
                EndObservedEnded = IsEnded;
                EndObservedInUse = IsInUse;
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
