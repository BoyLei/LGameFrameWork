using System;
using System.Collections.Generic;
using WorldSpatial.V1.Contracts;
using WorldSpatial.V1.Integration.StaticIngress;
using WorldSpatial.V1.StaticIndex;

namespace LGame.Game
{
    public sealed partial class C2SpatialSession
    {
        /// <summary>冻结场景包装载身份；静态原形和空间数据本身只由核心持有。</summary>
        private sealed class SceneBinding
        {
            internal readonly long SceneId;
            internal readonly HashSet<long> LocalIds;
            internal readonly string SceneKey;
            internal long Epoch;

            internal SceneBinding(string sceneKey, long sceneId, HashSet<long> localIds)
            {
                SceneKey = sceneKey;
                SceneId = sceneId;
                LocalIds = localIds;
            }
        }

        private readonly Dictionary<string, SceneBinding> committedScenes = new(StringComparer.Ordinal);
        private readonly Dictionary<long, SceneBinding> committedScenesById = new();
        private readonly Dictionary<(long, long), SceneBinding> retiredScenes = new();
        // null 值表示已受理局部卸载，不能被当成已发布变化。
        private Dictionary<string, SceneBinding> sceneCandidates = new(StringComparer.Ordinal);
        private Dictionary<string, SceneBinding> nextSceneCandidates = new(StringComparer.Ordinal);
        private Dictionary<string, SceneBinding> SceneChangeBook =>
            isAdvancing ? nextSceneCandidates : sceneCandidates;
        private bool HasNextSceneChanges => nextSceneCandidates.Count != 0;

        /// <summary>仅在已绑定的场景内容会话输入真实不可变烘焙包；由核心核验宿主格宽和原形。</summary>
        internal WriteStatus ImportScene(string sceneKey, IStaticSceneData package, StaticBakeManifest manifest)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            if (string.IsNullOrWhiteSpace(sceneKey) || package == null ||
                package is C2StaticScenePackage frozen && !frozen.Manifest.Equals(manifest))
            {
                return WriteStatus.InvalidInput;
            }
            if (EffectiveScene(sceneKey) != null)
            {
                return WriteStatus.Conflict;
            }

            // 仅冷路径读稳定 ID。包所有原形、占格、manifest的有效性仍由真实Checked importer校验。
            readingStaticPackage = true;
            try
            {
                // 不在真实入口拒绝格宽/格式之前触碰调用方的包 getter。
                if (!manifest.IsValid || manifest.CellWidth != context.CellWidth)
                {
                    WriteStatus rejection = context.Importer.Import(package, manifest);
                    if (rejection == WriteStatus.Queued)
                    {
                        throw new InvalidOperationException("静态检查入口接受了不匹配的清单。");
                    }
                    return rejection;
                }
                long sceneId = package.SceneId;
                if (SceneIdBoundToOtherKey(sceneId, sceneKey))
                {
                    return WriteStatus.Conflict;
                }
                int count = package.Count;
                if (count < 0)
                {
                    return WriteStatus.InvalidInput;
                }
                var ids = new HashSet<long>();
                for (int i = 0; i < count; i++)
                {
                    if (!ids.Add(package.At(i).LocalId))
                    {
                        return WriteStatus.InvalidInput;
                    }
                }

                var binding = new SceneBinding(sceneKey, sceneId, ids);
                WriteStatus status = context.Importer.Import(package, manifest);
                if (status == WriteStatus.Queued)
                {
                    SceneChangeBook[sceneKey] = binding;
                }
                return status;
            }
            finally
            {
                readingStaticPackage = false;
            }
        }

        /// <summary>只暂存一个场景包卸载，不改变逻辑世界/动态柄或其它场景。</summary>
        /// <remarks>当业务已关闭但该批失败时，调用方可凭原 sceneKey 重新提交真实卸载。</remarks>
        public WriteStatus UnloadScene(string sceneKey)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return WriteStatus.Conflict;
            }
            if (string.IsNullOrWhiteSpace(sceneKey))
            {
                return WriteStatus.InvalidInput;
            }
            SceneBinding binding = EffectiveScene(sceneKey);
            if (binding == null)
            {
                return WriteStatus.InvalidInput;
            }

            WriteStatus status = world.UnloadStatic(binding.SceneId);
            if (status == WriteStatus.Queued)
            {
                SceneChangeBook[sceneKey] = null;
            }
            return status;
        }

        /// <summary>业务关闭前只需要为尚未安排卸载的包暂存操作。</summary>
        internal bool StageSceneClose(string sceneKey)
        {
            EnsureOpen();
            if (readingStaticPackage)
            {
                return false;
            }
            return EffectiveScene(sceneKey) == null || UnloadScene(sceneKey) == WriteStatus.Queued;
        }

        internal bool HasSceneMapping(string sceneKey)
        {
            return EffectiveScene(sceneKey) != null || committedScenes.ContainsKey(sceneKey);
        }

        /// <summary>读取最后成功发布的场景静态身份；不向外暴露尚未发布的SceneEpoch。</summary>
        public bool TryFindStatic(string sceneKey, long localId, out StaticKey key)
        {
            EnsureOpen();
            key = default;
            if (!string.IsNullOrWhiteSpace(sceneKey) &&
                committedScenes.TryGetValue(sceneKey, out SceneBinding binding) &&
                binding.LocalIds.Contains(localId) &&
                StaticWorld.TryFindStatic(binding.SceneId, localId, out StaticKey found) &&
                found.Owner == Owner && found.SceneEpoch == binding.Epoch)
            {
                key = found;
                return true;
            }
            return false;
        }

        /// <summary>C 通知消费可在当前或本批刚退休的场景包中解析完整身份。</summary>
        internal bool TryGetNotificationSceneKey(StaticKey key, out string sceneKey)
        {
            EnsureOpen();
            sceneKey = null;
            if (key.Owner != Owner)
            {
                return false;
            }
            if (((committedScenesById.TryGetValue(key.SceneId, out SceneBinding binding) &&
                binding.Epoch == key.SceneEpoch) || retiredScenes.TryGetValue((key.SceneId, key.SceneEpoch), out binding))
                && binding.LocalIds.Contains(key.LocalId))
            {
                sceneKey = binding.SceneKey;
                return true;
            }
            return false;
        }

        private SceneBinding EffectiveScene(string sceneKey)
        {
            if (isAdvancing && nextSceneCandidates.TryGetValue(sceneKey, out SceneBinding next))
            {
                return next;
            }
            return sceneCandidates.TryGetValue(sceneKey, out SceneBinding candidate) ? candidate :
                committedScenes.TryGetValue(sceneKey, out SceneBinding current) ? current : null;
        }

        private bool SceneIdBoundToOtherKey(long sceneId, string sceneKey)
        {
            if (committedScenesById.TryGetValue(sceneId, out SceneBinding existing) &&
                !StringComparer.Ordinal.Equals(existing.SceneKey, sceneKey))
            {
                return true;
            }
            return ContainsOtherSceneId(sceneCandidates, sceneId, sceneKey) ||
                ContainsOtherSceneId(nextSceneCandidates, sceneId, sceneKey);
        }

        private static bool ContainsOtherSceneId(Dictionary<string, SceneBinding> book, long sceneId, string key)
        {
            // 仅场景包冷载入；只检查尚未提交的局部场景变化。
            foreach (KeyValuePair<string, SceneBinding> pair in book)
            {
                if (pair.Value != null && pair.Value.SceneId == sceneId &&
                    !StringComparer.Ordinal.Equals(pair.Key, key))
                {
                    return true;
                }
            }
            return false;
        }

        private void ConfirmSceneChanges(bool advanced)
        {
            retiredScenes.Clear();
            if (advanced)
            {
                int expectedCount = committedScenes.Count;
                foreach (KeyValuePair<string, SceneBinding> pair in sceneCandidates)
                {
                    if (committedScenes.TryGetValue(pair.Key, out SceneBinding old))
                    {
                        expectedCount--;
                        committedScenes.Remove(pair.Key);
                        committedScenesById.Remove(old.SceneId);
                        if (old.Epoch > 0)
                        {
                            retiredScenes.Add((old.SceneId, old.Epoch), old);
                        }
                    }

                    SceneBinding binding = pair.Value;
                    if (binding != null)
                    {
                        expectedCount++;
                        ConfirmSceneIdentity(binding, old);
                        committedScenes.Add(pair.Key, binding);
                        committedScenesById.Add(binding.SceneId, binding);
                    }
                    else if (old != null)
                    {
                        foreach (long localId in old.LocalIds)
                        {
                            if (StaticWorld.TryFindStatic(old.SceneId, localId, out _))
                            {
                                throw new InvalidOperationException("成功局部卸载后仍存在原场景静态身份。");
                            }
                        }
                    }
                }
                // 空场景包没有实体锚点；真实成功推进和核心场景数量共同确认，不伪造SceneEpoch。
                if (world.StaticSceneCount != expectedCount)
                {
                    throw new InvalidOperationException("核心已发布静态场景数量与桥账本不一致。");
                }
            }
            // 实际撤批或回滚时旧场景不动；成功零净取消也不会留下候选包。
            sceneCandidates.Clear();
            (sceneCandidates, nextSceneCandidates) = (nextSceneCandidates, sceneCandidates);
        }

        private void ConfirmSceneIdentity(SceneBinding binding, SceneBinding old)
        {
            foreach (long localId in binding.LocalIds)
            {
                if (!StaticWorld.TryFindStatic(binding.SceneId, localId, out StaticKey key) ||
                    key.Owner != Owner || key.SceneId != binding.SceneId ||
                    key.LocalId != localId || key.SceneEpoch <= 0 ||
                    binding.Epoch != 0 && binding.Epoch != key.SceneEpoch ||
                    old != null && key.SceneEpoch == old.Epoch)
                {
                    throw new InvalidOperationException("场景包未以实际新的完整静态身份发布。");
                }

                binding.Epoch = key.SceneEpoch;
            }
        }

        private void AbortSceneChanges() => SceneChangeBook.Clear();

        private void FinishStaticDelivery() => retiredScenes.Clear();

        private void DisposeSceneChanges()
        {
            committedScenes.Clear();
            committedScenesById.Clear();
            retiredScenes.Clear();
            sceneCandidates.Clear();
            nextSceneCandidates.Clear();
        }
    }
}
