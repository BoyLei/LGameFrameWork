#nullable enable
namespace LGame.Game.Views.Motion
{
    /// <summary>技能激活时视觉层的处理结果。</summary>
    public enum VisualAlignmentKind
    {
        None,

        /// <summary>视觉误差 ≤0.5m：不做强制修正，保留视觉差。</summary>
        KeptWithinThreshold,

        /// <summary>视觉误差 >0.5m：锁前对齐到 SkillOrigin。</summary>
        AlignedBeforeLock,

        /// <summary>锁已生效才收到技能：不移动、不追赶，等待解锁或服务器强同步。</summary>
        DeferredWhileLocked
    }

    /// <summary>一次技能激活的视觉处理记录，用于 trace 与验收。</summary>
    public readonly struct VisualAlignmentRecord
    {
        public VisualAlignmentRecord(float visualError, VisualAlignmentKind kind, bool isDeferred)
        {
            VisualError = visualError;
            Kind = kind;
            IsDeferred = isDeferred;
        }

        /// <summary>VisualPosition 与 SkillOrigin 的 XZ 距离。</summary>
        public float VisualError { get; }

        public VisualAlignmentKind Kind { get; }

        public bool IsDeferred { get; }
    }
}
