#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 面向表现层的移动模式（设计 §8.3 的 MoveMode）。
    /// 本原型只建模移动仲裁需要的模式；Dead 未建模（见 REPORT 未实现项）。
    /// </summary>
    public enum MoveMode
    {
        Idle,
        Joystick,
        Path,
        Skill,
        Forced
    }
}
