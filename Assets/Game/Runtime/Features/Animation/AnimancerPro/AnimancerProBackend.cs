using System;
using Animancer;
using UnityEngine;

namespace LGame.Game.Animations
{
    /// <summary>把单个模型的动画请求接到 Animancer Pro；不依赖技能、位移或资源加载。</summary>
    public sealed class AnimancerProBackend : IAnimationBackend
    {
        private readonly AnimancerComponent animancer;
        private readonly AnimationClip idle;
        private readonly AnimationClip move;
        private readonly Func<string, AnimationClip> resolveAction;
        private readonly float baseBlendSeconds;
        private readonly float moveReferenceSpeed;
        private readonly Action<ActionHandle> onActionEnded;
        private AnimancerState activeAction;
        private ActionHandle actionHandle;

        private AnimancerProBackend(AnimancerComponent animancer, AnimationClip idle, AnimationClip move,
            Func<string, AnimationClip> resolveAction, float baseBlendSeconds, float moveReferenceSpeed,
            Action<ActionHandle> onActionEnded)
        {
            if (animancer == null || animancer.Animator == null)
            {
                throw new ArgumentException("Animancer and its model Animator must already be bound.", nameof(animancer));
            }

            if (idle == null || move == null)
            {
                throw new ArgumentException("Both base clips are required.");
            }

            if (!IsFinite(baseBlendSeconds) || baseBlendSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(baseBlendSeconds));
            }

            if (!IsFinite(moveReferenceSpeed) || moveReferenceSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(moveReferenceSpeed));
            }

            this.animancer = animancer;
            this.idle = idle;
            this.move = move;
            this.resolveAction = resolveAction ?? throw new ArgumentNullException(nameof(resolveAction));
            this.baseBlendSeconds = baseBlendSeconds;
            this.moveReferenceSpeed = moveReferenceSpeed;
            this.onActionEnded = onActionEnded;
        }

        /// <summary>为已交付、专用于本角色的模型创建一个播放器。不读取或修改 Root Motion 设置。</summary>
        public static AnimationPlayer CreatePlayer(AnimancerComponent animancer, AnimationClip idle,
            AnimationClip move, Func<string, AnimationClip> resolveAction, float baseBlendSeconds, float moveReferenceSpeed)
            => CreatePlayer(animancer, idle, move, resolveAction, baseBlendSeconds, moveReferenceSpeed, out _);

        internal static AnimationPlayer CreatePlayer(AnimancerComponent animancer, AnimationClip idle,
            AnimationClip move, Func<string, AnimationClip> resolveAction, float baseBlendSeconds,
            float moveReferenceSpeed, out AnimancerProBackend backend)
        {
            AnimationPlayer player = null;
            backend = new AnimancerProBackend(animancer, idle, move, resolveAction, baseBlendSeconds,
                moveReferenceSpeed, handle => player.EndAction(handle, baseBlendSeconds));
            player = new AnimationPlayer(backend);
            return player;
        }

        /// <summary>模型失活时解除旧动作回调，不替换模型或修改资源。</summary>
        internal void DetachCallbacks() => ForgetAction();

        public void PlayBase(BaseMotion motion) => PlayBase(motion, baseBlendSeconds);

        public void ReturnToBase(BaseMotion motion, float blendSeconds)
        {
            ForgetAction();
            PlayBase(motion, blendSeconds);
        }

        public bool TryCrossFadeAction(AnimationRequest request, ActionHandle handle)
        {
            AnimationClip clip = resolveAction(request.Key);
            if (clip == null || (!clip.isLooping && request.SampleOffsetSeconds >= clip.length))
            {
                return false;
            }

            ForgetAction();
            // FromStart 在旧播仍有权重时取一个零权重的状态，同时支持同一个片段接管自己。
            AnimancerState state = animancer.Play(clip, request.BlendSeconds, FadeMode.FromStart);
            state.Time = request.SampleOffsetSeconds;
            state.Speed = request.Speed;
            activeAction = state;
            actionHandle = handle;
            if (!clip.isLooping)
            {
                state.Events.OnEnd = () =>
                {
                    if (!ReferenceEquals(activeAction, state) || !actionHandle.Equals(handle))
                    {
                        return;
                    }

                    ForgetAction();
                    onActionEnded(handle);
                };
            }

            return true;
        }

        private void PlayBase(BaseMotion motion, float blendSeconds)
        {
            bool moving = motion.State == LocomotionState.Move;
            AnimationClip clip = moving ? move : idle;
            AnimancerState state = animancer.Play(clip, blendSeconds, FadeMode.FixedDuration);
            state.Speed = moving ? motion.Speed / moveReferenceSpeed : 1f;
        }

        private void ForgetAction()
        {
            AnimancerState previous = activeAction;
            activeAction = null;
            actionHandle = default;
            if (previous != null && previous.HasEvents)
            {
                previous.Events.OnEnd = null;
            }
        }

        private static bool IsFinite(float number) => !float.IsNaN(number) && !float.IsInfinity(number);
    }
}
