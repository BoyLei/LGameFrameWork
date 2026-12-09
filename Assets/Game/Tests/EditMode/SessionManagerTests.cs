using System;
using System.Collections.Generic;
using AddressableResources;
using LGame.Game.Entities;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;

namespace LGame.Game.Tests
{
    /// <summary>验证会话管理器的 scope 注册、跨会话查找和关闭隔离。</summary>
    public sealed class SessionManagerTests
    {
        private readonly List<Exception> reported = new List<Exception>();
        private RecycleFactory recycleFactory;
        private SessionManager manager;

        [SetUp]
        public void SetUp()
        {
            reported.Clear();
            recycleFactory = RecycleFactory.Init(reported.Add);
            manager = new SessionManager(new ResourceManager(), recycleFactory);
        }

        [TearDown]
        public void TearDown()
        {
            manager?.Close();
            recycleFactory.Release();
        }

        [Test]
        public void CreatesScopedSessionsAndRejectsDuplicateKeys()
        {
            AoiSession aoi = manager.CreateAoiSession(10);
            SceneContentSession scene = manager.CreateSceneContentSession("scene-A");

            Assert.That(aoi.InstanceId, Is.EqualTo(10));
            Assert.That(scene.SceneKey, Is.EqualTo("scene-A"));
            Assert.That(manager.TryGetAoiSession(10, out AoiSession foundAoi), Is.True);
            Assert.That(foundAoi, Is.SameAs(aoi));
            Assert.That(manager.TryGetSceneContentSession("scene-A", out SceneContentSession foundScene), Is.True);
            Assert.That(foundScene, Is.SameAs(scene));

            Assert.Throws<InvalidOperationException>(() => manager.CreateAoiSession(10));
            Assert.Throws<InvalidOperationException>(() => manager.CreateSceneContentSession("scene-A"));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.CreateAoiSession(0));
            Assert.Throws<ArgumentException>(() => manager.CreateSceneContentSession(" "));
        }

        [Test]
        public void FindsEntitiesAcrossSessionsByGlobalId()
        {
            AoiSession aoi = manager.CreateAoiSession(10);
            SceneContentSession scene = manager.CreateSceneContentSession("scene-A");
            AoiEntity aoiEntity = aoi.Create<AoiEntity>(11, Vector3.zero);
            SceneEntity sceneEntity = scene.Create<SceneEntity>(12, Vector3.zero);
            PlayerTestEntity playerEntity = manager.Player.Create<PlayerTestEntity>(13, Vector3.zero);

            Assert.That(manager.TryGetEntity(11, out Entity foundAoi), Is.True);
            Assert.That(foundAoi, Is.SameAs(aoiEntity));
            Assert.That(manager.TryGetEntity(12, out Entity foundScene), Is.True);
            Assert.That(foundScene, Is.SameAs(sceneEntity));
            Assert.That(manager.TryGetEntity(13, out Entity foundPlayer), Is.True);
            Assert.That(foundPlayer, Is.SameAs(playerEntity));
            Assert.That(manager.TryGetEntity(99, out _), Is.False);
        }

        [Test]
        public void ClosingSceneSessionKeepsPlayerAndAoiEntities()
        {
            AoiSession aoi = manager.CreateAoiSession(10);
            SceneContentSession scene = manager.CreateSceneContentSession("scene-A");
            aoi.Create<AoiEntity>(21, Vector3.zero);
            scene.Create<SceneEntity>(22, Vector3.zero);
            manager.Player.Create<PlayerTestEntity>(23, Vector3.zero);

            Assert.That(manager.CloseSceneContentSession("scene-A"), Is.True);
            Assert.That(manager.TryGetSceneContentSession("scene-A", out _), Is.False);
            Assert.That(manager.TryGetEntity(21, out _), Is.True);
            Assert.That(manager.TryGetEntity(23, out _), Is.True);
            Assert.That(manager.TryGetEntity(22, out _), Is.False);
            Assert.That(manager.CloseSceneContentSession("scene-A"), Is.False);
        }

        [Test]
        public void CloseEndsAllSessionsAndIsIdempotent()
        {
            AoiSession aoi = manager.CreateAoiSession(10);
            SceneContentSession scene = manager.CreateSceneContentSession("scene-A");
            aoi.Create<AoiEntity>(31, Vector3.zero);
            scene.Create<SceneEntity>(32, Vector3.zero);
            manager.Player.Create<PlayerTestEntity>(33, Vector3.zero);

            manager.Close();

            Assert.That(manager.TryGetEntity(31, out _), Is.False);
            Assert.That(manager.TryGetEntity(32, out _), Is.False);
            Assert.That(manager.TryGetEntity(33, out _), Is.False);
            Assert.DoesNotThrow(() => manager.Close());
            Assert.Throws<InvalidOperationException>(() => manager.CreateAoiSession(20));
            Assert.Throws<InvalidOperationException>(() => manager.CreateSceneContentSession("scene-B"));
        }

        /// <summary>玩家会话使用的具体实体测试类型。</summary>
        public sealed class PlayerTestEntity : Entity
        {
            protected override void OnEnd()
            {
            }
        }

        /// <summary>AOI 会话使用的具体实体测试类型。</summary>
        public sealed class AoiEntity : Entity
        {
            protected override void OnEnd()
            {
            }
        }

        /// <summary>场景内容会话使用的具体实体测试类型。</summary>
        public sealed class SceneEntity : Entity
        {
            protected override void OnEnd()
            {
            }
        }
    }
}
