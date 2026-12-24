using System;

namespace LGame.Game.Entities
{
    /// <summary>在实体进入视野时读取当前主模型地址，必要时按实体类型回退到保底地址。</summary>
    /// <remarks>仅限 Unity 主线程使用。解析失败时不创建 View，逻辑实体保持活动。</remarks>
    public sealed class EntityViewAddressResolver
    {
        private readonly Func<long, string> getCurrentAddress;
        private readonly EntityViewAddressCatalog catalog;
        private readonly EntityViewFallbackTable fallbacks;

        /// <summary>注入按实体 ID 查询当前模型的表现侧数据源，不预取或缓存模型地址。</summary>
        /// <param name="getCurrentAddress">同步只读查询，不加载资源或回调会话。</param>
        /// <param name="catalog">可选地址清单；未提供或关闭时不校验地址是否在清单内。</param>
        /// <param name="fallbacks">可选保底表，仅在清单校验未命中时使用。</param>
        public EntityViewAddressResolver(
            Func<long, string> getCurrentAddress,
            EntityViewAddressCatalog catalog = null,
            EntityViewFallbackTable fallbacks = null)
        {
            this.getCurrentAddress = getCurrentAddress ?? throw new ArgumentNullException(nameof(getCurrentAddress));
            this.catalog = catalog;
            this.fallbacks = fallbacks;
        }

        /// <summary>按运行时 ID 获取实例当前地址，具体实体类型只用于保底。</summary>
        public string Resolve(long entityId, Type entityType)
        {
            if (entityType == null)
            {
                throw new ArgumentNullException(nameof(entityType));
            }

            string requestedAddress = getCurrentAddress(entityId);
            if (string.IsNullOrWhiteSpace(requestedAddress))
            {
                throw new InvalidOperationException($"No current model address for entity {entityId}.");
            }

            if (catalog == null || !catalog.IsEnabled || catalog.Contains(requestedAddress))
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
