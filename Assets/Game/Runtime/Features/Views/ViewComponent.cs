using System;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>
    /// 挂在表现 Prefab 上，接收表现位置并维护本地绑定状态的通用组件。
    /// </summary>
    /// <remarks>
    /// 不持有实体、绑定数据或实体 ID；具体托管 View 在实例就绪后驱动它。
    /// </remarks>
    public sealed class ViewComponent : MonoBehaviour
    {
        private bool isBound;

        /// <summary>是否已绑定到一次表现位置。</summary>
        public bool IsBound => isBound;

        /// <summary>绑定到表现位置。</summary>
        /// <param name="position">表现使用的世界位置。</param>
        /// <exception cref="InvalidOperationException">已经绑定。</exception>
        public void Bind(Vector3 position)
        {
            if (isBound)
            {
                throw new InvalidOperationException("The view is already bound.");
            }

            isBound = true;
            transform.position = position;
        }

        /// <summary>清除绑定状态，不销毁自身。</summary>
        public void Unbind()
        {
            isBound = false;
        }
    }
}
