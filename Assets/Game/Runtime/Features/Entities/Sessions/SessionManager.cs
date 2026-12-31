using System;
using System.Collections.Generic;
using AddressableResources;
using LGame.Game.Views;
using LGameFramework.Core;
using UnityEngine.SceneManagement;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 管理游戏内所有实体会话，并协调玩家、AOI 与场景内容三类作用域。
    /// </summary>
    /// <remarks>
    /// 由业务宿主创建并持有，仅限 Unity 主线程使用。管理器只引用宿主共享的
    /// <see cref="ResourceManager"/> 和 <see cref="RecycleFactory"/>，不负责关闭它们。
    /// 实体 ID 由调用方保证全局唯一；本类按 ID 跨会话查询，不生成或改写 ID。
    /// 场景加载、AOI 消息和玩法逻辑不在本类内，由各自系统创建和关闭对应会话。
    /// </remarks>
    public sealed partial class SessionManager
    {
        private readonly ResourceManager resources;
        private readonly RecycleFactory recycleFactory;
        private readonly EntityViewAddressResolver addressResolver;
        private readonly Dictionary<long, AoiSession> aoiSessions = new Dictionary<long, AoiSession>();
        private readonly Dictionary<string, SceneContentSession> sceneContentSessions =
            new Dictionary<string, SceneContentSession>();

        private readonly Dictionary<SceneContentSession, FxPlayer.WorldSceneScope> sceneFxScopes =
            new Dictionary<SceneContentSession, FxPlayer.WorldSceneScope>();

        private bool isClosed;

        /// <summary>创建会话管理器，并建立常驻的玩家会话。</summary>
        /// <param name="resources">宿主已初始化的共享资源服务；管理器不负责关闭。</param>
        /// <param name="recycleFactory">宿主已初始化的共享回收工厂；管理器不负责关闭。</param>
        /// <param name="addressResolver">表现地址解析器；纯逻辑会话可不传，请求表现时必须提供。</param>
        /// <param name="pauseParticlesOutsideAoi">本游戏会话的随身粒子在 AOI 外是否暂停；默认暂停。</param>
        public SessionManager(
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null,
            bool pauseParticlesOutsideAoi = true)
            : this(resources, recycleFactory, addressResolver, ReadFxTime,
                pauseParticlesOutsideAoi: pauseParticlesOutsideAoi)
        {
        }

        internal SessionManager(ResourceManager resources, RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver, Func<double> readFxTime, UnityEngine.Transform stagingRoot = null,
            bool pauseParticlesOutsideAoi = true)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.recycleFactory = recycleFactory ?? throw new ArgumentNullException(nameof(recycleFactory));
            this.addressResolver = addressResolver;
            Fx = new FxPlayer(resources, recycleFactory, new AddressableFxResourceLoader(resources), readFxTime, stagingRoot,
                pauseParticlesOutsideAoi);
            Player = new PlayerSession(resources, recycleFactory, addressResolver, Fx);
        }

        // Unity 在当前帧提供此值；资源交付不依赖 Fx.Tick 的调用先后。
        private static double ReadFxTime() => UnityEngine.Time.timeAsDouble;

        /// <summary>常驻的玩家会话；从创建管理器到关闭管理器期间一直存在。</summary>
        public PlayerSession Player { get; }

        /// <summary>同一个运行上下文的玩家、AOI 和场景内容使用同一个播放器。</summary>
        public FxPlayer Fx { get; }

        /// <summary>按服务器实例 ID 创建 AOI 会话。</summary>
        /// <param name="instanceId">服务器实例或 AOI 作用域 ID，不能为 0。</param>
        /// <exception cref="InvalidOperationException">管理器已关闭，或该实例已有会话。</exception>
        /// <exception cref="ArgumentOutOfRangeException">实例 ID 为 0。</exception>
        public AoiSession CreateAoiSession(long instanceId)
        {
            EnsureOpen();
            if (aoiSessions.ContainsKey(instanceId))
            {
                throw new InvalidOperationException("The AOI session already exists for the instance.");
            }

            var session = new AoiSession(instanceId, resources, recycleFactory, addressResolver, Fx);
            aoiSessions.Add(instanceId, session);
            return session;
        }

        /// <summary>按服务器实例 ID 查找 AOI 会话。</summary>
        /// <param name="instanceId">创建时传入的实例 ID。</param>
        /// <param name="session">找到的会话；未找到时为 null。</param>
        public bool TryGetAoiSession(long instanceId, out AoiSession session)
        {
            return aoiSessions.TryGetValue(instanceId, out session);
        }

        /// <summary>关闭并移除指定实例的 AOI 会话。</summary>
        /// <param name="instanceId">创建时传入的实例 ID。</param>
        /// <returns>找到并关闭时返回 true。</returns>
        public bool CloseAoiSession(long instanceId)
        {
            if (!aoiSessions.TryGetValue(instanceId, out AoiSession session))
            {
                return false;
            }

            EnsureSpatialContextCanClose(instanceId);
            aoiSessions.Remove(instanceId);
            try
            {
                CloseSpatialContext(instanceId);
            }
            finally
            {
                session.Close();
            }
            return true;
        }

        /// <summary>按场景/区块 key 创建客户端场景内容会话。</summary>
        /// <param name="sceneKey">场景或区块的稳定 key，不能为空。</param>
        /// <exception cref="InvalidOperationException">管理器已关闭，或该 key 已有会话。</exception>
        /// <exception cref="ArgumentException">场景 key 为空。</exception>
        public SceneContentSession CreateSceneContentSession(string sceneKey)
        {
            EnsureOpen();
            if (string.IsNullOrWhiteSpace(sceneKey))
            {
                throw new ArgumentException("Scene key is required.", nameof(sceneKey));
            }

            if (sceneContentSessions.ContainsKey(sceneKey))
            {
                throw new InvalidOperationException("The scene content session already exists for the key.");
            }

            var session = new SceneContentSession(sceneKey, resources, recycleFactory, addressResolver, Fx);
            sceneContentSessions.Add(sceneKey, session);
            return session;
        }

        /// <summary>按场景/区块 key 查找客户端场景内容会话。</summary>
        /// <param name="sceneKey">创建时传入的场景 key。</param>
        /// <param name="session">找到的会话；未找到时为 null。</param>
        public bool TryGetSceneContentSession(string sceneKey, out SceneContentSession session)
        {
            return sceneContentSessions.TryGetValue(sceneKey, out session);
        }

        /// <summary>为当前场景会话绑定一次已加载的 Unity Scene。后续调用只能使用同一 Scene。</summary>
        public FxPlayer.WorldSceneScope GetSceneWorldFx(SceneContentSession session, Scene unityScene)
        {
            EnsureOpen();
            if (session == null || !sceneContentSessions.TryGetValue(session.SceneKey, out var current) ||
                !ReferenceEquals(current, session))
            {
                throw new ArgumentException("The scene content session is not current.", nameof(session));
            }

            if (!sceneFxScopes.TryGetValue(session, out var scope))
            {
                scope = new FxPlayer.WorldSceneScope(Fx, unityScene);
                sceneFxScopes.Add(session, scope);
            }
            else if (!scope.Owns(unityScene))
            {
                throw new InvalidOperationException("The content session already belongs to a different or closed Scene.");
            }

            return scope;
        }

        private void CloseSceneWorldFx(SceneContentSession session)
        {
            if (sceneFxScopes.TryGetValue(session, out var scope))
            {
                sceneFxScopes.Remove(session);
                scope.Close();
            }
        }

        /// <summary>关闭并移除指定 key 的场景内容会话。</summary>
        /// <param name="sceneKey">创建时传入的场景 key。</param>
        /// <returns>找到并关闭时返回 true。</returns>
        public bool CloseSceneContentSession(string sceneKey)
        {
            if (!sceneContentSessions.TryGetValue(sceneKey, out SceneContentSession session))
            {
                return false;
            }

            StageSpatialSceneClose(session);
            sceneContentSessions.Remove(sceneKey);
            CloseSceneWorldFx(session);
            session.Close();
            return true;
        }

        /// <summary>按全局唯一实体 ID 跨会话查找活动实体。</summary>
        /// <remarks>先查玩家会话，再查 AOI 会话和场景内容会话；ID 全局唯一是调用方契约。</remarks>
        /// <param name="entityId">实体 ID。</param>
        /// <param name="entity">找到的活动实体；未找到时为 null。</param>
        public bool TryGetEntity(long entityId, out Entity entity)
        {
            if (Player.TryGet(entityId, out entity))
            {
                return true;
            }

            foreach (AoiSession session in aoiSessions.Values)
            {
                if (session.TryGet(entityId, out entity))
                {
                    return true;
                }
            }

            foreach (SceneContentSession session in sceneContentSessions.Values)
            {
                if (session.TryGet(entityId, out entity))
                {
                    return true;
                }
            }

            entity = null;
            return false;
        }

        /// <summary>关闭全部场景内容会话、AOI 会话和玩家会话。可以重复调用。</summary>
        /// <remarks>会话退出后关闭共享 FX，但不关闭宿主的资源服务和回收工厂。</remarks>
        public void Close()
        {
            if (isClosed)
            {
                return;
            }

            EnsureSpatialContextsCanClose();
            isClosed = true;
            try
            {
                CloseSceneContentSessions();
                CloseAoiSessions();
                Player.Close();
            }
            finally
            {
                Fx.Close();
            }
        }

        private void CloseSceneContentSessions()
        {
            if (sceneContentSessions.Count == 0)
            {
                return;
            }

            var snapshot = new List<SceneContentSession>(sceneContentSessions.Values);
            sceneContentSessions.Clear();
            for (int index = 0; index < snapshot.Count; index++)
            {
                try
                {
                    CloseSceneWorldFx(snapshot[index]);
                    snapshot[index].Close();
                }
                catch (Exception exception)
                {
                    ExceptionService.Instance.Report(exception);
                }
            }
        }

        private void CloseAoiSessions()
        {
            if (aoiSessions.Count == 0)
            {
                return;
            }

            var snapshot = new List<AoiSession>(aoiSessions.Values);
            aoiSessions.Clear();
            for (int index = 0; index < snapshot.Count; index++)
            {
                try
                {
                    try
                    {
                        CloseSpatialContext(snapshot[index].InstanceId);
                    }
                    finally
                    {
                        snapshot[index].Close();
                    }
                }
                catch (Exception exception)
                {
                    ExceptionService.Instance.Report(exception);
                }
            }
        }

        private void EnsureOpen()
        {
            if (isClosed)
            {
                throw new InvalidOperationException("The session manager is closed.");
            }
        }
    }
}
