using UnityEngine;

namespace LGame.Game.Entities
{
    public enum FxFollowingPosition { Socket, RootTranslation }
    public enum FxFollowingRotation { Socket, Fixed, FaceCasterOnce, FaceCaster, FaceCamera }
    public enum FxFollowingBodyScale { None, Snapshot, Continuous }

    /// <summary>参数只定义随身 FX 的位姿和缩放，不决定观众、生命周期或素材播放时间。</summary>
    public readonly struct FxFollowingPlacement
    {
        internal bool IsInitialized { get; }
        public FxFollowingPosition Position { get; }
        public FxFollowingRotation Rotation { get; }
        public string SocketId { get; }
        public Vector3 LocalOffset { get; }
        public Quaternion LocalRotation { get; }
        public Quaternion FixedWorldRotation { get; }
        public FxFollowingBodyScale BodyScale { get; }
        public Vector3 ScaleMultiplier { get; }

        public FxFollowingPlacement(FxFollowingPosition position, FxFollowingRotation rotation, string socketId,
            Vector3 localOffset, Quaternion localRotation, Quaternion fixedWorldRotation,
            FxFollowingBodyScale bodyScale, Vector3 scaleMultiplier)
        {
            IsInitialized = true;
            Position = position;
            Rotation = rotation;
            SocketId = socketId;
            LocalOffset = localOffset;
            LocalRotation = localRotation;
            FixedWorldRotation = fixedWorldRotation;
            BodyScale = bodyScale;
            ScaleMultiplier = scaleMultiplier;
        }
    }
}
