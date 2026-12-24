using System;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>
    /// 位于表现实例根节点，接收表现位置并维护本地绑定状态。
    /// </summary>
    /// <remarks>
    /// 源 Prefab 可不预挂；绑定加载会在实例上补齐。本组件不持有实体，也不负责可见性。
    /// </remarks>
    public sealed class ViewMonoComponent : MonoBehaviour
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
