#nullable enable
namespace LGame.Game.Views.Motion
{
    /// <summary>视觉校正策略（实现计划 §6 的 CorrectionPolicy）。</summary>
    public enum CorrectionPolicy
    {
        /// <summary>无偏移：普通移动时 VisualPosition 直接等于 ClientPosition。</summary>
        None,

        /// <summary>按时间指数衰减小偏移。</summary>
        Smooth,

        /// <summary>按固定速度追赶中等偏移。</summary>
        CatchUp,

        /// <summary>瞬时对齐。</summary>
        Snap,

        /// <summary>锁期间冻结：不追赶、不平滑。</summary>
        Freeze
    }
}
