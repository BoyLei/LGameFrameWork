using System;
using AddressableResources;
using LGame.Game.Views;
using LGameFramework.Core;

namespace LGame.Game.Entities
{
    /// <summary>按服务器实例/AOI 作用域管理服务器下发实体及其表现的会话。</summary>
    /// <remarks>
    /// 客户端出入视野使用可见性入口，保留表现；服务器明确移除实体才进入退役。
    /// 场景卸载但实体仍存活时，只释放并重建 View，不调用 TryRelease。
    /// </remarks>
    public sealed class AoiSession : EntitySession
    {
        /// <summary>服务器实例或 AOI 作用域 ID；0 保留给未初始化。</summary>
        public long InstanceId { get; }

        /// <summary>使用服务器实例 ID 和宿主共享服务创建 AOI 会话。</summary>
        /// <param name="instanceId">服务器实例或 AOI 作用域 ID，不能为 0。</param>
        /// <param name="resources">宿主已初始化的共享资源服务。</param>
        /// <param name="recycleFactory">宿主已初始化的共享回收工厂。</param>
        /// <param name="addressResolver">表现地址解析器；纯逻辑会话可不传，请求表现时必须提供。</param>
        /// <param name="fx">运行上下文共享的播放器。</param>
        /// <exception cref="ArgumentOutOfRangeException">实例 ID 为 0。</exception>
        public AoiSession(
            long instanceId,
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null, FxPlayer fx = null)
            : base(resources, recycleFactory, addressResolver, fx)
        {
            if (instanceId == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(instanceId), "Instance ID 0 is reserved.");
            }

            InstanceId = instanceId;
        }

        /// <summary>更新已存在表现的客户端视野，不释放 View 或逻辑实体。</summary>
        public bool SetViewAoiVisible(long entityId, bool visible)
        {
            if (!TryGetPresentation(entityId, out EntityPresentation presentation))
            {
                return false;
            }

            presentation.Aoi.SetVisible(visible);
            return true;
        }
    }
}
