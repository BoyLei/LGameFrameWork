using System;
using AddressableResources;
using LGameFramework.Core;

namespace LGame.Game.Entities
{
    /// <summary>按服务器实例/AOI 作用域管理服务器下发实体及其表现的会话。</summary>
    /// <remarks>
    /// 实体由 AOI enter/leave 消息创建和退役，不随 Unity 场景加载卸载。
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
        /// <param name="addressResolver">表现地址解析器；为 null 时不校验地址。</param>
        /// <exception cref="ArgumentOutOfRangeException">实例 ID 为 0。</exception>
        public AoiSession(
            long instanceId,
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null)
            : base(resources, recycleFactory, addressResolver)
        {
            if (instanceId == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(instanceId), "Instance ID 0 is reserved.");
            }

            InstanceId = instanceId;
        }
    }
}
