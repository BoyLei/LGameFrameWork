namespace LGame.Game.Animations
{
    /// <summary>仅负责当前模型的动画输出，不决定技能、移动或网络规则。</summary>
    public interface IAnimationBackend
    {
        /// <summary>没有动作覆盖时，更新可见的基础运动。</summary>
        void PlayBase(BaseMotion motion);

        /// <summary>
        /// 立即选中动作并从当前已经混出的姿态融合。
        /// 融合时长为 0 时硬切。资源不可用时返回 false，保持已有播放。
        /// 后端回调使用此句柄，不按片段键识别播放。
        /// </summary>
        bool TryCrossFadeAction(AnimationRequest request, ActionHandle handle);

        /// <summary>从当前动作过渡到最近一次基础运动状态。</summary>
        void ReturnToBase(BaseMotion motion, float blendSeconds);
    }
}
