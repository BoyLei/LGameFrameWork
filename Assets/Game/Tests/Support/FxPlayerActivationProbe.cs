using System;
using UnityEngine;

namespace LGame.Game.Tests
{
    /// <summary>在隔离 EditMode 样本内记录真实的启用回调，区分借到资源与首次激活。</summary>
    [ExecuteAlways]
    public sealed class FxPlayerActivationProbe : MonoBehaviour
    {
        public int EnableCount { get; private set; }
        public Action Enabled { get; set; }

        private void OnEnable()
        {
            EnableCount++;
            Enabled?.Invoke();
        }
    }
}
