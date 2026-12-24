#nullable enable
namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// 技能释放消息：所有移动消息中只有它带释放时间和释放坐标。
    /// Origin 是 SkillOrigin（XZ 权威，Y 由地形决定），不是 ClientPosition。
    /// </summary>
    public readonly struct SkillCastMessage
    {
        public SkillCastMessage(int skillId, float castTime, Vec3 origin, float duration, bool appliesLock)
        {
            SkillId = skillId;
            CastTime = castTime;
            Origin = origin;
            Duration = duration;
            AppliesLock = appliesLock;
        }

        public int SkillId { get; }

        /// <summary>服务器释放时间。本原型只记录，不做时间轴 seek（见 REPORT 未实现项）。</summary>
        public float CastTime { get; }

        public Vec3 Origin { get; }

        public float Duration { get; }

        /// <summary>技能是否自带原子锁；锁也可能作为独立状态消息随后到达。</summary>
        public bool AppliesLock { get; }
    }
}
