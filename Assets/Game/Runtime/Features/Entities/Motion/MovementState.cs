#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 仲裁状态（设计 §8.6.8）。Normal 之外的三个状态都会挂起普通移动，
    /// 期间位移类消息只进 pending。
    /// </summary>
    public enum MovementState
    {
        Normal,
        SkillActivation,
        Locked,
        Forced
    }
}
