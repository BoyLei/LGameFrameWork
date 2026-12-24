using System;

namespace LGame.Game.Animations
{
    /// <summary>标识一次动作而非一个动画资源。</summary>
    public readonly struct ActionHandle : IEquatable<ActionHandle>
    {
        private readonly long id;

        internal ActionHandle(long id) => this.id = id;

        public bool IsValid => id != 0;
        public bool Equals(ActionHandle other) => id == other.id;
        public override bool Equals(object obj) => obj is ActionHandle other && Equals(other);
        public override int GetHashCode() => id.GetHashCode();
    }
}
