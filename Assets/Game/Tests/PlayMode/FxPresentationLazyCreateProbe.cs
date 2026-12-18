using System;
using UnityEngine;

namespace LGame.Game.Tests
{
    /// <summary>在模型首次激活时进入会话，验证表现对象的同步懒创建。</summary>
    public sealed class FxPresentationLazyCreateProbe : MonoBehaviour
    {
        internal static Action Activated;

        private void OnEnable()
        {
            Activated?.Invoke();
        }
    }
}
