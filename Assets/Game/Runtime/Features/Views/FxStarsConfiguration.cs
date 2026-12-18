using System;
using LGame.Game.Entities;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>普通 FX 的 Stars-X 配置适配；不解释技能时钟、实体角色、资源地址及生命周期。</summary>
    public sealed class FxStarsConfiguration
    {
        public string EffectName { get; }
        public string EffectPath { get; }
        public float StageStartSeconds { get; }
        public float StageEndSeconds { get; }
        public int SourceFxDurationMilliseconds { get; }
        public string SocketId { get; }
        public bool FollowPosition { get; }
        public bool FollowRotation { get; }
        public FxFollowingRotation Rotation { get; }
        public Vector3 LocalOffset { get; }
        public Vector3 LocalEulerOffset { get; }
        public FxFollowingBodyScale BodyScale { get; }
        public Vector3 ScaleMultiplier { get; }
        public bool FollowVisibility { get; }
        public FxWorldAudience Audience { get; }
        public bool ReplayOnStageLoop { get; }
        public bool StopWithStage { get; }
        public bool StopWhenBroken { get; }
        public FxPlaybackSettings Playback { get; }

        private FxStarsConfiguration(Clip clip)
        {
            Spec data = clip.config;
            EffectName = clip.EffectName;
            EffectPath = clip.EffectPath;
            StageStartSeconds = clip.Start / 1000f;
            StageEndSeconds = clip.End / 1000f;
            SourceFxDurationMilliseconds = clip.FxDuration;
            SocketId = data.HangPoint;
            FollowPosition = data.IsFollowMove;
            FollowRotation = data.IsFollowRot;
            Rotation = data.IsFaceToCamera ? FxFollowingRotation.FaceCamera
                : data.IsFaceToBuilder ? FxFollowingRotation.FaceCasterOnce
                : data.IsFollowRot ? FxFollowingRotation.Socket : FxFollowingRotation.Fixed;
            LocalOffset = new Vector3(data.XOffset, data.YOffset, data.ZOffset) / 100f;
            LocalEulerOffset = new Vector3(data.XOffsetTowards, data.YOffsetTowards, data.ZOffsetTowards);
            BodyScale = data.IsFollowOwnerScale switch
            {
                0 => FxFollowingBodyScale.None,
                1 => FxFollowingBodyScale.Snapshot,
                2 => FxFollowingBodyScale.Continuous,
                _ => throw new ArgumentException("Unknown Stars-X FX body scale mode.", nameof(clip))
            };
            ScaleMultiplier = new Vector3(data.XScale, data.YScale, data.ZScale) / 100f;
            FollowVisibility = data.IsFollowOwnerHide;
            Audience = data.IsAll ? FxWorldAudience.Everyone : FxWorldAudience.CasterOrOwner;
            ReplayOnStageLoop = data.IsFollowLoop;
            StopWithStage = data.IsChangeCancel;
            StopWhenBroken = data.IsSyncBreak;
            Playback = new FxPlaybackSettings(clip.Duration / 1000f, clipInSeconds: clip.ClipIn / 1000f,
                speed: clip.SpeedMultiplier, loop: data.IsLoop);
        }

        /// <summary>只读取技能阶段 Fxs[] 的一条普通 FX 记录，不适用于 Buff/被动/命中内嵌 fxJson。</summary>
        public static FxStarsConfiguration ParseStageTrackClip(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("A Stars-X FX configuration object is required.", nameof(json));
            }

            var clip = new Clip();
            JsonUtility.FromJsonOverwrite(json, clip);
            if (string.IsNullOrWhiteSpace(clip.EffectName) || string.IsNullOrWhiteSpace(clip.EffectPath) ||
                clip.config == null || clip.IsCameraImpulse || clip.IsCamaeraOffset)
            {
                throw new ArgumentException("Expected a named, non-camera Stars-X stage FX with a configuration.", nameof(json));
            }

            if (clip.Duration <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(json), "A stage FX clip requires a positive exported duration.");
            }

            return new FxStarsConfiguration(clip);
        }

        [Serializable]
        private sealed class Clip
        {
            public string EffectName;
            public string EffectPath;
            public int Start;
            public int End;
            public int Duration;
            public int ClipIn;
            public int FxDuration;
            public float SpeedMultiplier = 1f;
            public bool IsCameraImpulse;
            public bool IsCamaeraOffset;
            public Spec config = new Spec();
        }

        [Serializable]
        private sealed class Spec
        {
            public string HangPoint = "Root";
            public bool IsAll = true;
            public bool IsSyncBreak = true;
            public bool IsChangeCancel;
            public bool IsFaceToBuilder;
            public bool IsFaceToCamera;
            public bool IsFollowMove;
            public bool IsFollowRot;
            public bool IsFollowLoop;
            public bool IsFollowOwnerHide;
            public int IsFollowOwnerScale;
            public bool IsLoop;
            public int XOffset;
            public int YOffset;
            public int ZOffset;
            public int XOffsetTowards;
            public int YOffsetTowards;
            public int ZOffsetTowards;
            public int XScale = 100;
            public int YScale = 100;
            public int ZScale = 100;
        }
    }
}
