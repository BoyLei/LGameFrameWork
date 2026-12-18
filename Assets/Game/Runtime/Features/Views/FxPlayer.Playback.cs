using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LGame.Game.Views
{
    public sealed partial class FxPlayer
    {
        private static long nextPlaybackId;

        private readonly List<Playback> playbacks = new List<Playback>();
        private readonly List<Playback> activePoses = new List<Playback>();
        private readonly IFxResourceLoader fxResources;
        private readonly Func<double> readTime;
        private readonly Transform stagingRoot;
        private readonly bool pauseParticlesOutsideAoi;

        /// <summary>登记独立请求；已过期或首次缺必需目标时跳过，不借资源。</summary>
        public FxHandle Play(FxRequest request) => Play(request, null);

        private FxHandle Play(FxRequest request, WorldSceneScope scope)
        {
            if (isClosed)
            {
                throw new InvalidOperationException("The FxPlayer is closed.");
            }

            if (fxResources == null)
            {
                throw new InvalidOperationException("The inactive FX resource loader is not configured.");
            }

            if (string.IsNullOrWhiteSpace(request.Address) || request.Binding == null || request.Playback.Speed <= 0f ||
                double.IsNaN(request.TriggerTimeSeconds) || double.IsInfinity(request.TriggerTimeSeconds))
            {
                throw new ArgumentException("An address, binding, playback settings and a valid trigger time are required.",
                    nameof(request));
            }

            double now = readTime();
            double end = request.Playback.DurationSeconds > 0f
                ? request.TriggerTimeSeconds + request.Playback.DurationSeconds
                : double.PositiveInfinity;
            if (now >= end)
            {
                return default;
            }

            if (!request.Binding.IsAudienceAllowedAtPlay)
            {
                return default;
            }

            FxBindingSnapshot binding = request.Binding.Read();
            if (binding.PoseState == FxPoseState.MissingAimTarget ||
                binding.PoseState == FxPoseState.AimTargetRemoved || binding.PoseState == FxPoseState.ModelLoadFailed)
            {
                return default;
            }

            // ID 只用来定位这次播放；同地址和其它播放器都不能复用它。
            var playback = new Playback(new FxHandle(Interlocked.Increment(ref nextPlaybackId)), request, end);
            playbacks.Add(playback);
            try
            {
                // 资源可能同步交付；借用前就登记，回调中退出场景也能结束同一条播放。
                if (scope != null && !scope.TryTrack(playback.Handle))
                {
                    EndPlayback(playback);
                    return default;
                }

                Action cancel = fxResources.Borrow(request.Address, lease => OnDelivered(playback, lease));
                if (!playback.Delivered)
                {
                    if (playback.Ended)
                    {
                        cancel?.Invoke();
                    }
                    else
                    {
                        playback.CancelBorrow = cancel;
                    }
                }

                return playback.Handle;
            }
            catch
            {
                EndPlayback(playback);
                throw;
            }
        }

        /// <summary>结束指定播放；自然收尾只保留已经发射的粒子。</summary>
        public bool Stop(FxHandle handle, FxStopMode mode = FxStopMode.Immediate)
        {
            if (mode != FxStopMode.Immediate && mode != FxStopMode.Natural)
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }

            Playback playback = FindPlayback(handle.Id);
            if (playback == null || playback.Ended)
            {
                return false;
            }

            if (mode == FxStopMode.Natural && CanAdvanceInAoiState(playback))
            {
                if (playback.Phase == PlaybackPhase.Tailing)
                {
                    return false;
                }

                if (playback.Phase == PlaybackPhase.Running && playback.Media.HasLiveParticles())
                {
                    playback.Phase = PlaybackPhase.Tailing;
                    playback.Media.StopEmitting();
                    return true;
                }
            }

            EndPlayback(playback);
            return true;
        }

        /// <summary>在主线程为仍活动的一次播放登记唯一的退役清理通知。不拥有实例，不延长播放。</summary>
        internal bool TryObserveEnd(FxHandle handle, Action<FxHandle> observer)
        {
            if (observer == null)
            {
                throw new ArgumentNullException(nameof(observer));
            }

            Playback playback = FindPlayback(handle.Id);
            if (playback == null || playback.Ended || playback.EndObserver != null)
            {
                return false;
            }

            playback.EndObserver = observer;
            return true;
        }

        /// <summary>在动画姿态更新后，只采样明确需要主动解耦的活动挂点。</summary>
        internal void UpdateActivePose()
        {
            for (int index = 0, count = activePoses.Count; index < count && !isClosed; index++)
            {
                Playback playback = activePoses[index];
                if (!playback.Ended && playback.Snapshot.UsesActivePose && CanAdvanceInAoiState(playback))
                {
                    ApplySnapshot(playback, playback.Request.Binding.Read(), readTime());
                }
            }
        }

        private Playback FindPlayback(long id)
        {
            // AppMain 主线程上按唯一递增 ID 追加；结束项在帧末清理，重入不会移动遍历中的条目。
            int end = playbacks.Count - 1;
            int start = 0;
            while (start <= end)
            {
                int middle = start + (end - start) / 2;
                Playback candidate = playbacks[middle];
                if (candidate.Handle.Id == id)
                {
                    return candidate;
                }

                if (candidate.Handle.Id < id)
                {
                    start = middle + 1;
                }
                else
                {
                    end = middle - 1;
                }
            }

            return null;
        }

        private void OnDelivered(Playback playback, FxResourceLease lease)
        {
            if (playback.Delivered)
            {
                if (!ReferenceEquals(playback.Lease, lease))
                {
                    lease?.Dispose();
                }

                return;
            }

            playback.Delivered = true;
            playback.CancelBorrow = null;
            double now = readTime();
            if (playback.Ended || now >= playback.EndTime || lease == null || lease.Root == null)
            {
                try
                {
                    lease?.Dispose();
                }
                finally
                {
                    EndPlayback(playback);
                }

                return;
            }

            playback.Lease = lease;
            GameObject root = lease.Root;
            try
            {
                if (root.activeSelf)
                {
                    throw new InvalidOperationException("FX resources must be delivered inactive.");
                }

                playback.Media = new FxParticlePlayback(root, playback.Request.Playback);
                // 不写美术根 local TRS。普通挂载与主动挂载都只操作这一个外锚。
                GameObject anchor = new GameObject("FX Anchor");
                playback.Anchor = anchor;
                if (anchor.scene != root.scene)
                {
                    SceneManager.MoveGameObjectToScene(anchor, root.scene);
                }

                root.transform.SetParent(anchor.transform, false);
                if (playback.Ended)
                {
                    return;
                }

                IDisposable binding = playback.Request.Binding.Attach(anchor.transform,
                    snapshot => ApplySnapshot(playback, snapshot, readTime()));
                if (playback.Ended)
                {
                    binding?.Dispose();
                    return;
                }

                playback.Attachment = binding;
                ApplySnapshot(playback, playback.Request.Binding.Read(), readTime());
            }
            catch (Exception exception)
            {
                EndPlayback(playback);
                Debug.LogException(exception);
            }
        }

        private void ApplySnapshot(Playback playback, FxBindingSnapshot snapshot, double now)
        {
            if (playback.Ended || playback.Media == null)
            {
                return;
            }

            if ((playback.Phase != PlaybackPhase.Tailing && now >= playback.EndTime) || playback.Lease.Root == null ||
                playback.Anchor == null ||
                (!playback.HasPose && (snapshot.PoseState == FxPoseState.MissingAimTarget ||
                    snapshot.PoseState == FxPoseState.AimTargetRemoved || snapshot.PoseState == FxPoseState.ModelLoadFailed)))
            {
                EndPlayback(playback);
                return;
            }

            if (snapshot.PoseState == FxPoseState.WaitingForModel || snapshot.PoseState == FxPoseState.ModelLoadFailed)
            {
                if (!playback.HasPose)
                {
                    playback.Snapshot = snapshot;
                    playback.ReadyBeforeEmission = false;
                    playback.Media.SetVisible(false);
                    Transform anchor = playback.Anchor.transform;
                    if (stagingRoot != null && anchor.parent != stagingRoot)
                    {
                        playback.StagedFromScene = anchor.gameObject.scene;
                        // FX 自身也保持 inactive；绑定方恢复时可先安全迁父，再由播放器解禁。
                        anchor.SetParent(stagingRoot, true);
                    }

                    return;
                }

                // 候选模型尚未接管，不破坏已经有效的旧挂点和模拟，但仍应用最新显隐。
                FxBindingSnapshot previous = playback.Snapshot;
                snapshot = new FxBindingSnapshot(FxPoseState.Ready, previous.UsesActivePose,
                    previous.WorldPosition, previous.WorldRotation, previous.BodyScale,
                    snapshot.IsAoiVisible, snapshot.IsSourceVisible);
            }

            playback.Snapshot = snapshot;
            int snapshotVersion = ++playback.SnapshotVersion;
            bool poseReady = snapshot.PoseState == FxPoseState.Ready ||
                (playback.HasPose && snapshot.PoseState == FxPoseState.AimTargetRemoved);
            if (poseReady)
            {
                Transform anchor = playback.Anchor.transform;
                if (playback.StagedFromScene.HasValue)
                {
                    Scene origin = playback.StagedFromScene.Value;
                    if (anchor.parent == stagingRoot)
                    {
                        anchor.SetParent(null, true);
                    }

                    // 槽位父节点本身决定场景；无父节点的世界姿态不应留在暂存的持久化场景。
                    if (anchor.parent == null && anchor.gameObject.scene != origin)
                    {
                        if (!origin.IsValid() || !origin.isLoaded)
                        {
                            EndPlayback(playback);
                            return;
                        }

                        SceneManager.MoveGameObjectToScene(anchor.gameObject, origin);
                    }

                    playback.StagedFromScene = null;
                }

                playback.HasPose = true;
                if (snapshot.UsesActivePose)
                {
                    anchor.SetPositionAndRotation(snapshot.WorldPosition, snapshot.WorldRotation);
                    if (!playback.PoseListed)
                    {
                        playback.PoseListed = true;
                        activePoses.Add(playback);
                    }
                }

                SetAnchorScale(anchor, snapshot.BodyScale);
            }

            bool canRender = poseReady && snapshot.IsAoiVisible && snapshot.IsSourceVisible &&
                now >= playback.Request.TriggerTimeSeconds;
            if (!canRender)
            {
                playback.Media.SetVisible(false);
            }

            if (!CanAdvanceInAoiState(playback))
            {
                playback.ReadyBeforeEmission = false;
                if (playback.Phase == PlaybackPhase.Tailing)
                {
                    EndPlayback(playback);
                }
                else
                {
                    if (playback.Phase == PlaybackPhase.Running)
                    {
                        playback.Phase = PlaybackPhase.Paused;
                        playback.Media.PauseParticles();
                    }

                    if (!playback.Ended && !playback.Media.SupportsSeek && playback.Lease.Root.activeSelf)
                    {
                        // 非粒子媒体未承诺有统一 Pause API。AOI 外禁止继续模拟；返回按显式降级或跳过。
                        playback.Lease.Root.SetActive(false);
                    }
                }

                return;
            }

            if (!poseReady || now < playback.Request.TriggerTimeSeconds)
            {
                playback.ReadyBeforeEmission = false;
                return;
            }

            GameObject root = playback.Lease.Root;
            if (!root.activeSelf && !canRender)
            {
                // 首次允许展示前连 OnEnable 都不能触发；已激活实例普通隐身时只关 Renderer。
                return;
            }

            FxPlaybackSettings settings = playback.Request.Playback;
            if (!root.activeSelf && settings.ClipInSeconds > 0f &&
                !playback.Media.SupportsSeek && !settings.RestartWhenSeekUnsupported)
            {
                // Clip In 要求初次展示前即可恢复素材；独立发射延迟不许可先触发 OnEnable。
                EndPlayback(playback);
                return;
            }

            double emissionElapsed = now - playback.Request.TriggerTimeSeconds - settings.EmissionDelaySeconds;
            bool startEmission = playback.NeedsStart && emissionElapsed >= 0d;
            // 已就绪、等到发射点的正常首帧不是补播。实际首交付迟到或 AOI 恢复仍按原进度。
            double sampleElapsed = playback.Phase == PlaybackPhase.Waiting && playback.ReadyBeforeEmission
                ? 0d
                : emissionElapsed;
            float clipIn = 0f;
            float elapsedGameSeconds = 0f;
            if (startEmission && !TryGetSample(playback.Media, settings, sampleElapsed, out clipIn,
                out elapsedGameSeconds))
            {
                // 不支持恢复且不允许降级、或已无内容时，连激活回调也不要触发。
                EndPlayback(playback);
                return;
            }

            if (!root.activeSelf)
            {
                root.SetActive(true);
                if (playback.Ended)
                {
                    return;
                }

                if (root == null || !root.activeSelf)
                {
                    EndPlayback(playback);
                    return;
                }

                // OnEnable 可能改变宿主或状态显隐。Renderer 仍关闭，刷新后才决定是否展示。
                ApplySnapshot(playback, playback.Request.Binding.Read(), readTime());
                return;
            }

            if (!root.activeInHierarchy)
            {
                playback.ReadyBeforeEmission = false;
                return;
            }

            if (playback.Phase == PlaybackPhase.Waiting && emissionElapsed < 0d)
            {
                playback.ReadyBeforeEmission = true;
            }

            if (startEmission)
            {
                playback.Phase = PlaybackPhase.Running;
                playback.Media.StartParticles(clipIn, elapsedGameSeconds);
            }

            if (!playback.Ended && snapshotVersion == playback.SnapshotVersion)
            {
                playback.Media.SetVisible(canRender);
            }
        }

        private static bool TryGetSample(FxParticlePlayback media, FxPlaybackSettings settings,
            double emissionElapsed, out float clipIn, out float elapsedGameSeconds)
        {
            clipIn = 0f;
            elapsedGameSeconds = 0f;
            double position = settings.SampleAt(emissionElapsed);
            if ((!settings.Loop && emissionElapsed > 0d && settings.EstimatedResourceDurationSeconds > 0f &&
                position >= settings.EstimatedResourceDurationSeconds) || position > float.MaxValue)
            {
                return false;
            }

            if (position > 0d && !media.SupportsSeek)
            {
                return settings.RestartWhenSeekUnsupported;
            }

            clipIn = settings.ClipInSeconds;
            elapsedGameSeconds = (float)Math.Max(0d, emissionElapsed);
            return true;
        }

        private static void SetAnchorScale(Transform anchor, Vector3 scale)
        {
            Transform parent = anchor.parent;
            if (parent == null)
            {
                anchor.localScale = scale;
                return;
            }

            // 取消父节点对外锚各轴的放大，不能把已算好的体型倍率乘两次；不修改美术根。
            Quaternion localRotation = anchor.localRotation;
            anchor.localScale = new Vector3(
                ScaleAgainstParent(scale.x, parent.TransformVector(localRotation * Vector3.right).magnitude),
                ScaleAgainstParent(scale.y, parent.TransformVector(localRotation * Vector3.up).magnitude),
                ScaleAgainstParent(scale.z, parent.TransformVector(localRotation * Vector3.forward).magnitude));
        }

        private static float ScaleAgainstParent(float desired, float inherited)
        {
            // 缩成零的层级不能用反向倍率恢复；留待模型侧修复。
            return inherited > 0.00001f ? desired / inherited : desired;
        }

        private void TickPlaybacks()
        {
            if (playbacks.Count == 0)
            {
                return;
            }

            double now = readTime();
            for (int index = 0, count = playbacks.Count; index < count && !isClosed; index++)
            {
                Playback playback = playbacks[index];
                if (playback.Ended)
                {
                    continue;
                }

                if ((playback.Phase != PlaybackPhase.Tailing && now >= playback.EndTime) ||
                    (playback.Lease != null && (playback.Lease.Root == null || playback.Anchor == null)) ||
                    (playback.Phase == PlaybackPhase.Tailing && !playback.Media.HasLiveParticles()) ||
                    HasFinishedParticlePlayback(playback))
                {
                    EndPlayback(playback);
                    continue;
                }

                // 等发射的项需要时钟推进；已播的普通挂载不逐帧读槽点或显隐源。
                if (playback.Media != null && playback.NeedsStart && CanAdvanceInAoiState(playback))
                {
                    ApplySnapshot(playback, playback.Snapshot, now);
                }
            }

            activePoses.RemoveAll(RemoveInactivePose);
            playbacks.RemoveAll(playback => playback.Ended);
        }

        // AOI 外只允许已经激活的粒子继续模拟；不能借此绕过首次交付的任何可见门。
        private bool CanAdvanceInAoiState(Playback playback) => playback.Snapshot.IsAoiVisible ||
            (!pauseParticlesOutsideAoi && playback.Media?.HasParticles == true &&
                playback.Lease?.Root != null && playback.Lease.Root.activeInHierarchy);

        private bool HasFinishedParticlePlayback(Playback playback)
        {
            // 只有无显式时长的纯粒子非循环 FX 可按粒子自然完成判断；不猜测其它组件寿命。
            return playback.Phase == PlaybackPhase.Running && CanAdvanceInAoiState(playback) &&
                !playback.Request.Playback.PreserveAuthoredLifetime && !playback.Request.Playback.Loop &&
                playback.Request.Playback.DurationSeconds == 0f &&
                playback.Media.CanFinishOnParticles && !playback.Media.HasLiveParticles();
        }

        private static bool RemoveInactivePose(Playback playback)
        {
            if (!playback.Ended && playback.Snapshot.UsesActivePose)
            {
                return false;
            }

            playback.PoseListed = false;
            return true;
        }

        private void ClosePlaybacks()
        {
            foreach (Playback playback in playbacks)
            {
                EndPlayback(playback);
            }

            activePoses.Clear();
            playbacks.Clear();
        }

        private static void EndPlayback(Playback playback)
        {
            if (playback.Ended)
            {
                return;
            }

            playback.Phase = PlaybackPhase.Ended;
            Action cancel = playback.CancelBorrow;
            IDisposable attachment = playback.Attachment;
            FxResourceLease lease = playback.Lease;
            FxParticlePlayback media = playback.Media;
            GameObject anchor = playback.Anchor;
            Action<FxHandle> observer = playback.EndObserver;
            playback.CancelBorrow = null;
            playback.Attachment = null;
            playback.Lease = null;
            playback.Media = null;
            playback.Anchor = null;
            playback.EndObserver = null;
            playback.Request = default;

            // 先摘状态；禁用根节点或归还资源引发的同步回调不能再次结束这次播放。
            RunCleanup(cancel);
            if (media != null)
            {
                // 先隐藏并停用。若父模型已 inactive，先解绑会把 FX 移回场景根并再次触发 OnEnable。
                RunCleanup(media.Restore);
            }

            if (attachment != null)
            {
                RunCleanup(attachment.Dispose);
            }

            if (lease != null)
            {
                ReturnLease(lease);
            }

            if (anchor != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(anchor);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(anchor);
                }
            }

            if (observer != null)
            {
                try
                {
                    observer(playback.Handle);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private static void ReturnLease(FxResourceLease lease)
        {
            try
            {
                if (lease.Root != null && lease.Root.transform.parent != null)
                {
                    lease.Root.transform.SetParent(null, false);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                RunCleanup(lease.Dispose);
            }
        }

        private static void RunCleanup(Action cleanup)
        {
            try
            {
                cleanup?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        /// <summary>一个 FX 只处于等待、播放、AOI 暂停、自然收尾或已结束中的一个状态。</summary>
        private enum PlaybackPhase
        {
            Waiting,
            Running,
            Paused,
            Tailing,
            Ended
        }

        /// <summary>本次播放唯一的时钟、借用、挂点与模拟状态，由 FxPlayer 写入和结束。</summary>
        private sealed class Playback
        {
            internal readonly FxHandle Handle;
            internal readonly double EndTime;
            internal FxRequest Request;
            internal Action CancelBorrow;
            internal Action<FxHandle> EndObserver;
            internal IDisposable Attachment;
            internal FxResourceLease Lease;
            internal GameObject Anchor;
            internal FxParticlePlayback Media;
            internal FxBindingSnapshot Snapshot;
            internal Scene? StagedFromScene;
            internal int SnapshotVersion;
            internal bool Delivered;
            internal bool HasPose;
            internal bool PoseListed;
            internal bool ReadyBeforeEmission;
            internal PlaybackPhase Phase;

            internal bool NeedsStart => Phase == PlaybackPhase.Waiting || Phase == PlaybackPhase.Paused;
            internal bool Ended => Phase == PlaybackPhase.Ended;

            internal Playback(FxHandle handle, FxRequest request, double endTime)
            {
                Handle = handle;
                Request = request;
                EndTime = endTime;
            }
        }
    }
}
