using System;

namespace LGame.Game.Entities
{
    /// <summary>在创建表现前解析可加载地址，必要时按实体类型回退到保底地址。</summary>
    /// <remarks>仅限 Unity 主线程使用。解析失败时不创建 View，逻辑实体保持活动。</remarks>
    public sealed class EntityViewAddressResolver
    {
        private readonly EntityViewAddressCatalog catalog;
        private readonly EntityViewFallbackTable fallbacks;

        /// <summary>创建解析器。</summary>
        /// <param name="catalog">可加载地址清单。</param>
        /// <param name="fallbacks">实体类型到保底地址的映射；可以为 null。</param>
        public EntityViewAddressResolver(
            EntityViewAddressCatalog catalog, EntityViewFallbackTable fallbacks = null)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.fallbacks = fallbacks;
        }

        /// <summary>解析请求地址；主地址不可用时按实体类型尝试保底地址。</summary>
        /// <param name="entityType">实体具体类型，用于选择保底地址。</param>
        /// <param name="requestedAddress">调用方请求的稳定地址。</param>
        /// <returns>清单中存在的地址；校验关闭时返回原地址。</returns>
        /// <exception cref="InvalidOperationException">主地址和保底地址都不在清单中。</exception>
        public string Resolve(Type entityType, string requestedAddress)
        {
            if (entityType == null)
            {
                throw new ArgumentNullException(nameof(entityType));
            }

            if (string.IsNullOrWhiteSpace(requestedAddress))
            {
                throw new ArgumentException("Address is required.", nameof(requestedAddress));
            }

            if (!catalog.IsEnabled || catalog.Contains(requestedAddress))
            {
                return requestedAddress;
            }

            if (fallbacks != null && fallbacks.TryGet(entityType, out string fallbackAddress) &&
                catalog.Contains(fallbackAddress))
            {
                return fallbackAddress;
            }

            throw new InvalidOperationException(
                "No loadable view address for entity type " + entityType.Name + ": " + requestedAddress);
        }
    }
}
