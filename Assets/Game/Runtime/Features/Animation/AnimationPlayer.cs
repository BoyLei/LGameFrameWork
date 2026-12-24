using System;
using System.Threading;

namespace LGame.Game.Animations
{
    /// <summary>每个角色表现一个实例，仅从表现线程调用。</summary>
    public sealed class AnimationPlayer
    {
        private static long nextActionId;
        private readonly IAnimationBackend backend;
        private BaseMotion baseMotion;
        private ActionHandle currentAction;

        public AnimationPlayer(IAnimationBackend backend)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            backend.PlayBase(baseMotion);
        }

        public void SetBaseMotion(BaseMotion motion)
        {
            if (baseMotion.State == motion.State && baseMotion.Speed == motion.Speed)
            {
                return;
            }

            baseMotion = motion;
            if (!currentAction.IsValid)
            {
                backend.PlayBase(baseMotion);
            }
        }

        /// <summary>当次调用就向后端发出切入请求；片段未就绪时返回空句柄并保留旧动作。</summary>
        public ActionHandle PlayAction(AnimationRequest request)
        {
            if (request.Key == null)
            {
                return default;
            }

            // 后端可能同步完成。先登记身份，再通知后端，旧请求不能覆盖新动作。
            var handle = new ActionHandle(Interlocked.Increment(ref nextActionId));
            ActionHandle previous = currentAction;
            currentAction = handle;
            try
            {
                if (backend.TryCrossFadeAction(request, handle))
                {
                    return handle;
                }
            }
            catch
            {
                RestoreIfCurrent(handle, previous);
                throw;
            }

            RestoreIfCurrent(handle, previous);
            return default;
        }

        /// <summary>只结束当前匹配的播放，返回此时最近的基础状态。</summary>
        public bool EndAction(ActionHandle handle, float blendSeconds = 0f)
        {
            if (!handle.IsValid || !currentAction.Equals(handle))
            {
                return false;
            }

            if (!AnimationRequest.IsNonnegativeFinite(blendSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(blendSeconds));
            }

            currentAction = default;
            backend.ReturnToBase(baseMotion, blendSeconds);
            return true;
        }

        private void RestoreIfCurrent(ActionHandle failed, ActionHandle previous)
        {
            if (currentAction.Equals(failed))
            {
                currentAction = previous;
            }
        }
    }
}
