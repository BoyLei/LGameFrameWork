using AddressableResources;
using LGameFramework.Core;

namespace LGame.Game.Entities
{
    /// <summary>常驻主角实体及其主模型表现的生命周期作用域。</summary>
    /// <remarks>
    /// 由 <see cref="SessionManager"/> 创建并持有。登录到退出期间存在，
    /// 不随场景内容或 AOI 作用域关闭；主角的 View 可按场景需要单独释放和重建。
    /// </remarks>
    public sealed class PlayerSession : EntitySession
    {
        /// <summary>使用宿主共享的资源服务和回收工厂创建玩家会话。</summary>
        /// <param name="resources">宿主已初始化的共享资源服务。</param>
        /// <param name="recycleFactory">宿主已初始化的共享回收工厂。</param>
        /// <param name="addressResolver">表现地址解析器；为 null 时不校验地址。</param>
        public PlayerSession(
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null)
            : base(resources, recycleFactory, addressResolver)
        {
        }
    }
}
