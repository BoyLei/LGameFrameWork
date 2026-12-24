using System;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>借出尚未激活的资源根，避免 FX 装配和显隐判断前出现首帧。</summary>
    internal interface IFxResourceLoader
    {
        /// <summary>交付可能同步；null 表示失败。返回取消在途请求的动作；无在途操作可返回 null。</summary>
        Action Borrow(string address, Action<FxResourceLease> onDelivered);
    }

    /// <summary>拥有一个原资源归还凭证。Dispose 可重复，不重复向资源服务归还。</summary>
    internal sealed class FxResourceLease : IDisposable
    {
        private Action release;

        internal FxResourceLease(GameObject root, Action release)
        {
            Root = root;
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        internal GameObject Root { get; }

        public void Dispose()
        {
            Action returnResource = release;
            release = null;
            returnResource?.Invoke();
        }
    }
}
