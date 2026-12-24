using System;
using System.Collections.Generic;
using System.Reflection;
using LGame.Game.Entities;
using LGame.Game.Views;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LGame.Game.Tests
{
    /// <summary>以实际 Unity Transform 和 Renderer 验证 FX 表现输入与挂接的边界。</summary>
    public sealed class FxPresentationBindingTests
    {
        private readonly List<GameObject> objects = new();

        [TearDown]
        public void ClearFixture()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                if (objects[i] != null)
                {
                    Object.DestroyImmediate(objects[i]);
                }
            }

            objects.Clear();
        }

        [Test]
        public void SwapRestoresSocketAndDoesNotTouchArtLocalTrs()
        {
            GameObject root = Create("Actor");
            var host = new FxSocketBindings(1, root.transform);
            GameObject modelA = CreateModel(root, "A", out Transform slotA);
            GameObject modelB = CreateModel(root, "B", out Transform slotB);
            host.SetModel(modelA, "a");
            GameObject mount = Create("Outer");
            Transform art = Create("Art", mount.transform).transform;
            art.SetLocalPositionAndRotation(new Vector3(2, 3, 4), Quaternion.Euler(0, 10, 20));
            art.localScale = new Vector3(2, 4, 5);
            Vector3 position = art.localPosition;
            Quaternion rotation = art.localRotation;
            Vector3 scale = art.localScale;
            int changes = 0;
            var placement = BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.Socket, socket: "Hand",
                offset: new Vector3(0.1f, 0.2f, 0.3f), localRotation: Quaternion.Euler(0, 25, 0));
            var binding = new FxPresentationBindings(placement, null, host);
            IDisposable lease = binding.Attach(mount.transform, _ => changes++);
            Assert.That(changes, Is.Zero);
            Assert.That(mount.transform.parent, Is.SameAs(slotA));
            Assert.That(mount.transform.localPosition, Is.EqualTo(placement.LocalOffset));
            Assert.That(Quaternion.Angle(mount.transform.localRotation, placement.LocalRotation), Is.LessThan(0.01f));

            host.SetModel(modelB, "b");
            Assert.That(mount.transform.parent, Is.SameAs(slotB));
            host.SetModel(modelA, "a");
            Assert.That(mount.transform.parent, Is.SameAs(slotA));
            Assert.That(changes, Is.EqualTo(2));
            Assert.That(art.localPosition, Is.EqualTo(position));
            Assert.That(Quaternion.Angle(art.localRotation, rotation), Is.LessThan(0.01f));
            Assert.That(art.localScale, Is.EqualTo(scale));
            lease.Dispose();
            lease.Dispose();
            host.SetModel(modelB, "b");
            Assert.That(mount.transform.parent, Is.Null);
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void RootTranslationSamplesOnceAndWorldDoesNotMigrate()
        {
            GameObject root = Create("Actor");
            GameObject modelA = CreateModel(root, "A", out Transform slotA);
            GameObject modelB = CreateModel(root, "B", out Transform slotB);
            slotA.localPosition = new Vector3(3, 0, 0);
            slotB.localPosition = new Vector3(50, 0, 0);
            var host = new FxSocketBindings(2, root.transform);
            host.SetModel(modelA, "a");
            GameObject worldRoot = Create("World");
            Transform translating = Create("Translating").transform;
            Transform fixedWorld = Create("FixedWorld").transform;
            var bound = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.RootTranslation,
                FxPresentationBindings.RotationMode.Fixed, socket: "Hand", offset: Vector3.right), worldRoot.transform, host);
            var independent = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.Fixed, world: new Vector3(7, 0, 0)), worldRoot.transform, host);
            using IDisposable first = bound.Attach(translating, _ => { });
            using IDisposable second = independent.Attach(fixedWorld, _ => { });

            slotA.localPosition = new Vector3(11, 0, 0);
            root.transform.position = new Vector3(2, 0, 0);
            host.SetModel(modelB, "b");
            Assert.That(translating.parent, Is.SameAs(root.transform));
            Assert.That(translating.position, Is.EqualTo(new Vector3(6, 0, 0)));
            Assert.That(bound.Read().UsesActivePose, Is.False);
            Assert.That(fixedWorld.parent, Is.SameAs(worldRoot.transform));
            Assert.That(fixedWorld.position, Is.EqualTo(new Vector3(7, 0, 0)));
        }

        [Test]
        public void ActiveAimUsesOtherSocketAndKeepsLastShownHeadingOnRemoval()
        {
            GameObject actor = Create("Actor");
            GameObject modelA = CreateModel(actor, "A", out Transform first);
            GameObject modelB = CreateModel(actor, "B", out Transform next);
            next.localPosition = new Vector3(2, 0, 0);
            var host = new FxSocketBindings(3, actor.transform);
            host.SetModel(modelA, "a");

            GameObject target = Create("Target");
            var aimSource = new FxSocketBindings(4, target.transform);
            GameObject aimModel = CreateModel(target, "Aim", out Transform aimSlot);
            aimSlot.localPosition = new Vector3(0, 0, 5);
            aimSource.SetModel(aimModel, "aim");
            var placement = BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.FaceCaster, socket: "Hand");
            var binding = new FxPresentationBindings(placement, null, host, aimTarget: aimSource, aimSocket: "Hand");
            Transform outer = Create("Outer").transform;
            using IDisposable lease = binding.Attach(outer, _ => { });
            Assert.That(binding.Read().WorldPosition, Is.EqualTo(first.position));

            host.SetModel(modelB, "b");
            FxBindingSnapshot state = binding.Read();
            Assert.That(state.UsesActivePose, Is.True);
            Assert.That(state.WorldPosition, Is.EqualTo(next.position));
            Assert.That(outer.parent, Is.SameAs(actor.transform));
            AssertDirection(state.WorldRotation, aimSlot.position - next.position);
            aimSlot.Rotate(0, 90, 0);
            Assert.That(Quaternion.Angle(state.WorldRotation, binding.Read().WorldRotation), Is.LessThan(0.01f));
            outer.SetPositionAndRotation(state.WorldPosition, state.WorldRotation);
            aimSource.Remove();
            next.localPosition = new Vector3(9, 0, 0);
            state = binding.Read();
            Assert.That(state.PoseState, Is.EqualTo(FxPoseState.AimTargetRemoved));
            Assert.That(state.WorldPosition, Is.EqualTo(next.position));
            Assert.That(Quaternion.Angle(state.WorldRotation, outer.rotation), Is.LessThan(0.01f));
        }

        [Test]
        public void PendingModelAndMissingAimAreDistinctAndExplicitMissingSocketFallsBack()
        {
            GameObject actor = Create("Actor");
            var host = new FxSocketBindings(5, actor.transform);
            var noAim = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.FaceCaster), null);
            Assert.That(noAim.Read().PoseState, Is.EqualTo(FxPoseState.MissingAimTarget));

            var socket = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.Socket, socket: "Missing"), null, host);
            Assert.That(socket.Read().PoseState, Is.EqualTo(FxPoseState.WaitingForModel));
            Transform outer = Create("Outer").transform;
            using IDisposable lease = socket.Attach(outer, _ => { });
            Assert.That(outer.parent, Is.Null);
            GameObject model = CreateModel(actor, "Model", out _);
            int warnings = 0;
            Application.LogCallback collect = (line, _, logType) =>
            {
                if (logType == LogType.Warning && line.Contains("model 'missing' has no socket 'Missing'"))
                {
                    warnings++;
                }
            };
            Application.logMessageReceived += collect;
            try
            {
                host.SetModel(model, "missing");
                host.SetBodyScale(new Vector3(2, 2, 2));
                socket.Read();
                Assert.That(outer.parent, Is.SameAs(model.transform));
                Assert.That(warnings, Is.EqualTo(1));

                var translationOnly = new FxPresentationBindings(BuildPlacement(
                    FxPresentationBindings.PositionMode.RootTranslation, FxPresentationBindings.RotationMode.Fixed,
                    socket: "Missing"), null, host);
                Transform translationAnchor = Create("TranslationOnly").transform;
                using IDisposable translationLease = translationOnly.Attach(translationAnchor, _ => { });
                Assert.That(translationAnchor.parent, Is.SameAs(actor.transform));
                Quaternion originalTranslationRotation = translationAnchor.rotation;
                model.transform.rotation = Quaternion.Euler(0f, 75f, 0f);
                Assert.That(Quaternion.Angle(outer.rotation, model.transform.rotation), Is.LessThan(0.01f));
                Assert.That(Quaternion.Angle(translationAnchor.rotation, originalTranslationRotation), Is.LessThan(0.01f));
                Assert.That(warnings, Is.EqualTo(2));
            }
            finally
            {
                Application.logMessageReceived -= collect;
            }
        }

        [Test]
        public void AoiControlsOnlyTrackedModelRenderersAndSourcesKeepTheirOwnGate()
        {
            GameObject actor = Create("Actor");
            var group = new AoiVisibilityGroup();
            Renderer authoredRenderer = Create("Static", actor.transform).AddComponent<MeshRenderer>();
            authoredRenderer.enabled = false;
            Renderer actorRenderer = actor.AddComponent<MeshRenderer>();
            group.RegisterModel(actor);
            Renderer effectRenderer = Create("RuntimeFx", actor.transform).AddComponent<MeshRenderer>();
            var sockets = new FxSocketBindings(6, actor.transform);
            var source = new FxVisibilitySource();
            var audience = new FxAudienceSource();
            audience.SetIdentities(viewerId: 10, ownerId: 10);
            var mobile = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.RootTranslation,
                FxPresentationBindings.RotationMode.Fixed), null, sockets, group);
            var world = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.Fixed), null, sockets, group, visibilitySource: source,
                revealWhenHiddenSourceDies: true, audienceSource: audience,
                audience: FxPresentationBindings.Audience.CasterOrOwner, casterId: 10);
            using IDisposable scope = world.Attach(Create("World").transform, _ => { });
            source.SetState(true, false);
            group.SetVisible(false);
            Assert.That(mobile.Read().IsAoiVisible, Is.False);
            Assert.That(world.Read().IsAoiVisible, Is.True);
            Assert.That(world.Read().IsSourceVisible, Is.False);
            Assert.That(actorRenderer.enabled, Is.False);
            Assert.That(actor.activeSelf, Is.True);
            Assert.That(effectRenderer.enabled, Is.True);

            source.SetState(true, true);
            Assert.That(world.Read().IsSourceVisible, Is.True);
            source.SetState(true, false);
            Assert.That(world.Read().IsSourceVisible, Is.False);
            source.Remove();
            Assert.That(world.Read().IsSourceVisible, Is.False);
            audience.SetIdentities(viewerId: 10, ownerId: 11);
            Assert.That(world.IsAudienceAllowedAtPlay, Is.True);
            audience.SetIdentities(viewerId: 11, ownerId: 12);
            Assert.That(world.IsAudienceAllowedAtPlay, Is.False);
            audience.SetIdentities(viewerId: 12, ownerId: 12);
            Assert.That(world.IsAudienceAllowedAtPlay, Is.True);

            group.SetModelVisible(false);
            group.SetVisible(true);
            Assert.That(actorRenderer.enabled, Is.False);
            group.SetModelVisible(true);
            Assert.That(actorRenderer.enabled, Is.True);
            Assert.That(authoredRenderer.enabled, Is.False);
        }

        [Test]
        public void ExplicitAudienceSelectionSeparatesAllBuilderOwnerAndMissingIds()
        {
            Assert.That(new FxAudienceSelection(FxWorldAudience.Everyone, null).Matches, Is.True);
            Assert.That(new FxAudienceSelection(FxWorldAudience.Caster, 10, builderId: 10).Matches, Is.True);
            Assert.That(new FxAudienceSelection(FxWorldAudience.Caster, 10, ownerId: 10).Matches, Is.False);
            Assert.That(new FxAudienceSelection(FxWorldAudience.Owner, 10, ownerId: 10).Matches, Is.True);
            Assert.That(new FxAudienceSelection(FxWorldAudience.Owner, 10, builderId: 10).Matches, Is.False);
            Assert.That(new FxAudienceSelection(FxWorldAudience.CasterOrOwner, 10, builderId: 10).Matches, Is.True);
            Assert.That(new FxAudienceSelection(FxWorldAudience.CasterOrOwner, 10, ownerId: 10).Matches, Is.True);
            Assert.That(new FxAudienceSelection(FxWorldAudience.CasterOrOwner, null, builderId: 10, ownerId: 10).Matches, Is.False);
            Assert.That(new FxAudienceSelection(FxWorldAudience.CasterOrOwner, 10).Matches, Is.False);
        }

        [Test]
        public void CameraFirstPoseAndBodyModesReturnOnlyOneCombinedMultiplier()
        {
            GameObject actor = Create("Actor");
            var host = new FxSocketBindings(7, actor.transform);
            host.SetBodyScale(new Vector3(2, 2, 2));
            Transform camera = Create("Camera").transform;
            camera.position = new Vector3(3, 0, 0);
            var snapshot = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.FaceCamera, scale: FxPresentationBindings.BodyScaleMode.Snapshot,
                multiplier: new Vector3(1, 2, 3)), null, host, camera: camera);
            var continuous = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.Fixed, scale: FxPresentationBindings.BodyScaleMode.Continuous,
                multiplier: new Vector3(1, 2, 3)), null, host);
            AssertDirection(snapshot.Read().WorldRotation, camera.position);
            using IDisposable attachment = snapshot.Attach(Create("Outer").transform, _ => { });
            host.SetBodyScale(new Vector3(3, 4, 5));
            Assert.That(snapshot.Read().BodyScale, Is.EqualTo(new Vector3(2, 4, 6)));
            Assert.That(continuous.Read().BodyScale, Is.EqualTo(new Vector3(3, 8, 15)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SnapshotBodyScaleLocksAtFirstValidMountEvenWhenTheSourceIsHidden(bool modelReadyBeforeDelivery)
        {
            GameObject actor = Create("Actor");
            var host = new FxSocketBindings(7, actor.transform);
            var source = new FxVisibilitySource();
            source.SetState(true, false);
            GameObject first = CreateModel(actor, "First", out Transform firstSlot);
            GameObject replacement = CreateModel(actor, "Replacement", out Transform replacementSlot);
            var binding = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.Socket, socket: "Hand",
                scale: FxPresentationBindings.BodyScaleMode.Snapshot), null, host, visibilitySource: source);
            Assert.That(binding.Read().BodyScale, Is.EqualTo(Vector3.one));

            if (modelReadyBeforeDelivery)
            {
                host.SetModel(first, "first");
                // 预读已就绪的槽位也不能抢在资源交付前锁体型。
                Assert.That(binding.Read().PoseState, Is.EqualTo(FxPoseState.Ready));
            }

            Vector3 firstScale = new Vector3(2f, 3f, 4f);
            host.SetBodyScale(firstScale);
            Transform outer = Create("Outer").transform;
            FxBindingSnapshot notified = default;
            using IDisposable attachment = binding.Attach(outer, state => notified = state);
            if (!modelReadyBeforeDelivery)
            {
                Assert.That(binding.Read().PoseState, Is.EqualTo(FxPoseState.WaitingForModel));
                firstScale = new Vector3(3f, 4f, 5f);
                host.SetBodyScale(firstScale);
                host.SetModel(first, "first");
                Assert.That(notified.BodyScale, Is.EqualTo(firstScale));
            }

            Assert.That(outer.parent, Is.SameAs(firstSlot));
            Assert.That(binding.Read().IsSourceVisible, Is.False);
            Assert.That(binding.Read().BodyScale, Is.EqualTo(firstScale));
            host.SetBodyScale(Vector3.one * 8f);
            host.SetModel(replacement, "replacement");
            source.SetState(false, false);
            Assert.That(outer.parent, Is.SameAs(replacementSlot));
            Assert.That(notified.IsSourceVisible, Is.True);
            Assert.That(notified.BodyScale, Is.EqualTo(firstScale));
        }

        [Test]
        public void ExistingAimTargetWaitsForItsPendingModelThenFallsBackToItsRoot()
        {
            GameObject target = Create("Target");
            target.transform.position = Vector3.forward * 5;
            var aim = new FxSocketBindings(8, target.transform);
            var binding = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.FaceCaster), null, aimTarget: aim, aimSocket: "Missing");
            FxBindingSnapshot lastSignal = default;
            int notifications = 0;
            using IDisposable lease = binding.Attach(Create("Outer").transform, snapshot =>
            {
                lastSignal = snapshot;
                notifications++;
            });
            Assert.That(binding.Read().PoseState, Is.EqualTo(FxPoseState.WaitingForModel));
            Assert.That(notifications, Is.Zero);

            int warnings = 0;
            Application.LogCallback collect = (line, _, logType) =>
            {
                if (logType == LogType.Warning && line.Contains("has no aim socket 'Missing'; aiming at root"))
                {
                    warnings++;
                }
            };
            Application.logMessageReceived += collect;
            try
            {
                aim.SetModel(CreateModel(target, "Switched", out _), "target");
                Assert.That(lastSignal.PoseState, Is.EqualTo(FxPoseState.Ready));
                AssertDirection(lastSignal.WorldRotation, target.transform.position);
                Assert.That(notifications, Is.EqualTo(2));
                Assert.That(warnings, Is.EqualTo(1));
            }
            finally
            {
                Application.logMessageReceived -= collect;
            }
        }

        [Test]
        public void FirstReadyChecksCurrentPlaybackBeforeMovingThePendingAnchor()
        {
            GameObject actor = Create("Awaiting host");
            Transform staging = Create("Staging").transform;
            Transform outer = Create("Outer", staging).transform;
            var host = new FxSocketBindings(19, actor.transform);
            var binding = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.Socket, socket: "Hand"), null, host);
            IDisposable registration = null;
            var signals = new System.Collections.Generic.List<FxPoseState>();
            registration = binding.Attach(outer, snapshot =>
            {
                signals.Add(snapshot.PoseState);
                if (snapshot.PoseState == FxPoseState.WaitingForModel)
                {
                    Assert.That(outer.parent, Is.SameAs(staging));
                    // 模拟播放器时钟预检发现已到期，同步注销绑定。
                    registration.Dispose();
                }
            });

            Assert.That(outer.parent, Is.SameAs(staging));
            host.SetModel(CreateModel(actor, "Delivered", out _), "delivered");
            Assert.That(signals, Is.EqualTo(new[] { FxPoseState.WaitingForModel }));
            Assert.That(outer.parent, Is.Null, "Disposed outer anchor must not reach the newly ready slot.");
        }

        [Test]
        public void RealHostRemovalUnparentsBeforeRecyclingWithoutTakingPlaybackOwnership()
        {
            GameObject actor = Create("Retiring actor");
            GameObject model = CreateModel(actor, "old model", out Transform slot);
            slot.localPosition = Vector3.right;
            GameObject worldRoot = Create("Shared world FX");
            var host = new FxSocketBindings(18, actor.transform);
            host.SetModel(model, "old");
            var mounted = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.Socket, socket: "Hand"), worldRoot.transform, host);
            var world = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.World,
                FxPresentationBindings.RotationMode.Fixed, world: Vector3.forward), worldRoot.transform, host);
            Transform anchor = Create("mounted outer").transform;
            Transform worldAnchor = Create("world outer").transform;
            FxPoseState lastState = FxPoseState.Ready;
            using IDisposable mountedLink = mounted.Attach(anchor, snapshot => lastState = snapshot.PoseState);
            using IDisposable worldLink = world.Attach(worldAnchor, _ => { });
            Vector3 before = anchor.position;
            Assert.That(anchor.parent, Is.SameAs(slot));

            host.Remove();
            model.SetActive(false);

            Assert.That(anchor.parent, Is.SameAs(worldRoot.transform));
            Assert.That(anchor.position, Is.EqualTo(before));
            Assert.That(anchor.gameObject.activeInHierarchy, Is.True);
            Assert.That(lastState, Is.EqualTo(FxPoseState.NotReady));
            Assert.That(worldAnchor.parent, Is.SameAs(worldRoot.transform));
            Assert.That(worldAnchor.position, Is.EqualTo(Vector3.forward));
            Assert.That(world.Read().PoseState, Is.EqualTo(FxPoseState.Ready));
        }

        [Test]
        public void StandbyRendererGateCanKeepOuterAnchorActiveAcrossSwap()
        {
            GameObject actor = Create("Actor");
            var group = new AoiVisibilityGroup();
            var sockets = new FxSocketBindings(9, actor.transform);
            GameObject first = CreateModel(actor, "First", out _);
            GameObject standby = CreateModel(actor, "Standby", out Transform standbySlot);
            Renderer firstRenderer = first.AddComponent<MeshRenderer>();
            Renderer standbyRenderer = standby.AddComponent<MeshRenderer>();
            standby.SetActive(false);
            group.RegisterModel(first);
            group.RegisterModel(standby, isAllowed: false);
            sockets.SetModel(first, "first");
            var binding = new FxPresentationBindings(BuildPlacement(FxPresentationBindings.PositionMode.Socket,
                FxPresentationBindings.RotationMode.Socket, socket: "Hand"), null, sockets);
            Transform outer = Create("Outer").transform;
            using IDisposable lease = binding.Attach(outer, _ => { });
            Assert.That(outer.gameObject.activeInHierarchy, Is.True);

            // 模拟正确的集成顺序；不冒充已经在既有 EntityView 上执行。
            standby.SetActive(true);
            Assert.That(standbyRenderer.enabled, Is.False);
            Assert.That(firstRenderer.enabled, Is.True);
            sockets.SetModel(standby, "standby");
            Assert.That(outer.parent, Is.SameAs(standbySlot));
            Assert.That(outer.gameObject.activeInHierarchy, Is.True);
            group.SetModelAllowed(first, false);
            first.SetActive(false);
            group.SetModelAllowed(standby, true);
            Assert.That(standbyRenderer.enabled, Is.True);
            Assert.That(outer.gameObject.activeInHierarchy, Is.True);
        }

        private GameObject Create(string name, Transform parent = null)
        {
            var result = new GameObject(name);
            objects.Add(result);
            if (parent != null)
            {
                result.transform.SetParent(parent, false);
            }

            return result;
        }

        private GameObject CreateModel(GameObject host, string name, out Transform slot)
        {
            GameObject model = Create(name, host.transform);
            slot = Create("Hand", model.transform).transform;
            var map = model.AddComponent<ViewSocketMap>();
            FieldInfo field = typeof(ViewSocketMap).GetField("sockets", BindingFlags.Instance | BindingFlags.NonPublic);
            Type entryType = field.FieldType.GetElementType();
            Array entries = Array.CreateInstance(entryType, 1);
            object entry = Activator.CreateInstance(entryType);
            entryType.GetField("id").SetValue(entry, "Hand");
            entryType.GetField("target").SetValue(entry, slot);
            entries.SetValue(entry, 0);
            field.SetValue(map, entries);
            return model;
        }

        private static FxPresentationBindings.Placement BuildPlacement(FxPresentationBindings.PositionMode position,
            FxPresentationBindings.RotationMode rotation, string socket = null, Vector3 world = default,
            Vector3 offset = default, Quaternion? localRotation = null,
            FxPresentationBindings.BodyScaleMode scale = FxPresentationBindings.BodyScaleMode.None, Vector3? multiplier = null)
        {
            return new FxPresentationBindings.Placement(position, rotation, socket, world, Quaternion.identity, offset,
                localRotation ?? Quaternion.identity, scale, multiplier ?? Vector3.one);
        }

        private static void AssertDirection(Quaternion rotation, Vector3 target)
        {
            Assert.That(Vector3.Angle(rotation * Vector3.forward, target), Is.LessThan(0.01f));
        }
    }
}
