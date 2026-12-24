using System;
using System.Collections.Generic;

namespace LGame.Game.Entities
{
    /// <summary>提供同步的实体表现地址查询，并可整体启用或关闭地址校验。</summary>
    /// <remarks>仅限 Unity 主线程使用。地址比较区分大小写，与 Addressables 地址保持一致。</remarks>
    public sealed class EntityViewAddressCatalog
    {
        private readonly HashSet<string> addresses;

        /// <summary>创建地址清单。</summary>
        /// <param name="isEnabled">关闭时 <see cref="Contains"/> 始终返回 true，不拦截请求。</param>
        /// <param name="addresses">可加载的地址集合；为空表示没有登记任何地址。</param>
        public EntityViewAddressCatalog(bool isEnabled, IEnumerable<string> addresses)
        {
            IsEnabled = isEnabled;
            this.addresses = new HashSet<string>(
                addresses ?? throw new ArgumentNullException(nameof(addresses)),
                StringComparer.Ordinal);
        }

        /// <summary>是否启用地址校验。</summary>
        public bool IsEnabled { get; }

        /// <summary>判断地址是否在清单中；校验关闭时始终返回 true。</summary>
        public bool Contains(string address)
        {
            return !IsEnabled || (!string.IsNullOrWhiteSpace(address) && addresses.Contains(address));
        }
    }
}
