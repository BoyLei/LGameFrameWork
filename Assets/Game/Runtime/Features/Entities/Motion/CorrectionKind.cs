#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 逻辑层通知视觉层的校正意图。MovementController 不读 VisualPosition，
    /// 只告诉 ViewSync「ClientPosition 因何种原因改变」，由 ViewSync 自己决定视觉策略。
    /// </summary>
    public enum CorrectionKind
    {
        /// <summary>实体初始放置或 AOI 首次进入，视觉直接对齐。</summary>
        InitialPlacement,

        /// <summary>普通服务器状态坐标校正（无时间戳，最新值覆盖旧值）。</summary>
        ServerCorrection,

        /// <summary>强同步：权威纠错。</summary>
        StrongSync,

        /// <summary>闪现等瞬时位移。</summary>
        Teleport
    }
}
