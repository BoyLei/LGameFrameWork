using System;

namespace LGame.Game.Entities
{
    /// <summary>提供可独立于空间挂载的实时显隐状态；移除后保留最后一次状态供在途请求处理。</summary>
    internal sealed class FxVisibilitySource
    {
        internal event Action Changed;
        internal bool IsHidden { get; private set; }
        internal bool IsDead { get; private set; }
        internal bool IsRemoved { get; private set; }

        internal void SetState(bool isHidden, bool isDead)
        {
            if (IsRemoved)
            {
                throw new InvalidOperationException("The FX visibility source has been removed.");
            }

            if (IsHidden != isHidden || IsDead != isDead)
            {
                IsHidden = isHidden;
                IsDead = isDead;
                Changed?.Invoke();
            }
        }

        internal void Remove()
        {
            if (!IsRemoved)
            {
                IsRemoved = true;
                Action changed = Changed;
                Changed = null;
                changed?.Invoke();
            }
        }
    }
}
