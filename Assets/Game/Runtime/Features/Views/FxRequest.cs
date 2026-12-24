using System;
using UnityEngine;
using LGame.Game.Entities;

namespace LGame.Game.Views
{
    /// <summary>一次普通 FX 的资源、原始触发时间和表现输入。</summary>
    public readonly struct FxRequest
    {
        public string Address { get; }
        public double TriggerTimeSeconds { get; }
        public FxPlaybackSettings Playback { get; }
        internal IFxPresentationBinding Binding { get; }

        /// <summary>使用播放器相同的游戏时钟，播放不跟随实体的世界特效。</summary>
        public FxRequest(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
            Vector3 worldPosition, Quaternion worldRotation)
            : this(address, triggerTimeSeconds, playback, new WorldBinding(worldPosition, worldRotation))
        {
        }

        /// <summary>固定世界位置；策划选择跟随显隐和观众时，仍不跟随位置、AOI 或实体生命周期。</summary>
        public FxRequest(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
            Vector3 worldPosition, Quaternion worldRotation, FxWorldVisibility visibility)
            : this(address, triggerTimeSeconds, playback, new FxPresentationBindings(
                new FxPresentationBindings.Placement(FxPresentationBindings.PositionMode.World,
                    FxPresentationBindings.RotationMode.Fixed, null, worldPosition, worldRotation,
                    Vector3.zero, Quaternion.identity, FxPresentationBindings.BodyScaleMode.None, Vector3.one),
                null, visibilitySource: visibility.Settings.FollowVisibilityOf?.Visibility,
                revealWhenHiddenSourceDies: visibility.Settings.RevealWhenHiddenSourceDies,
                audienceSource: visibility.Settings.AudienceState, audience: visibility.Settings.Audience,
                casterId: visibility.Settings.CasterId, fixedAudience: visibility.Settings.FixedAudience))
        {
        }

        internal FxRequest(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
            IFxPresentationBinding binding)
        {
            Address = address;
            TriggerTimeSeconds = triggerTimeSeconds;
            Playback = playback;
            Binding = binding;
        }

        /// <summary>固定世界位置没有变更源，不进入主动姿态更新。</summary>
        private sealed class WorldBinding : IFxPresentationBinding
        {
            private readonly FxBindingSnapshot snapshot;

            internal WorldBinding(Vector3 position, Quaternion rotation)
            {
                snapshot = new FxBindingSnapshot(FxPoseState.Ready, false, position, rotation,
                    Vector3.one, true, true);
            }

            public bool IsAudienceAllowedAtPlay => true;

            public FxBindingSnapshot Read() => snapshot;

            public IDisposable Attach(Transform outerAnchor, Action<FxBindingSnapshot> onChanged)
            {
                outerAnchor.SetPositionAndRotation(snapshot.WorldPosition, snapshot.WorldRotation);
                return null; // 世界点没有可订阅的变化。
            }
        }
    }

    /// <summary>FX 的可见观众；保留世界入口的原枚举名，随身入口使用相同规则。</summary>
    public enum FxWorldAudience
    {
        Everyone,
        Caster,
        Owner,
        CasterOrOwner
    }

    /// <summary>一次 Play 的不可变本地观众匹配输入，不跟踪之后的身份变更。</summary>
    public readonly struct FxAudienceSelection
    {
        private readonly FxPresentationBindings.Audience mode;
        private readonly long? selfEntityId;
        private readonly long? builderId;
        private readonly long? ownerId;

        public FxAudienceSelection(FxWorldAudience audience, long? selfEntityId,
            long? builderId = null, long? ownerId = null)
        {
            mode = ToMode(audience);
            this.selfEntityId = selfEntityId;
            this.builderId = builderId;
            this.ownerId = ownerId;
        }

        internal bool Matches => IsMatch(mode, selfEntityId, builderId, ownerId);

        internal static FxPresentationBindings.Audience ToMode(FxWorldAudience audience) => audience switch
        {
            FxWorldAudience.Everyone => FxPresentationBindings.Audience.Everyone,
            FxWorldAudience.Caster => FxPresentationBindings.Audience.Caster,
            FxWorldAudience.Owner => FxPresentationBindings.Audience.Owner,
            FxWorldAudience.CasterOrOwner => FxPresentationBindings.Audience.CasterOrOwner,
            _ => throw new ArgumentOutOfRangeException(nameof(audience))
        };

        internal static bool IsMatch(FxPresentationBindings.Audience mode, long? self, long? builder, long? owner)
        {
            if (mode == FxPresentationBindings.Audience.Everyone)
            {
                return true;
            }

            if (!self.HasValue)
            {
                return false;
            }

            return ((mode == FxPresentationBindings.Audience.Caster || mode == FxPresentationBindings.Audience.CasterOrOwner) &&
                    builder.HasValue && self.Value == builder.Value) ||
                ((mode == FxPresentationBindings.Audience.Owner || mode == FxPresentationBindings.Audience.CasterOrOwner) &&
                    owner.HasValue && self.Value == owner.Value);
        }
    }

    /// <summary>独立的世界特效显隐输入；默认不跟随角色显隐且所有人可见。</summary>
    public readonly struct FxWorldVisibility
    {
        internal FxVisibilitySettings Settings { get; }

        public FxWorldVisibility(EntityPresentation followVisibilityOf = null,
            bool revealWhenHiddenSourceDies = false, FxWorldAudience audience = FxWorldAudience.Everyone,
            FxAudienceSource audienceState = null, long? casterId = null)
        {
            Settings = new FxVisibilitySettings(followVisibilityOf, revealWhenHiddenSourceDies, audience,
                audienceState, casterId);
        }

        /// <summary>以值快照提供世界 FX 的观众；保留旧构造器用于源码兼容。</summary>
        public static FxWorldVisibility FromSettings(FxVisibilitySettings settings) => new FxWorldVisibility(settings);

        private FxWorldVisibility(FxVisibilitySettings settings)
        {
            Settings = settings;
        }
    }

    /// <summary>普通 FX 的独立显隐来源和观众输入，不决定挂载或生命周期。</summary>
    public readonly struct FxVisibilitySettings
    {
        internal EntityPresentation FollowVisibilityOf { get; }
        internal bool RevealWhenHiddenSourceDies { get; }
        internal FxAudienceSource AudienceState { get; }
        internal FxPresentationBindings.Audience Audience { get; }
        internal long? CasterId { get; }
        internal FxAudienceSelection? FixedAudience { get; }

        public FxVisibilitySettings(FxAudienceSelection audience, EntityPresentation followVisibilityOf = null,
            bool revealWhenHiddenSourceDies = false)
        {
            this = default;
            FollowVisibilityOf = followVisibilityOf;
            RevealWhenHiddenSourceDies = followVisibilityOf != null && revealWhenHiddenSourceDies;
            FixedAudience = audience;
        }

        public FxVisibilitySettings(EntityPresentation followVisibilityOf = null,
            bool revealWhenHiddenSourceDies = false, FxWorldAudience audience = FxWorldAudience.Everyone,
            FxAudienceSource audienceState = null, long? casterId = null)
        {
            FollowVisibilityOf = followVisibilityOf;
            RevealWhenHiddenSourceDies = followVisibilityOf != null && revealWhenHiddenSourceDies;
            AudienceState = audienceState;
            Audience = FxAudienceSelection.ToMode(audience);
            FixedAudience = null;
            if (audience != FxWorldAudience.Everyone && audienceState == null)
            {
                throw new ArgumentNullException(nameof(audienceState));
            }

            CasterId = casterId;
        }
    }

    /// <summary>独立的素材设置。秒为单位；倍速只改变素材时间，配置有效期不变。</summary>
    public readonly struct FxPlaybackSettings
    {
        public float DurationSeconds { get; }
        public float EmissionDelaySeconds { get; }
        public float ClipInSeconds { get; }
        public float Speed { get; }
        public bool Loop { get; }
        public bool RestartWhenSeekUnsupported { get; }
        public float EstimatedResourceDurationSeconds { get; }
        internal bool PreserveAuthoredLifetime { get; }

        public FxPlaybackSettings(float durationSeconds, float emissionDelaySeconds = 0f,
            float clipInSeconds = 0f, float speed = 1f, bool loop = false,
            bool restartWhenSeekUnsupported = false, float estimatedResourceDurationSeconds = 0f)
        {
            RequireNonnegative(durationSeconds, nameof(durationSeconds));
            RequireNonnegative(emissionDelaySeconds, nameof(emissionDelaySeconds));
            RequireNonnegative(clipInSeconds, nameof(clipInSeconds));
            RequireNonnegative(estimatedResourceDurationSeconds, nameof(estimatedResourceDurationSeconds));
            if (float.IsNaN(speed) || float.IsInfinity(speed) || speed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(speed));
            }

            DurationSeconds = durationSeconds;
            EmissionDelaySeconds = emissionDelaySeconds;
            ClipInSeconds = clipInSeconds;
            Speed = speed;
            Loop = loop;
            RestartWhenSeekUnsupported = restartWhenSeekUnsupported;
            EstimatedResourceDurationSeconds = estimatedResourceDurationSeconds;
            PreserveAuthoredLifetime = false;
        }

        private FxPlaybackSettings(float durationSeconds)
            : this(durationSeconds, restartWhenSeekUnsupported: true)
        {
            PreserveAuthoredLifetime = true;
        }

        internal static FxPlaybackSettings Legacy(float durationSeconds) => new FxPlaybackSettings(durationSeconds);

        internal double SampleAt(double elapsedSeconds)
        {
            return ClipInSeconds + elapsedSeconds * Speed;
        }

        private static void RequireNonnegative(float value, string parameterName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }

    /// <summary>只标识一次播放；不持有播放对象、资源或播放器。</summary>
    public readonly struct FxHandle
    {
        internal readonly long Id;

        internal FxHandle(long id)
        {
            Id = id;
        }

        public bool IsValid => Id != 0;
    }

    /// <summary>区分立即归还和仅保留已经发射的粒子。</summary>
    public enum FxStopMode
    {
        Immediate,
        Natural
    }
}
