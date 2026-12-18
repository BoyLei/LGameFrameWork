using System;
using AddressableResources;
using LGame.Game.Views;
using LGameFramework.Core;

namespace LGame.Game.Entities
{
    /// <summary>按场景或区块管理客户端创建内容实体的会话。</summary>
    /// <remarks>
    /// 只管理生命周期与场景内容绑定的实体，例如交互物、环境 NPC 和道具；
    /// 服务器 AOI 实体和主角分别归 <see cref="AoiSession"/> 与 <see cref="PlayerSession"/>。
    /// </remarks>
    public sealed class SceneContentSession : EntitySession
    {
        /// <summary>场景或区块的稳定 key。</summary>
        public string SceneKey { get; }

        /// <summary>使用场景 key 和宿主共享服务创建场景内容会话。</summary>
        /// <param name="sceneKey">场景或区块的稳定 key，不能为空。</param>
        /// <param name="resources">宿主已初始化的共享资源服务。</param>
        /// <param name="recycleFactory">宿主已初始化的共享回收工厂。</param>
        /// <param name="addressResolver">表现地址解析器；纯逻辑会话可不传，请求表现时必须提供。</param>
        /// <param name="fx">运行上下文共享的播放器。</param>
        /// <exception cref="ArgumentException">场景 key 为空。</exception>
        public SceneContentSession(
            string sceneKey,
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null, FxPlayer fx = null)
            : base(resources, recycleFactory, addressResolver, fx)
        {
            if (string.IsNullOrWhiteSpace(sceneKey))
            {
                throw new ArgumentException("Scene key is required.", nameof(sceneKey));
            }

            SceneKey = sceneKey;
        }
    }
}
