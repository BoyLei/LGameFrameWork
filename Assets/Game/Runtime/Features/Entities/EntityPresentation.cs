using System;
using System.Collections.Generic;
using LGame.Game.Views;
using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>一次显形的挂接对象。它持有武器借用，但不持有 FX 记录。</summary>
    public sealed class EntityPresentation
    {
        private readonly long entityId;
        private readonly Vector3 initialPosition;
        private PrefabView weapon;
        private string weaponSocketId;
        private GameObject modelRoot;
        private string modelAddress;
        private readonly HashSet<FxHandle> ownedEffectHandles = new();
        private Transform translationRoot;
        private FxSocketBindings sockets;

        internal EntityPresentation(long entityId, Vector3 initialPosition, PrefabView currentModel, FxPlayer fx)
        {
            this.entityId = entityId;
            this.initialPosition = initialPosition;
            modelRoot = currentModel?.InstanceRoot;
            modelAddress = currentModel?.CurrentAddress;
            Fx = fx;
            if (modelRoot != null)
            {
                Aoi.RegisterModel(modelRoot);
                EnsureSocketBindings(modelRoot);
                modelRoot.transform.SetParent(translationRoot, true);
                sockets.SetModel(modelRoot, modelAddress);
            }
        }

        internal FxPlayer Fx { get; }
        internal bool IsClosed { get; private set; }

        internal AoiVisibilityGroup Aoi { get; } = new AoiVisibilityGroup();
        internal FxVisibilitySource Visibility { get; } = new FxVisibilitySource();

        internal void StageModel(GameObject root)
        {
            Aoi.RegisterModel(root, isAllowed: false);
            Aoi.SetModelAllowed(root, false);
            EnsureSocketBindings(root);
            translationRoot.position = root.transform.position;
            root.transform.SetParent(translationRoot, true);
        }

        internal void PublishModel(GameObject root, bool publish)
        {
            if (root != null)
            {
                Aoi.SetModelAllowed(root, publish);
            }
        }

        internal void ForgetModel(GameObject root)
        {
            Aoi.UnregisterModel(root);
        }

        /// <summary>只有当前没有可用模型时，首模失败才告知显式槽点的等待者。</summary>
        internal void SetInitialModelLoadFailed(bool failed)
        {
            if (failed)
            {
                EnsureSocketBindings(modelRoot);
            }

            sockets?.SetModelLoadFailed(failed);
        }

        /// <summary>状态显隐与客户端 AOI 分开；普通隐身只改变渲染。</summary>
        public void SetVisibilityState(bool hidden, bool dead)
        {
            if (IsClosed)
            {
                return;
            }

            Aoi.SetModelVisible(!hidden);
            Visibility.SetState(hidden, dead);
        }


        /// <summary>播放挂载 FX；仅显式选择时，本次宿主退役负责 Stop。</summary>
        public FxHandle PlayFollowing(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
            string socketId, bool stopWithPresentation = false, bool followVisibility = false,
            bool revealWhenHiddenSourceDies = false)
        {
            var placement = new FxFollowingPlacement(FxFollowingPosition.Socket, FxFollowingRotation.Socket,
                socketId, Vector3.zero, Quaternion.identity, Quaternion.identity, FxFollowingBodyScale.None, Vector3.one);
            return PlayFollowing(address, triggerTimeSeconds, playback, placement,
                stopWithPresentation: stopWithPresentation, followVisibility: followVisibility,
                revealWhenHiddenSourceDies: revealWhenHiddenSourceDies);
        }

        /// <summary>播放带显式位姿规则的随身 FX；沿用同一宿主所有权路径。</summary>
        public FxHandle PlayFollowing(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
            FxFollowingPlacement placement, EntityPresentation caster = null, string casterSocketId = null,
            Transform camera = null, bool stopWithPresentation = false, bool followVisibility = false,
            bool revealWhenHiddenSourceDies = false)
        {
            var visibility = new FxVisibilitySettings(followVisibility ? this : null, revealWhenHiddenSourceDies);
            return PlayFollowingWithVisibility(address, triggerTimeSeconds, playback, placement, visibility,
                caster, casterSocketId, camera, stopWithPresentation);
        }

        /// <summary>播放随身 FX，同时显式指定独立显隐来源和观众。</summary>
        public FxHandle PlayFollowingWithVisibility(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
            FxFollowingPlacement placement, FxVisibilitySettings visibility, EntityPresentation caster = null,
            string casterSocketId = null, Transform camera = null, bool stopWithPresentation = false)
        {
            if (IsClosed || Fx == null)
            {
                throw new InvalidOperationException("An active FX presentation is required.");
            }

            if (!placement.IsInitialized)
            {
                throw new ArgumentException("Explicit FX placement is required.", nameof(placement));
            }

            EntityPresentation visibilitySource = visibility.FollowVisibilityOf;
            if (visibilitySource != null && (visibilitySource.IsClosed || !ReferenceEquals(visibilitySource.Fx, Fx)))
            {
                throw new ArgumentException("The FX visibility source must be active in the same runtime.", nameof(visibility));
            }

            var position = placement.Position switch
            {
                FxFollowingPosition.Socket => FxPresentationBindings.PositionMode.Socket,
                FxFollowingPosition.RootTranslation => FxPresentationBindings.PositionMode.RootTranslation,
                _ => throw new ArgumentOutOfRangeException(nameof(placement))
            };
            var rotation = placement.Rotation switch
            {
                FxFollowingRotation.Socket => FxPresentationBindings.RotationMode.Socket,
                FxFollowingRotation.Fixed => FxPresentationBindings.RotationMode.Fixed,
                FxFollowingRotation.FaceCasterOnce => FxPresentationBindings.RotationMode.FaceCasterOnce,
                FxFollowingRotation.FaceCaster => FxPresentationBindings.RotationMode.FaceCaster,
                FxFollowingRotation.FaceCamera => FxPresentationBindings.RotationMode.FaceCamera,
                _ => throw new ArgumentOutOfRangeException(nameof(placement))
            };
            var scaleMode = placement.BodyScale switch
            {
                FxFollowingBodyScale.None => FxPresentationBindings.BodyScaleMode.None,
                FxFollowingBodyScale.Snapshot => FxPresentationBindings.BodyScaleMode.Snapshot,
                FxFollowingBodyScale.Continuous => FxPresentationBindings.BodyScaleMode.Continuous,
                _ => throw new ArgumentOutOfRangeException(nameof(placement))
            };
            bool usesCaster = rotation == FxPresentationBindings.RotationMode.FaceCaster ||
                              rotation == FxPresentationBindings.RotationMode.FaceCasterOnce;
            if (rotation == FxPresentationBindings.RotationMode.FaceCamera && camera == null)
            {
                throw new ArgumentNullException(nameof(camera));
            }

            EnsureSocketBindings(modelRoot);
            FxSocketBindings casterSockets = null;
            // 同一 SessionManager 的表现共享同一 FxPlayer；跨运行上下文不能成为瞄准源。
            if (usesCaster && caster != null && !caster.IsClosed && ReferenceEquals(caster.Fx, Fx))
            {
                caster.EnsureSocketBindings(caster.modelRoot);
                casterSockets = caster.sockets;
            }

            var spatial = new FxPresentationBindings.Placement(position, rotation,
                placement.SocketId, Vector3.zero, placement.FixedWorldRotation, placement.LocalOffset,
                placement.LocalRotation, scaleMode, placement.ScaleMultiplier);
            var binding = new FxPresentationBindings(spatial, null, sockets, Aoi,
                aimTarget: casterSockets, aimSocket: casterSocketId, camera: camera,
                visibilitySource: visibilitySource?.Visibility,
                revealWhenHiddenSourceDies: visibility.RevealWhenHiddenSourceDies,
                audienceSource: visibility.AudienceState, audience: visibility.Audience, casterId: visibility.CasterId,
                fixedAudience: visibility.FixedAudience);
            FxHandle handle = Fx.Play(new FxRequest(address, triggerTimeSeconds, playback, binding));
            if (stopWithPresentation && handle.IsValid)
            {
                if (IsClosed)
                {
                    Fx.Stop(handle);
                }
                else if (Fx.TryObserveEnd(handle, RemoveOwnedEffect))
                {
                    ownedEffectHandles.Add(handle);
                }
            }

            return handle;
        }

        private void RemoveOwnedEffect(FxHandle handle)
        {
            ownedEffectHandles.Remove(handle);
        }

        private void EnsureSocketBindings(GameObject model)
        {
            if (sockets != null)
            {
                return;
            }

            translationRoot = new GameObject("Entity presentation translation").transform;
            if (model != null)
            {
                var modelScene = model.scene;
                if (modelScene.IsValid() && modelScene.isLoaded && modelScene != translationRoot.gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(translationRoot.gameObject, modelScene);
                }
            }

            // 空槽在首模交付前可绑定角色根，不应在世界原点先播放。
            translationRoot.position = model != null ? model.transform.position : initialPosition;
            sockets = new FxSocketBindings(entityId, translationRoot);
        }

        /// <summary>接收已加载武器的独占借用；传 null 归还旧武器。</summary>
        public void SetWeapon(PrefabView preparedWeapon, string socketId)
        {
            if (IsClosed)
            {
                throw new InvalidOperationException("The presentation is closed.");
            }

            if (preparedWeapon != null &&
                (preparedWeapon.IsEnded || preparedWeapon.Owner == null || preparedWeapon.InstanceRoot == null ||
                 preparedWeapon.InstanceRoot == modelRoot || string.IsNullOrWhiteSpace(socketId)))
            {
                throw new ArgumentException("A prepared weapon and a socket ID are required.", nameof(preparedWeapon));
            }

            PrefabView previousWeapon = weapon;
            weapon = preparedWeapon;
            weaponSocketId = preparedWeapon != null ? socketId : null;
            if (!ReferenceEquals(previousWeapon, preparedWeapon))
            {
                previousWeapon?.Owner?.ReleaseAndReport(previousWeapon);
            }

            if (ReferenceEquals(weapon, preparedWeapon))
            {
                Attach(weapon, weaponSocketId);
            }
        }

        /// <summary>在模型显隐交换前同步迁挂；不重新播放或改变 FX 所有权。</summary>
        internal void Rebind(GameObject newRoot, string address)
        {
            modelRoot = newRoot;
            modelAddress = address;
            sockets?.SetModel(newRoot, address);
            Attach(weapon, weaponSocketId);
        }

        /// <summary>绑定实例到当前主模型；没有模型时保持隐藏。</summary>
        internal void Attach(PrefabView attachment, string socketId)
        {
            GameObject instance = attachment?.InstanceRoot;
            if (IsClosed || instance == null)
            {
                return;
            }

            GameObject root = modelRoot;
            if (root == null)
            {
                instance.SetActive(false);
                return;
            }

            ViewSocketMap sockets = root.GetComponent<ViewSocketMap>();
            Transform point = sockets != null ? sockets.Find(socketId) : null;
            string address = modelAddress;
            Transform attached = instance.transform;
            attached.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            attached.SetParent(point != null ? point : root.transform, false);
            if (!IsClosed && !attachment.IsEnded && modelRoot == root)
            {
                instance.SetActive(true);
                if (point == null)
                {
                    Debug.LogWarning($"Entity {entityId}: model '{address}' has no socket '{socketId}'; attached to root.");
                }
            }
        }

        internal void Close()
        {
            IsClosed = true;
            modelRoot = null;
            modelAddress = null;
            PrefabView previousWeapon = weapon;
            weapon = null;
            weaponSocketId = null;
            try
            {
                Visibility.Remove();
                previousWeapon?.Owner?.ReleaseAndReport(previousWeapon);
            }
            finally
            {
                try
                {
                    var handles = new FxHandle[ownedEffectHandles.Count];
                    ownedEffectHandles.CopyTo(handles);
                    ownedEffectHandles.Clear();
                    foreach (FxHandle handle in handles)
                    {
                        Fx.Stop(handle);
                    }

                }
                finally
                {
                    sockets?.Remove();
                    if (translationRoot != null)
                    {
                        // 模型仍由 ViewFactory 持有；释放表现根前解除亲缘，不销毁两套模型。
                        for (int index = translationRoot.childCount - 1; index >= 0; index--)
                        {
                            translationRoot.GetChild(index).SetParent(null, true);
                        }

                        if (Application.isPlaying)
                        {
                            UnityEngine.Object.Destroy(translationRoot.gameObject);
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(translationRoot.gameObject);
                        }
                    }
                }
            }
        }
    }
}
