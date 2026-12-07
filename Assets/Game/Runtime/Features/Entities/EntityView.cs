using System;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 挂在表现 Prefab 上，接收实体绑定数据并同步表现位置。
    /// </summary>
    /// <remarks>不持有逻辑实体引用；绑定与解绑由实体模型 View 驱动。</remarks>
    public sealed class EntityView : MonoBehaviour
    {
        private long entityId;
        private bool isBound;

        /// <summary>当前绑定的实体 ID；未绑定时为 0。</summary>
        public long EntityId => entityId;

        /// <summary>是否已绑定到实体。</summary>
        public bool IsBound => isBound;

        /// <summary>绑定到实体并应用表现位置。</summary>
        /// <param name="binding">实体 ID、Prefab 地址和表现位置。</param>
        /// <exception cref="InvalidOperationException">已经绑定到实体。</exception>
        public void Bind(EntityViewBinding binding)
        {
            if (isBound)
            {
                throw new InvalidOperationException("The view is already bound.");
            }

            entityId = binding.EntityId;
            isBound = true;
            transform.position = binding.Position;
        }

        /// <summary>清除绑定状态，不销毁自身。</summary>
        public void Unbind()
        {
            entityId = 0;
            isBound = false;
        }
    }
}
