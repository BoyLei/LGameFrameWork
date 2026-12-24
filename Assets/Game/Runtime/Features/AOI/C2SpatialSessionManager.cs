using System;
using System.Collections.Generic;
using System.Threading;
using WorldSpatial.V1.Contracts;
using WorldSpatial.V1.Integration.StaticIngress;

namespace LGame.Game.Entities
{
    public sealed partial class SessionManager
    {
        private static long lastSpatialToken;
        private readonly Dictionary<long, C2SpatialSession> spatialSessions = new();
        // key 账保留等待真实卸载的包；只有实例账代表仍活动、显式 opt-in 的业务场景。
        private readonly Dictionary<string, C2SpatialSession> spatialSceneOwners = new(StringComparer.Ordinal);
        private readonly Dictionary<SceneContentSession, C2SpatialSession> activeSpatialScenes = new();

        /// <summary>
        /// 显式选择新的 C2 逻辑世界，其它旧式 CreateAoiSession 调用不改变策略。
        /// 真核心配置由普通移植工厂一次构造，当前预测始终关闭。
        /// </summary>
        public C2SpatialSession CreateSpatialAoiSession(long instanceId, C2SpatialSettings settings)
        {
            EnsureOpen();
            if (instanceId == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(instanceId));
            }
            if (aoiSessions.ContainsKey(instanceId))
            {
                throw new InvalidOperationException("该服务器实例已拥有业务会话。");
            }

            var owner = new WorldSession(NextSpatialToken(), NextSpatialToken());
            StaticHostContext context = StaticHostContext.CreateWithoutPrediction(owner,
                settings.CellWidth, settings.SafetyMargin, settings.Layer, settings.TicksPerSecond,
                settings.PredictionLimitTicks, settings.Capacity, settings.FishSpokes,
                settings.FineCellLimit, settings.CoarseCellLimit, settings.CoarseRatio,
                settings.StartTick, settings.VisibleTicks, settings.PreloadTicks, settings.ExternalTicks);
            AoiSession session = null;
            try
            {
                session = CreateAoiSession(instanceId);
                var bridge = new C2SpatialSession(session, context);
                spatialSessions.Add(instanceId, bridge);
                return bridge;
            }
            catch
            {
                try
                {
                    context.World.Dispose();
                }
                finally
                {
                    if (session != null)
                    {
                        CloseAoiSession(instanceId);
                    }
                }
                throw;
            }
        }

        /// <summary>查找已显式启用 C2 的业务会话。</summary>
        public bool TryGetSpatialAoiSession(long instanceId, out C2SpatialSession session)
        {
            return spatialSessions.TryGetValue(instanceId, out session);
        }

        /// <summary>
        /// 将新的业务场景/区块关联到已有逻辑世界；多个相邻场景共享同一WorldSession。
        /// 这里只关联生命周期，包生产和原形数据由调用方显式输入。
        /// </summary>
        public SceneContentSession CreateSpatialSceneContentSession(long instanceId, string sceneKey)
        {
            EnsureOpen();
            if (!spatialSessions.TryGetValue(instanceId, out C2SpatialSession world))
            {
                throw new InvalidOperationException("逻辑空间世界尚未创建。");
            }
            if (string.IsNullOrWhiteSpace(sceneKey))
            {
                throw new ArgumentException("场景 key 不能为空。", nameof(sceneKey));
            }
            if (sceneContentSessions.ContainsKey(sceneKey))
            {
                throw new InvalidOperationException("该 key 已存在业务场景会话。");
            }

            if (spatialSceneOwners.TryGetValue(sceneKey, out C2SpatialSession previous) &&
                !ReferenceEquals(previous, world) && previous.HasSceneMapping(sceneKey))
            {
                throw new InvalidOperationException("原逻辑世界的该场景包仍未完成卸载。");
            }

            SceneContentSession scene = CreateSceneContentSession(sceneKey);
            spatialSceneOwners[sceneKey] = world;
            activeSpatialScenes.Add(scene, world);
            return scene;
        }

        /// <summary>真实场景包从已绑定业务会话输入，不绕过宿主 checked importer 或自行烘焙包围盒。</summary>
        public WriteStatus ImportSpatialScene(SceneContentSession scene, IStaticSceneData package,
            StaticBakeManifest manifest)
        {
            EnsureOpen();
            if (scene == null ||
                !sceneContentSessions.TryGetValue(scene.SceneKey, out SceneContentSession current) ||
                !ReferenceEquals(current, scene) ||
                !activeSpatialScenes.TryGetValue(scene, out C2SpatialSession world))
            {
                return WriteStatus.InvalidInput;
            }

            return world.ImportScene(scene.SceneKey, package, manifest);
        }

        /// <summary>使用冷包本身冻结的真实清单；不允许调用方另传不一致的格宽。</summary>
        public WriteStatus ImportSpatialScene(SceneContentSession scene, C2StaticScenePackage package)
        {
            return package == null ? WriteStatus.InvalidInput : ImportSpatialScene(scene, package, package.Manifest);
        }

        /// <summary>供 C 使用调用方复用的世界列表；只枚举逻辑世界，不枚举游戏实体或成员格。</summary>
        internal void CollectSpatialSessions(List<C2SpatialSession> destination)
        {
            destination.Clear();
            destination.AddRange(spatialSessions.Values);
        }

        private static long NextSpatialToken()
        {
            long old;
            long next;
            do
            {
                old = Interlocked.Read(ref lastSpatialToken);
                if (old == long.MaxValue)
                {
                    throw new InvalidOperationException("逻辑世界或会话身份空间已耗尽。");
                }
                next = old + 1;
            } while (Interlocked.CompareExchange(ref lastSpatialToken, next, old) != old);

            return next;
        }

        // 旧场景关闭仍沿用原流程；仅已显式绑定的 C2 包先安排局部卸载。
        private void StageSpatialSceneClose(SceneContentSession scene)
        {
            if (!activeSpatialScenes.TryGetValue(scene, out C2SpatialSession world))
            {
                return;
            }
            if (!world.StageSceneClose(scene.SceneKey))
            {
                throw new InvalidOperationException("空间场景包未受理卸载，保留业务场景供调用方重试。");
            }

            // 只清除此已结束的业务场景实例；key 账继续保留真实待提交卸载，
            // 普通同 key 场景不能继承旧实例的C2归属。
            activeSpatialScenes.Remove(scene);
        }

        private void EnsureSpatialContextCanClose(long instanceId)
        {
            if (spatialSessions.TryGetValue(instanceId, out C2SpatialSession world) && !world.CanClose)
            {
                throw new InvalidOperationException("当前空间世界仍在读取或提交，不能删除业务会话。");
            }
        }

        private void EnsureSpatialContextsCanClose()
        {
            foreach (C2SpatialSession world in spatialSessions.Values)
            {
                if (!world.CanClose)
                {
                    throw new InvalidOperationException("空间世界仍在读取或提交，不能关闭会话管理器。");
                }
            }
        }

        private void CloseSpatialContext(long instanceId)
        {
            if (!spatialSessions.Remove(instanceId, out C2SpatialSession world))
            {
                return;
            }

            // 只移除此逻辑世界的关联；各业务 SceneContentSession 的关闭责任不转交空间桥。
            var ownedKeys = new List<string>();
            foreach (KeyValuePair<string, C2SpatialSession> pair in spatialSceneOwners)
            {
                if (ReferenceEquals(pair.Value, world))
                {
                    ownedKeys.Add(pair.Key);
                }
            }
            for (int i = 0; i < ownedKeys.Count; i++)
            {
                spatialSceneOwners.Remove(ownedKeys[i]);
            }
            var ownedScenes = new List<SceneContentSession>();
            foreach (KeyValuePair<SceneContentSession, C2SpatialSession> pair in activeSpatialScenes)
            {
                if (ReferenceEquals(pair.Value, world))
                {
                    ownedScenes.Add(pair.Key);
                }
            }
            for (int i = 0; i < ownedScenes.Count; i++)
            {
                activeSpatialScenes.Remove(ownedScenes[i]);
            }
            world.Close();
        }
    }
}
