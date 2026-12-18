using System;
using System.Collections.Generic;
using Animancer;
using LGame.Game.Entities.Motion;
using LGame.Game.Views;
using UnityEngine;

namespace LGame.Game.Animations
{
    /// <summary>角色模型根节点上的动画装配。只为已绑定并激活的 View 接管表现。</summary>
    [DisallowMultipleComponent]
    public sealed class ModelAnimationBinding : MonoBehaviour
    {
        [Serializable]
        private struct ActionClip
        {
            public string Key;
            public AnimationClip Clip;
        }

        [SerializeField] private AnimancerComponent animancer;
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip move;
        [SerializeField, Min(0f)] private float baseBlendSeconds = 0.1f;
        [SerializeField, Min(0.001f)] private float moveReferenceSpeed = 3f;
        [SerializeField] private ActionClip[] actions = Array.Empty<ActionClip>();

        private readonly Dictionary<string, AnimationClip> actionClips =
            new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
        private AnimationPlayer player;
        private AnimancerProBackend backend;

        public bool IsReady => player != null;

        private void OnEnable()
        {
            var view = GetComponent<ViewMonoComponent>();
            if (view == null || !view.IsBound)
            {
                // 此组件不接管预览、普通场景模型，以及资源池里的未绑定对象。
                return;
            }

            if (animancer == null || animancer.Animator == null || idle == null || move == null ||
                !IsNonnegativeFinite(baseBlendSeconds) || !IsNonnegativeFinite(moveReferenceSpeed) ||
                moveReferenceSpeed <= 0f)
            {
                Debug.LogWarning("角色动画绑定缺少 Animancer、基础动画或有效的播放配置。", this);
                return;
            }

            actionClips.Clear();
            foreach (ActionClip action in actions ?? Array.Empty<ActionClip>())
            {
                if (string.IsNullOrWhiteSpace(action.Key) || action.Clip == null)
                {
                    continue;
                }

                if (actionClips.ContainsKey(action.Key))
                {
                    Debug.LogWarning($"角色动画绑定存在重复的动作键：{action.Key}。", this);
                    return;
                }

                actionClips.Add(action.Key, action.Clip);
            }

            player = AnimancerProBackend.CreatePlayer(animancer, idle, move, ResolveAction,
                baseBlendSeconds, moveReferenceSpeed, out backend);
        }

        private void OnDisable()
        {
            backend?.DetachCallbacks();
            backend = null;
            player = null;
        }

        /// <summary>读普通运动模式，不采样位置差，不映射尚未定规则的技能／强制位移或冻结。</summary>
        public bool ApplyMotion(MotionSnapshot snapshot, float speed)
        {
            if (player == null || snapshot.IsLocked)
            {
                return false;
            }

            switch (snapshot.MoveMode)
            {
                case MoveMode.Idle:
                    player.SetBaseMotion(default);
                    return true;
                case MoveMode.Joystick:
                case MoveMode.Path:
                    player.SetBaseMotion(new BaseMotion(LocomotionState.Move, speed));
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>为未来的动作调用保留入口；此组件不自己注册技能事件。</summary>
        public ActionHandle PlayAction(AnimationRequest request) => player == null ? default : player.PlayAction(request);

        public bool EndAction(ActionHandle handle, float blendSeconds = 0f) =>
            player != null && player.EndAction(handle, blendSeconds);

        private static bool IsNonnegativeFinite(float value) => value >= 0f && !float.IsInfinity(value);

        private AnimationClip ResolveAction(string key) => actionClips.TryGetValue(key, out AnimationClip clip) ? clip : null;
    }
}
