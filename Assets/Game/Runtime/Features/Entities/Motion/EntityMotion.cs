#nullable enable
using System;

namespace LGame.Game.Entities.Motion
{
    /// <summary>
    /// ClientPosition 写者令牌。令牌只能由 MovementController 的私有嵌套类实现，
    /// 因此其它类型即使能调用 <see cref="EntityMotion.ApplyClientPosition"/> 也无法通过校验。
    /// </summary>
    public interface IClientPositionWriter
    {
    }

    /// <summary>
    /// 实体持有的运动状态（设计 §5.5 / §8.3 的位置分层）：
    /// ServerPosition 由状态同步入口写，SkillOrigin 由技能消息写，
    /// ClientPosition 只接受 MovementController 的写者令牌，
    /// 视觉位置（VisualPosition / VisualOffset）不在这里，由 ViewSync 持有。
    /// </summary>
    public sealed class EntityMotion
    {
        private IClientPositionWriter? clientPositionWriter;
        private Vec3 serverPosition;
        private Vec3 clientPosition;
        private Vec3 lastSkillOrigin;
        private bool hasServerPosition;
        private bool hasSkillOrigin;
        private MoveMode moveMode;

        /// <summary>服务器状态同步下发的权威位置，通常只有 XZ 可信。</summary>
        public Vec3 ServerPosition => serverPosition;

        public bool HasServerPosition => hasServerPosition;

        /// <summary>客户端模拟结果；XZ 来自移动，Y 来自地形。唯一写者是 MovementController。</summary>
        public Vec3 ClientPosition => clientPosition;

        /// <summary>最近一次技能消息携带的施法坐标（事件值，不混进连续快照）。</summary>
        public Vec3 LastSkillOrigin => lastSkillOrigin;

        public bool HasSkillOrigin => hasSkillOrigin;

        public MoveMode MoveMode => moveMode;

        public long ClientPositionWriteCount { get; private set; }

        internal void BindClientPositionWriter(IClientPositionWriter writer)
        {
            if (writer == null)
            {
                throw new ArgumentNullException(nameof(writer));
            }

            if (clientPositionWriter != null)
            {
                throw new InvalidOperationException("ClientPosition 写者已绑定，禁止绑定第二个写者。");
            }

            clientPositionWriter = writer;
        }

        internal void ApplyClientPosition(Vec3 value, IClientPositionWriter writer)
        {
            if (!ReferenceEquals(writer, clientPositionWriter))
            {
                throw new InvalidOperationException("ClientPosition 只能由 MovementController 写入。");
            }

            clientPosition = value;
            ClientPositionWriteCount++;
        }

        internal void ApplyServerPosition(Vec3 value)
        {
            serverPosition = value;
            hasServerPosition = true;
        }

        internal void ApplySkillOrigin(Vec3 value)
        {
            lastSkillOrigin = value;
            hasSkillOrigin = true;
        }

        internal void ApplyMoveMode(MoveMode value) => moveMode = value;

        /// <summary>池化重置时清空权威侧状态；ClientPosition 由 MovementController 重新写入。</summary>
        internal void ResetAuthoritativeState()
        {
            serverPosition = Vec3.Zero;
            hasServerPosition = false;
            lastSkillOrigin = Vec3.Zero;
            hasSkillOrigin = false;
            moveMode = MoveMode.Idle;
        }
    }
}
