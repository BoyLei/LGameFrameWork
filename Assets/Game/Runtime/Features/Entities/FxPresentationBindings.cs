using System;
using LGame.Game.Views;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>为一次 FX 解析并缓存外层挂点、显隐来源和观众，不持有播放记录或资源。</summary>
    internal sealed class FxPresentationBindings : IFxPresentationBinding
    {
        /// <summary>位置独立选择固定世界点、只跟宿主根平移，或实时跟真实槽点。</summary>
        internal enum PositionMode
        {
            World,
            RootTranslation,
            Socket
        }

        /// <summary>朝向来源；配置瞬时面向施法者和持续朝向相机时，由后者从首帧接管。</summary>
        internal enum RotationMode
        {
            Fixed,
            Socket,
            FaceCasterOnce,
            FaceCaster,
            FaceCamera
        }

        /// <summary>体型输入策略，不改变 FX Prefab 根的美术缩放。</summary>
        internal enum BodyScaleMode
        {
            None,
            Snapshot,
            Continuous
        }

        /// <summary>在本客户端按播放的释放者和当前权威拥有者选择受众。</summary>
        internal enum Audience
        {
            Everyone,
            Caster,
            Owner,
            CasterOrOwner
        }

        /// <summary>一次播放的空间选择、初始世界姿态与独立美术倍率。</summary>
        internal readonly struct Placement
        {
            internal Placement(PositionMode position, RotationMode rotation, string socketId,
                Vector3 worldPosition, Quaternion worldRotation, Vector3 localOffset, Quaternion localRotation,
                BodyScaleMode scaleMode, Vector3 scaleMultiplier)
            {
                Position = position;
                Rotation = rotation;
                SocketId = socketId;
                WorldPosition = worldPosition;
                WorldRotation = worldRotation;
                LocalOffset = localOffset;
                LocalRotation = localRotation;
                ScaleMode = scaleMode;
                ScaleMultiplier = scaleMultiplier;
            }

            internal PositionMode Position { get; }
            internal RotationMode Rotation { get; }
            internal string SocketId { get; }
            internal Vector3 WorldPosition { get; }
            internal Quaternion WorldRotation { get; }
            internal Vector3 LocalOffset { get; }
            internal Quaternion LocalRotation { get; }
            internal BodyScaleMode ScaleMode { get; }
            internal Vector3 ScaleMultiplier { get; }
        }

        private readonly Placement placement;
        private readonly Transform worldRoot;
        private readonly FxSocketBindings host;
        private FxSocketBindings aimTarget;
        private readonly string aimSocket;
        private readonly Transform camera;
        private FxVisibilitySource visibilitySource;
        private readonly bool revealWhenHiddenSourceDies;
        private readonly AoiVisibilityGroup aoi;
        private readonly FxAudienceSource audienceSource;
        private readonly Audience audience;
        private readonly long? casterId;
        private readonly FxAudienceSelection? fixedAudience;
        private Vector3? sampledBodyScale;
        private Transform cachedHostSlot;
        private Transform cachedAimSlot;
        private int hostVersion = -1;
        private int aimVersion = -1;
        private int lastWarnedHostVersion = -1;
        private int lastWarnedAimVersion = -1;
        private Vector3? sampledTranslationOffset;
        private Quaternion? sampledCasterRotation;
        private Quaternion? removedAimRotation;
        private bool hadValidAimAtAttach;
        private bool hasBoundPose;
        private bool firstModelMountPending;
        private bool wasSourceVisible = true;
        private Transform anchor;
        private Action<FxBindingSnapshot> changed;
        private bool isAttaching;

        internal FxPresentationBindings(Placement placement, Transform worldRoot,
            FxSocketBindings host = null, AoiVisibilityGroup aoi = null, FxSocketBindings aimTarget = null,
            string aimSocket = null, Transform camera = null, FxVisibilitySource visibilitySource = null,
            bool revealWhenHiddenSourceDies = false, FxAudienceSource audienceSource = null,
            Audience audience = Audience.Everyone, long? casterId = null, FxAudienceSelection? fixedAudience = null)
        {
            if ((placement.Position != PositionMode.World || placement.Rotation == RotationMode.Socket) && host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (!fixedAudience.HasValue && audience != Audience.Everyone && audienceSource == null)
            {
                throw new ArgumentNullException(nameof(audienceSource));
            }

            this.placement = placement;
            this.worldRoot = worldRoot;
            this.host = host;
            this.aoi = placement.Position == PositionMode.World ? null : aoi;
            this.aimTarget = UsesCaster ? aimTarget : null;
            this.aimSocket = aimSocket;
            this.camera = camera;
            this.visibilitySource = visibilitySource;
            this.revealWhenHiddenSourceDies = revealWhenHiddenSourceDies;
            this.audienceSource = audience == Audience.Everyone ? null : audienceSource;
            this.audience = audience;
            this.casterId = casterId;
            this.fixedAudience = fixedAudience;
            RefreshSockets();
            CaptureInitialPose();
            UpdateVisibilitySource();
        }

        private bool UsesCaster =>
            placement.Rotation == RotationMode.FaceCasterOnce || placement.Rotation == RotationMode.FaceCaster;

        private bool UsesHostSocket => placement.Position != PositionMode.World || placement.Rotation == RotationMode.Socket;
        private bool IsDirectSocket => placement.Position == PositionMode.Socket && placement.Rotation == RotationMode.Socket;
        private bool UsesActivePose => !IsDirectSocket &&
            (placement.Position == PositionMode.Socket || placement.Rotation == RotationMode.Socket ||
             placement.Rotation == RotationMode.FaceCaster || placement.Rotation == RotationMode.FaceCamera);

        /// <summary>只读当前表现输入。主动更新读取缓存 Transform，不逐帧扫描模型或槽名。</summary>
        public FxBindingSnapshot Read()
        {
            if (UsesHostSocket && host.IsRemoved)
            {
                return MakeSnapshot(hasBoundPose ? FxPoseState.NotReady : FxPoseState.ModelLoadFailed,
                    placement.WorldPosition, placement.WorldRotation);
            }

            bool hostModelPending = UsesHostSocket && !string.IsNullOrWhiteSpace(placement.SocketId) &&
                !host.HasModel &&
                (placement.Position != PositionMode.RootTranslation || !sampledTranslationOffset.HasValue);
            if (hostModelPending && host.ModelLoadFailed)
            {
                return MissingModelSnapshot(host);
            }

            if (UsesCaster && !sampledCasterRotation.HasValue && !removedAimRotation.HasValue)
            {
                if (aimTarget == null || aimTarget.IsRemoved)
                {
                    return MakeSnapshot(FxPoseState.MissingAimTarget, placement.WorldPosition, placement.WorldRotation);
                }

                if (!string.IsNullOrWhiteSpace(aimSocket) && !aimTarget.HasModel)
                {
                    return MissingModelSnapshot(aimTarget);
                }
            }

            if (hostModelPending)
            {
                return MissingModelSnapshot(host);
            }

            Transform slot = GetHostSlot();
            if (UsesHostSocket && slot == null &&
                (placement.Position != PositionMode.RootTranslation || !sampledTranslationOffset.HasValue))
            {
                return MakeSnapshot(FxPoseState.NotReady, placement.WorldPosition, placement.WorldRotation);
            }

            Vector3 position = GetWorldPosition(slot);
            Quaternion rotation = placement.WorldRotation;
            switch (placement.Rotation)
            {
                case RotationMode.Socket:
                    if (slot == null)
                    {
                        return MakeSnapshot(FxPoseState.NotReady, position, rotation);
                    }

                    rotation = slot.rotation;
                    break;
                case RotationMode.FaceCasterOnce:
                    if (sampledCasterRotation.HasValue)
                    {
                        rotation = sampledCasterRotation.Value;
                        break;
                    }

                    if (!TryAim(GetAimSlot(), position, out rotation))
                    {
                        return MakeSnapshot(FxPoseState.MissingAimTarget, position, rotation);
                    }

                    break;
                case RotationMode.FaceCaster:
                    if (removedAimRotation.HasValue)
                    {
                        return MakeSnapshot(FxPoseState.AimTargetRemoved, position, removedAimRotation.Value);
                    }

                    if (!TryAim(GetAimSlot(), position, out rotation))
                    {
                        return MakeSnapshot(FxPoseState.MissingAimTarget, position, rotation);
                    }

                    break;
                case RotationMode.FaceCamera:
                    if (!TryAim(camera, position, out rotation))
                    {
                        return MakeSnapshot(FxPoseState.NotReady, position, placement.WorldRotation);
                    }

                    break;
            }

            return MakeSnapshot(FxPoseState.Ready, position, rotation * placement.LocalRotation);
        }

        private FxBindingSnapshot MissingModelSnapshot(FxSocketBindings source)
        {
            return MakeSnapshot(source.ModelLoadFailed ? FxPoseState.ModelLoadFailed : FxPoseState.WaitingForModel,
                placement.WorldPosition, placement.WorldRotation);
        }

        /// <summary>在主线程挂接一次；不发初始通知，播放器随后自行读取。归还凭证只解除绑定。</summary>
        public IDisposable Attach(Transform outerAnchor, Action<FxBindingSnapshot> onChanged)
        {
            if (outerAnchor == null)
            {
                throw new ArgumentNullException(nameof(outerAnchor));
            }

            if (onChanged == null)
            {
                throw new ArgumentNullException(nameof(onChanged));
            }

            if (changed != null)
            {
                throw new InvalidOperationException("The FX presentation is already attached.");
            }

            anchor = outerAnchor;
            changed = onChanged;
            isAttaching = true;
            Subscribe();
            try
            {
                RefreshSockets();
                CaptureInitialPose();
                UpdateVisibilitySource();
                WarnForMissingSockets();
                FxBindingSnapshot snapshot = Read();
                firstModelMountPending = snapshot.PoseState == FxPoseState.WaitingForModel;
                hadValidAimAtAttach = UsesCaster && snapshot.PoseState == FxPoseState.Ready;
                ApplyAnchor(snapshot);
                return new Registration(this);
            }
            catch
            {
                Detach();
                throw;
            }
            finally
            {
                isAttaching = false;
            }
        }

        private void Subscribe()
        {
            if (host != null)
            {
                host.Changed += OnPlacementChanged;
                host.Removing += OnHostRemoving;
            }

            if (aimTarget != null)
            {
                aimTarget.Changed += OnPlacementChanged;
                aimTarget.Removing += OnAimTargetRemoving;
            }

            if (visibilitySource != null)
            {
                visibilitySource.Changed += OnVisibilitySourceChanged;
            }

            if (aoi != null)
            {
                aoi.Changed += Notify;
            }

        }

        private void Detach()
        {
            Transform previousAnchor = anchor;
            anchor = null;
            changed = null;
            if (host != null)
            {
                host.Changed -= OnPlacementChanged;
                host.Removing -= OnHostRemoving;
            }

            if (aimTarget != null)
            {
                aimTarget.Changed -= OnPlacementChanged;
                aimTarget.Removing -= OnAimTargetRemoving;
            }

            if (visibilitySource != null)
            {
                visibilitySource.Changed -= OnVisibilitySourceChanged;
            }

            if (aoi != null)
            {
                aoi.Changed -= Notify;
            }

            if (previousAnchor != null)
            {
                previousAnchor.SetParent(null, true);
            }
        }

        private void OnPlacementChanged()
        {
            RefreshSockets();
            CaptureInitialPose();
            FxBindingSnapshot snapshot = Read();
            if (!hasBoundPose && snapshot.PoseState == FxPoseState.WaitingForModel)
            {
                firstModelMountPending = true;
            }
            else if (firstModelMountPending && snapshot.PoseState == FxPoseState.Ready)
            {
                Transform pendingAnchor = anchor;
                // 迁出暂存前让播放器按当前时钟结束过期请求；显隐条件不阻止有效锚点迁挂。
                Notify(MakeSnapshot(FxPoseState.WaitingForModel, snapshot.WorldPosition, snapshot.WorldRotation));
                if (pendingAnchor == null || anchor != pendingAnchor)
                {
                    return;
                }

                snapshot = Read();
                firstModelMountPending = snapshot.PoseState != FxPoseState.Ready;
            }

            WarnForMissingSockets();
            if (UsesCaster && snapshot.PoseState == FxPoseState.Ready)
            {
                hadValidAimAtAttach = true;
            }

            ApplyAnchor(snapshot);
            Notify();
        }

        private void OnHostRemoving()
        {
            cachedHostSlot = null;
            if (hasBoundPose && anchor != null && placement.Position != PositionMode.World)
            {
                // 已挂载者从旧模型脱开；未挂载者仍留在播放器的隐藏暂存根。
                // 归还旧模型前脱离其层级，保留世界姿态。是否停止由播放所有权决定。
                anchor.SetParent(worldRoot, true);
            }
        }

        private void OnAimTargetRemoving()
        {
            if (placement.Rotation == RotationMode.FaceCaster && hadValidAimAtAttach && anchor != null)
            {
                // 主动姿态的写入方是播放器，所以外层锚点才是最后实际采用的朝向。
                removedAimRotation = anchor.rotation;
            }
            else if (placement.Rotation == RotationMode.FaceCaster && hadValidAimAtAttach &&
                TryAim(cachedAimSlot, GetWorldPosition(cachedHostSlot), out Quaternion lastRotation))
            {
                removedAimRotation = lastRotation * placement.LocalRotation;
            }

            FxSocketBindings previous = aimTarget;
            aimTarget = null;
            cachedAimSlot = null;
            if (previous != null)
            {
                previous.Changed -= OnPlacementChanged;
                previous.Removing -= OnAimTargetRemoving;
            }

            Notify();
        }

        private void OnVisibilitySourceChanged()
        {
            UpdateVisibilitySource();
            Notify();
        }

        private void UpdateVisibilitySource()
        {
            if (visibilitySource == null)
            {
                return;
            }

            wasSourceVisible = SourceAllowsDisplay(visibilitySource);
            if (visibilitySource.IsRemoved)
            {
                visibilitySource.Changed -= OnVisibilitySourceChanged;
                visibilitySource = null;
            }
        }

        private bool SourceAllowsDisplay(FxVisibilitySource source) =>
            !source.IsHidden || (revealWhenHiddenSourceDies && source.IsDead);

        public bool IsAudienceAllowedAtPlay =>
            fixedAudience?.Matches ?? FxAudienceSelection.IsMatch(audience, audienceSource?.ViewerId,
                casterId, audienceSource?.OwnerId);

        private void Notify()
        {
            if (!isAttaching && changed != null)
            {
                Notify(Read());
            }
        }

        private void Notify(FxBindingSnapshot snapshot)
        {
            if (!isAttaching)
            {
                changed?.Invoke(snapshot);
            }
        }

        private void RefreshSockets()
        {
            if (UsesHostSocket && hostVersion != host.ModelVersion)
            {
                hostVersion = host.ModelVersion;
                cachedHostSlot = ResolveHostSlot();
            }

            if (aimTarget != null && aimVersion != aimTarget.ModelVersion)
            {
                aimVersion = aimTarget.ModelVersion;
                cachedAimSlot = ResolveAimSlot();
            }
        }

        private Transform GetHostSlot()
        {
            if (!UsesHostSocket || host.IsRemoved)
            {
                return null;
            }

            return hostVersion == host.ModelVersion ? cachedHostSlot : ResolveHostSlot();
        }

        private Transform ResolveHostSlot()
        {
            if (!string.IsNullOrWhiteSpace(placement.SocketId) && !host.HasModel)
            {
                return null;
            }

            Transform socket = host.ResolveSocket(placement.SocketId);
            if (socket != null)
            {
                return socket;
            }

            // 指定但缺失的直挂槽回到当前模型根，继续继承模型旋转；只跟平移仍用稳定根。
            return IsDirectSocket && !string.IsNullOrWhiteSpace(placement.SocketId) && host.ModelRoot != null
                ? host.ModelRoot
                : host.TranslationRoot;
        }

        private Transform GetAimSlot()
        {
            if (aimTarget == null || aimTarget.IsRemoved)
            {
                return null;
            }

            return aimVersion == aimTarget.ModelVersion ? cachedAimSlot : ResolveAimSlot();
        }

        private Transform ResolveAimSlot()
        {
            if (!string.IsNullOrWhiteSpace(aimSocket) && !aimTarget.HasModel)
            {
                return null;
            }

            Transform socket = aimTarget.ResolveSocket(aimSocket);
            return socket != null ? socket : aimTarget.TranslationRoot;
        }

        private void CaptureInitialPose()
        {
            Transform slot = GetHostSlot();
            if (placement.Position == PositionMode.RootTranslation && !sampledTranslationOffset.HasValue && slot != null)
            {
                Vector3 sample = slot.TransformPoint(placement.LocalOffset);
                sampledTranslationOffset = host.TranslationRoot.InverseTransformPoint(sample);
            }

            if (placement.Rotation == RotationMode.FaceCasterOnce && !sampledCasterRotation.HasValue &&
                (!UsesHostSocket || slot != null) && TryAim(GetAimSlot(), GetWorldPosition(slot), out Quaternion rotation))
            {
                sampledCasterRotation = rotation;
            }
        }

        private Vector3 GetWorldPosition(Transform slot)
        {
            if (placement.Position == PositionMode.World || slot == null)
            {
                return placement.WorldPosition;
            }

            if (placement.Position == PositionMode.RootTranslation && sampledTranslationOffset.HasValue)
            {
                return host.TranslationRoot.TransformPoint(sampledTranslationOffset.Value);
            }

            return slot.TransformPoint(placement.LocalOffset);
        }

        private void ApplyAnchor(FxBindingSnapshot snapshot)
        {
            Transform outer = anchor;
            if (outer == null ||
                (snapshot.PoseState != FxPoseState.Ready && snapshot.PoseState != FxPoseState.AimTargetRemoved))
            {
                return;
            }

            hasBoundPose = true;
            Transform parent = placement.Position == PositionMode.World ? worldRoot : host.TranslationRoot;
            if (IsDirectSocket)
            {
                parent = GetHostSlot();
            }

            if (outer.parent != parent)
            {
                outer.SetParent(parent, true);
            }

            if (IsDirectSocket)
            {
                outer.SetLocalPositionAndRotation(placement.LocalOffset, placement.LocalRotation);
            }
            else if (!UsesActivePose)
            {
                outer.SetPositionAndRotation(snapshot.WorldPosition, snapshot.WorldRotation);
            }

            if (anchor == outer && placement.ScaleMode == BodyScaleMode.Snapshot && !sampledBodyScale.HasValue)
            {
                // 只在首次实际挂载时锁值；Read 和模型未就绪时不会锁住临时体型。
                sampledBodyScale = host?.BodyScale ?? Vector3.one;
            }
        }

        private void WarnForMissingSockets()
        {
            if (UsesHostSocket && host.HasModel && lastWarnedHostVersion != host.ModelVersion &&
                !string.IsNullOrWhiteSpace(placement.SocketId) && host.ResolveSocket(placement.SocketId) == null)
            {
                lastWarnedHostVersion = host.ModelVersion;
                Debug.LogWarning($"Entity {host.EntityId}: model '{host.ModelAddress}' has no socket '{placement.SocketId}'; attached to root.");
            }

            if (aimTarget != null && aimTarget.HasModel && lastWarnedAimVersion != aimTarget.ModelVersion &&
                !string.IsNullOrWhiteSpace(aimSocket) && aimTarget.ResolveSocket(aimSocket) == null)
            {
                lastWarnedAimVersion = aimTarget.ModelVersion;
                Debug.LogWarning($"Entity {aimTarget.EntityId}: model '{aimTarget.ModelAddress}' has no aim socket '{aimSocket}'; aiming at root.");
            }
        }

        private FxBindingSnapshot MakeSnapshot(FxPoseState pose, Vector3 position, Quaternion rotation)
        {
            Vector3 scale = placement.ScaleMode switch
            {
                BodyScaleMode.Snapshot => sampledBodyScale ?? host?.BodyScale ?? Vector3.one,
                BodyScaleMode.Continuous => host?.BodyScale ?? Vector3.one,
                _ => Vector3.one
            };
            return new FxBindingSnapshot(pose, UsesActivePose, position, rotation,
                Vector3.Scale(scale, placement.ScaleMultiplier), aoi == null || aoi.IsVisible,
                visibilitySource == null ? wasSourceVisible : SourceAllowsDisplay(visibilitySource));
        }

        private static bool TryAim(Transform target, Vector3 origin, out Quaternion rotation)
        {
            if (target != null)
            {
                Vector3 direction = target.position - origin;
                if (direction.sqrMagnitude > 0.000001f)
                {
                    rotation = Quaternion.LookRotation(direction);
                    return true;
                }
            }

            rotation = Quaternion.identity;
            return false;
        }

        /// <summary>一次挂接的注销凭证；重复释放不再访问绑定或 Unity 资源。</summary>
        private sealed class Registration : IDisposable
        {
            private FxPresentationBindings owner;

            internal Registration(FxPresentationBindings owner)
            {
                this.owner = owner;
            }

            public void Dispose()
            {
                FxPresentationBindings previous = owner;
                owner = null;
                previous?.Detach();
            }
        }
    }
}
