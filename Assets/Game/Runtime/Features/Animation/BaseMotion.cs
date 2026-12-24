using System;

namespace LGame.Game.Animations
{
    public enum LocomotionState
    {
        Idle,
        Move
    }

    /// <summary>表现层运动快照，不写实体位置或速度。</summary>
    public readonly struct BaseMotion
    {
        public LocomotionState State { get; }
        public float Speed { get; }

        public BaseMotion(LocomotionState state, float speed)
        {
            if (state != LocomotionState.Idle && state != LocomotionState.Move)
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            if (!AnimationRequest.IsNonnegativeFinite(speed))
            {
                throw new ArgumentOutOfRangeException(nameof(speed));
            }

            State = state;
            Speed = speed;
        }
    }
}
