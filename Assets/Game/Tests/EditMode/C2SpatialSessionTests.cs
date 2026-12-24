using System;
using AddressableResources;
using LGame.Game.Entities;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using WorldSpatial.V1.Contracts;
using WorldSpatial.V1.Integration.StaticIngress;
using WorldSpatial.V1.Ports;
using WorldSpatial.V1.StaticIndex;

namespace LGame.Game.Tests
{
    /// <summary>以真实SessionManager与移植C2世界验证业务桥，而非替身世界。</summary>
    public sealed class C2SpatialSessionTests
    {
        private RecycleFactory recycleFactory;
        private SessionManager manager;

        [SetUp]
        public void SetUp()
        {
            ExceptionService.Init();
            recycleFactory = RecycleFactory.Init();
            manager = new SessionManager(new ResourceManager(), recycleFactory);
        }

        [TearDown]
        public void TearDown()
        {
            manager?.Close();
            recycleFactory.Release();
            ExceptionService.Instance.Release();
        }

        [Test]
        public void ExplicitSpatialSessionKeepsBusinessIdentityAndStagesRealRegistration()
        {
            manager.CreateAoiSession(9);
            Assert.That(manager.TryGetSpatialAoiSession(9, out _), Is.False);

            C2SpatialSession bridge = manager.CreateSpatialAoiSession(10, Settings());
            AoiSession business = bridge.BusinessSession;
            business.Create<FixtureEntity>(11, new Vector3(4, 0, 4));
            business.Create<FixtureEntity>(-11, new Vector3(12, 0, 4));
            Assert.That(bridge.TryRegisterEntity(11, Shape(), out EntityHandle positive), Is.True);
            Assert.That(bridge.TryRegisterEntity(-11, Shape(), out EntityHandle negative), Is.True);
            Assert.That(bridge.TryRegisterEntity(0, Shape(), out _), Is.False);
            Assert.That(bridge.TryFindEntity(11, out _), Is.False);
            bridge.Advance(1);
            Assert.That(bridge.TryFindEntity(11, out EntityHandle committed), Is.True);
            Assert.That(committed, Is.EqualTo(positive));
            Assert.That(bridge.TryFindEntity(-11, out committed), Is.True);
            Assert.That(committed, Is.EqualTo(negative));

            Assert.That(bridge.UnregisterEntity(positive), Is.EqualTo(WriteStatus.Queued));
            Assert.That(bridge.TryFindEntity(11, out committed), Is.True);
            Assert.That(committed, Is.EqualTo(positive));
            C2SpatialTickReceipt duplicate = bridge.Advance(1);
            Assert.That(duplicate.RetainedPending, Is.True);
            Assert.That(bridge.TryFindEntity(11, out committed), Is.True);
            Assert.That(committed, Is.EqualTo(positive));

            bridge.Advance(2);
            Assert.That(bridge.TryFindEntity(11, out _), Is.False);
            Assert.That(business.TryGet(11, out _), Is.True, "AOI注销不能杀死原业务实体");
            Assert.That(bridge.TryGetNotificationEntityId(positive, out long retired), Is.True);
            Assert.That(retired, Is.EqualTo(11));
            bridge.FinishDelivery();
            Assert.That(bridge.TryGetNotificationEntityId(positive, out _), Is.False);

            Assert.That(bridge.TryRegisterEntity(11, Shape(), out EntityHandle retry), Is.True);
            Assert.That(retry, Is.Not.EqualTo(positive));
            bridge.AbortPending();
            Assert.That(bridge.TryFindEntity(11, out _), Is.False);
            Assert.That(bridge.SetPosition(retry, Vector3.zero), Is.EqualTo(WriteStatus.InvalidHandle));
            Assert.That(bridge.TryRegisterEntity(11, Shape(), out EntityHandle replacement), Is.True);
            Assert.That(replacement, Is.Not.EqualTo(retry));
            bridge.Advance(3);
            Assert.That(bridge.TryFindEntity(11, out committed), Is.True);
            Assert.That(committed, Is.EqualTo(replacement));
            Assert.That(bridge.UnregisterEntity(positive), Is.EqualTo(WriteStatus.InvalidHandle));

            // C2 原契约：动态注册/注销均是真实写，可以发布空净事件的新版本。
            // 不能把该路径误写为必须Unchanged；真实观察者不得收到已净取消的句柄。
            IAoiWorld actualWorld = bridge.DynamicWorld;
            ObserverHandle earlierObserver = actualWorld.RegisterObserver(new ViewSpec(
                new ViewRect(0, 0, 16, 8), new ViewRect(-8, -8, 24, 16)));
            Assert.That(earlierObserver, Is.Not.EqualTo(default(ObserverHandle)));
            bridge.Advance(4);
            business.Create<FixtureEntity>(12, new Vector3(4, 0, 4));
            Assert.That(bridge.TryRegisterEntity(12, Shape(), out EntityHandle cancelled), Is.True);
            Assert.That(bridge.UnregisterEntity(cancelled), Is.EqualTo(WriteStatus.Queued));
            int cancelledNotices = 0;
            NetZoneBatch captureCancelled = (source, version, changes) =>
            {
                for (int i = 0; i < changes.Length; i++)
                {
                    if (changes[i].Entity == cancelled)
                    {
                        cancelledNotices++;
                    }
                }
            };
            long beforeCancelVersion = bridge.PublishedVersion;
            C2SpatialTickReceipt netCancel;
            actualWorld.Changed += captureCancelled;
            try
            {
                netCancel = bridge.Advance(5);
            }
            finally
            {
                actualWorld.Changed -= captureCancelled;
            }
            Assert.That(netCancel.Status, Is.EqualTo(TickStatus.Published));
            Assert.That(netCancel.PublishedVersion, Is.EqualTo(beforeCancelVersion + 1));
            Assert.That(netCancel.PublishedOrAdvanced, Is.True);
            Assert.That(netCancel.RetainedPending, Is.False);
            Assert.That(netCancel.NowTick, Is.EqualTo(5));
            Assert.That(netCancel.PendingCount, Is.Zero);
            Assert.That(cancelledNotices, Is.Zero);
            Assert.That(bridge.TryFindEntity(12, out _), Is.False);
            Assert.That(bridge.SetPosition(cancelled, Vector3.zero), Is.EqualTo(WriteStatus.InvalidHandle));

            // 真实静态导入->同批卸载抵消待载入包，不安装新SceneEpoch。
            // 此路径有已受理操作、前进clock、无新发布版本，可直接覆盖Unchanged消费候选。
            SceneContentSession cancelledScene = manager.CreateSpatialSceneContentSession(10, "cancelled");
            Assert.That(manager.ImportSpatialScene(cancelledScene, Package(3, 0, 4.0, Manifest(8))),
                Is.EqualTo(WriteStatus.Queued));
            Assert.That(bridge.UnloadScene("cancelled"), Is.EqualTo(WriteStatus.Queued));
            long beforeStaticCancelVersion = bridge.PublishedVersion;
            C2SpatialTickReceipt staticCancel = bridge.Advance(6);
            Assert.That(staticCancel.Status, Is.EqualTo(TickStatus.Unchanged));
            Assert.That(staticCancel.NowTick, Is.EqualTo(6));
            Assert.That(staticCancel.PublishedVersion, Is.EqualTo(beforeStaticCancelVersion));
            Assert.That(staticCancel.RetainedPending, Is.False);
            Assert.That(staticCancel.PendingCount, Is.Zero);
            Assert.That(bridge.TryFindStatic("cancelled", -5, out _), Is.False);

            business.Create<FixtureEntity>(13, new Vector3(4, 0, 4));
            business.Create<FixtureEntity>(14, new Vector3(4, 0, 4));
            // 首次注册只建立首版快照，不保证净通知。用已发布Visible的真实观察者移出视野。
            ObserverHandle observer = earlierObserver;
            Assert.That(actualWorld.GetState(observer, replacement), Is.EqualTo(Zone.Visible));
            bool capturedNext = false;
            bool queuedNext = false;
            bool abortMode = false;
            bool capturedAbort = false;
            bool queuedAbort = false;
            EntityHandle next = default;
            EntityHandle abortedNext = default;
            NetZoneBatch callback = (source, version, changes) =>
            {
                if (source != observer || changes.Length == 0)
                {
                    return;
                }
                if (!capturedNext)
                {
                    capturedNext = true;
                    queuedNext = bridge.TryRegisterEntity(13, Shape(), out next);
                }
                else if (abortMode && !capturedAbort)
                {
                    capturedAbort = true;
                    queuedAbort = bridge.TryRegisterEntity(14, Shape(), out abortedNext);
                    if (queuedAbort)
                    {
                        bridge.AbortPending();
                    }
                }
            };
            actualWorld.Changed += callback;
            try
            {
                Assert.That(actualWorld.UpdateObserver(observer, new ViewSpec(
                    new ViewRect(80, 80, 96, 96), new ViewRect(72, 72, 104, 104))), Is.EqualTo(WriteStatus.Queued));
                bridge.Advance(7);
                Assert.That(actualWorld.GetState(observer, replacement), Is.EqualTo(Zone.Hidden));
                Assert.That(capturedNext, Is.True, "已发布观察者真实Visible→Hidden回调必须命中");
                Assert.That(queuedNext, Is.True, "真实核心回调中B应受理当前活业务ID的新一批空间写");
                Assert.That(bridge.TryFindEntity(13, out _), Is.False,
                    "真实回调受理的新柄必须归下一批");
                Assert.That(bridge.PendingStagedCount, Is.GreaterThan(0));
                Assert.That(bridge.Advance(7).RetainedPending, Is.True);
                bridge.Advance(8);
                Assert.That(bridge.TryFindEntity(13, out EntityHandle afterNext), Is.True);
                Assert.That(afterNext, Is.EqualTo(next));

                abortMode = true;
                Assert.That(actualWorld.UpdateObserver(observer, new ViewSpec(
                    new ViewRect(0, 0, 16, 8), new ViewRect(-8, -8, 24, 16))), Is.EqualTo(WriteStatus.Queued));
                bridge.Advance(9);
                Assert.That(actualWorld.GetState(observer, replacement), Is.EqualTo(Zone.Visible));
                Assert.That(capturedAbort, Is.True, "已发布观察者真实Hidden→Visible回调必须命中");
                Assert.That(queuedAbort, Is.True, "真实回调下一批写受理后才允许撤下一批");
                Assert.That(bridge.TryFindEntity(14, out _), Is.False);
                Assert.That(bridge.SetPosition(abortedNext, Vector3.zero), Is.EqualTo(WriteStatus.InvalidHandle));
                Assert.That(bridge.TryFindEntity(13, out afterNext), Is.True,
                    "回调撤批不得丢失刚发布或之前提交的身份");
                Assert.That(afterNext, Is.EqualTo(next));
            }
            finally
            {
                actualWorld.Changed -= callback;
            }

            WorldSession previous = bridge.Owner;
            Assert.That(manager.CloseAoiSession(10), Is.True);
            Assert.That(bridge.IsClosed, Is.True);
            Assert.That(business.TryGet(11, out _), Is.False);
            C2SpatialSession newWorld = manager.CreateSpatialAoiSession(10, Settings());
            Assert.That(newWorld.Owner, Is.Not.EqualTo(previous));
            Assert.That(newWorld.SetPosition(replacement, Vector3.zero), Is.EqualTo(WriteStatus.InvalidHandle));
            Assert.That(manager.TryGetAoiSession(9, out _), Is.True);
        }

        [Test]
        public void TwoScenePackagesShareWorldObserverAndDynamicHandleAcrossLocalUnload()
        {
            C2SpatialSession bridge = manager.CreateSpatialAoiSession(10, Settings());
            bridge.BusinessSession.Create<FixtureEntity>(77, new Vector3(4, 0, 4));
            Assert.That(bridge.TryRegisterEntity(77, Shape(), out EntityHandle moving), Is.True);
            SceneContentSession left = manager.CreateSpatialSceneContentSession(10, "left");
            SceneContentSession right = manager.CreateSpatialSceneContentSession(10, "right");
            C2StaticScenePackage leftPackage = Package(1, 0, 4.0, Manifest(8));
            C2StaticScenePackage rightPackage = Package(2, 1, 12.0, Manifest(8));
            SceneContentSession unbound = manager.CreateSceneContentSession("legacy");
            Assert.That(manager.ImportSpatialScene(unbound, leftPackage), Is.EqualTo(WriteStatus.InvalidInput));

            C2StaticScenePackage wrongWidth = Package(1, 0, 4.0, Manifest(16));
            Assert.That(manager.ImportSpatialScene(left, wrongWidth), Is.Not.EqualTo(WriteStatus.Queued));
            Assert.That(manager.ImportSpatialScene(left, leftPackage, Manifest(16)), Is.EqualTo(WriteStatus.InvalidInput));
            Assert.That(manager.ImportSpatialScene(left, leftPackage), Is.EqualTo(WriteStatus.Queued));
            Assert.That(manager.ImportSpatialScene(right, rightPackage), Is.EqualTo(WriteStatus.Queued));
            Assert.That(bridge.TryFindStatic("left", -5, out _), Is.False);

            ObserverHandle observer = bridge.DynamicWorld.RegisterObserver(new ViewSpec(
                new ViewRect(0, 0, 16, 8), new ViewRect(-8, -8, 24, 16)));
            bridge.Advance(1);
            Assert.That(bridge.TryFindStatic("left", -5, out StaticKey oldLeft), Is.True);
            Assert.That(bridge.TryFindStatic("right", -5, out StaticKey oldRight), Is.True);
            Assert.That(oldLeft.Owner, Is.EqualTo(bridge.Owner));
            Assert.That(oldRight.Owner, Is.EqualTo(bridge.Owner));
            Assert.That(oldLeft, Is.Not.EqualTo(oldRight));
            var visible = new StaticKey[4];
            ReadCount read = bridge.StaticWorld.GetStaticVisible(observer, visible);
            Assert.That(read.Status, Is.EqualTo(ReadStatus.Complete));
            Assert.That(read.Version, Is.EqualTo(bridge.PublishedVersion));
            Assert.That(read.Written, Is.EqualTo(2));

            Assert.That(bridge.SetPosition(moving, new Vector3(12, 0, 4)), Is.EqualTo(WriteStatus.Queued));
            Assert.That(manager.CloseSceneContentSession("left"), Is.True);
            Assert.That(bridge.TryFindStatic("left", -5, out _), Is.True,
                "局部卸载尚未推进不得提前丢弃发布身份");
            bridge.Advance(2);
            Assert.That(bridge.TryFindStatic("left", -5, out _), Is.False);
            Assert.That(bridge.TryGetNotificationSceneKey(oldLeft, out string retiredScene), Is.True);
            Assert.That(retiredScene, Is.EqualTo("left"));
            Assert.That(bridge.TryFindStatic("right", -5, out StaticKey retained), Is.True);
            Assert.That(retained, Is.EqualTo(oldRight));
            Assert.That(bridge.TryFindEntity(77, out EntityHandle stillMoving), Is.True);
            Assert.That(stillMoving, Is.EqualTo(moving));
            bridge.FinishDelivery();

            // 同一个旧字符串不能让新普通业务会话继承旧 C2 场景实例。
            SceneContentSession legacyLeft = manager.CreateSceneContentSession("left");
            int pendingBeforeLegacy = bridge.PendingStagedCount;
            Assert.That(manager.ImportSpatialScene(legacyLeft, leftPackage), Is.EqualTo(WriteStatus.InvalidInput));
            Assert.That(manager.CloseSceneContentSession("left"), Is.True);
            Assert.That(bridge.PendingStagedCount, Is.EqualTo(pendingBeforeLegacy));

            left = manager.CreateSpatialSceneContentSession(10, "left");
            Assert.That(manager.ImportSpatialScene(left, leftPackage), Is.EqualTo(WriteStatus.Queued));
            bridge.Advance(3);
            Assert.That(bridge.TryFindStatic("left", -5, out StaticKey reloaded), Is.True);
            Assert.That(reloaded.Owner, Is.EqualTo(oldLeft.Owner));
            Assert.That(reloaded.SceneEpoch, Is.Not.EqualTo(oldLeft.SceneEpoch));
            Assert.That(bridge.StaticWorld.GetStaticState(observer, oldLeft), Is.EqualTo(Zone.NotFound));
        }

        [Test]
        public void EmptySceneUsesRealBulkReceiptAndDoesNotInventStaticIdentity()
        {
            C2SpatialSession bridge = manager.CreateSpatialAoiSession(10, Settings());
            SceneContentSession scene = manager.CreateSpatialSceneContentSession(10, "empty");
            var empty = new C2StaticScenePackage(0, Array.Empty<StaticEntity>(), Array.Empty<BakedCell[]>(),
                Array.Empty<Position[]>(), Array.Empty<int[]>(), Manifest(8));
            Assert.That(manager.ImportSpatialScene(scene, empty), Is.EqualTo(WriteStatus.Queued));
            bridge.Advance(1);
            Assert.That(bridge.TryFindStatic("empty", 0, out _), Is.False);
            Assert.That(manager.CloseSceneContentSession("empty"), Is.True);
            Assert.That(bridge.Advance(2).PublishedOrAdvanced, Is.True);
            Assert.That(bridge.UnloadScene("empty"), Is.EqualTo(WriteStatus.InvalidInput));
        }

        private static C2SpatialSettings Settings() => new C2SpatialSettings(8, .25, IndexLayer.Coarse,
            1000, 200, 64, 256, 64, 16, 2, 0, 200, 300, 500);

        private static ShapeConfig Shape() => new ShapeConfig(ShapeKind.Box, default,
            new Position(1, 1, 1), 0, 0);

        private static StaticBakeManifest Manifest(double width) => new StaticBakeManifest(1, width, 0, 0,
            StaticBakeAxisConvention.XzMetres, StaticOriginalGeometryConvention.WorldMeshOrExactAnalytic);

        // 只为真实Core导入验收提供明确的小型解析原形，不代表Project3D生产烘焙。
        private static C2StaticScenePackage Package(long sceneId, int cellX, double worldX, StaticBakeManifest manifest)
        {
            return new C2StaticScenePackage(sceneId,
                new[] { new StaticEntity(-5, new Position(worldX, 0, 4), Shape()) },
                new[] { new[] { new BakedCell(cellX, 0) } },
                new[] { Array.Empty<Position>() }, new[] { Array.Empty<int>() }, manifest);
        }

        /// <summary>使用既有实体工厂真实创建和归还的普通业务对象。</summary>
        public sealed class FixtureEntity : Entity
        {
            protected override void OnRelease() { }
        }
    }
}
