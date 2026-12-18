using AddressableResources;
using LGame.Game.Views;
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
        /// <param name="addressResolver">表现地址解析器；纯逻辑会话可不传，请求表现时必须提供。</param>
        /// <param name="fx">运行上下文共享的播放器。</param>
        public PlayerSession(
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null, FxPlayer fx = null)
            : base(resources, recycleFactory, addressResolver, fx)
        {
        }
    }
}
