#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 逻辑层到视觉层的单向校正通道。MovementController 通过它表达校正意图，
    /// 不读 VisualPosition，也不引用任何表现类型；ViewSync 实现它并自己决定视觉策略。
    /// </summary>
    public interface IVisualCorrectionSink
    {
        /// <summary>ClientPosition 因校正而改变，视觉需要吸收误差。</summary>
        void NotifyCorrection(CorrectionKind kind, Vec3 newClientPosition);

        /// <summary>技能激活：ClientPosition 已写成 SkillOrigin 的 XZ，视觉按误差阈值决定是否对齐。</summary>
        void NotifySkillActivation(Vec3 skillOrigin);

        /// <summary>技能在锁已生效时到达：不做任何位移或视觉追赶，只记录降级。</summary>
        void NotifySkillActivationDeferred(Vec3 skillOrigin);

        /// <summary>锁即将开始：按阈值做锁前对齐，随后冻结视觉。</summary>
        void NotifyLockStarting();

        void SetFrozen(bool frozen);

        void Reset();
    }
}
