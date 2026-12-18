using System;
using System.Collections.Generic;
using AddressableResources;
using LGame.Game.Entities;
using LGameFramework.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LGame.Game.Views
{
    /// <summary>同一运行上下文共享的普通 FX 播放器。</summary>
    public sealed partial class FxPlayer
    {
        /// <summary>旧入口的兼容句柄，不持有实例、挂点或资源。</summary>
        public sealed class FxInstance
        {
            internal FxInstance(FxPlayer owner, FxHandle handle)
            {
                Owner = owner;
                Handle = handle;
            }

            internal FxPlayer Owner { get; }
            internal FxHandle Handle { get; }
        }

        /// <summary>固定世界 FX 的显式场景生命周期；不持有资源或 Unity 实例。</summary>
        public sealed class WorldSceneScope
        {
            private readonly FxPlayer player;
            private readonly Scene scene;
            private readonly List<FxHandle> handles = new List<FxHandle>();
            private bool closed;

            internal WorldSceneScope(FxPlayer player, Scene scene)
            {
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    throw new ArgumentException("A loaded Unity Scene is required.", nameof(scene));
                }

                this.player = player;
                this.scene = scene;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
            }

            internal bool Owns(Scene value) => !closed && scene == value;

            public FxHandle Play(string address, double triggerTimeSeconds, FxPlaybackSettings playback,
                Vector3 position, Quaternion rotation, FxWorldVisibility visibility = default)
            {
                if (closed || !scene.isLoaded)
                {
                    return default;
                }

                var request = new FxRequest(address, triggerTimeSeconds, playback, position, rotation, visibility);
                return player.Play(new FxRequest(address, triggerTimeSeconds, playback,
                    new SceneWorldBinding(scene, request.Binding)), this);
            }

            internal bool TryTrack(FxHandle handle)
            {
                if (closed || !scene.isLoaded || !player.TryObserveEnd(handle, Forget))
                {
                    return false;
                }

                handles.Add(handle);
                return true;
            }

            private void Forget(FxHandle handle) => handles.Remove(handle);

            internal void Close()
            {
                if (closed)
                {
                    return;
                }

                closed = true;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                while (handles.Count != 0)
                {
                    int last = handles.Count - 1;
                    FxHandle handle = handles[last];
                    handles.RemoveAt(last);
                    player.Stop(handle);
                }
            }

            private void OnSceneUnloaded(Scene unloaded)
            {
                if (scene == unloaded)
                {
                    Close();
                }
            }

            private sealed class SceneWorldBinding : IFxPresentationBinding
            {
                private readonly Scene scene;
                private readonly IFxPresentationBinding binding;

                internal SceneWorldBinding(Scene scene, IFxPresentationBinding binding)
                {
                    this.scene = scene;
                    this.binding = binding;
                }

                public bool IsAudienceAllowedAtPlay => binding.IsAudienceAllowedAtPlay;

                public FxBindingSnapshot Read() => binding.Read();

                public IDisposable Attach(Transform anchor, Action<FxBindingSnapshot> onChanged)
                {
                    if (!scene.isLoaded)
                    {
                        throw new InvalidOperationException("The FX scene is no longer loaded.");
                    }

                    if (anchor.gameObject.scene != scene)
                    {
                        SceneManager.MoveGameObjectToScene(anchor.gameObject, scene);
                    }

                    return binding.Attach(anchor, onChanged);
                }
            }
        }

        private bool isClosed;

        /// <summary>由运行上下文配置不激活的借用入口与原始触发时间使用的时钟。</summary>
        internal FxPlayer(ResourceManager resources, RecycleFactory recycleFactory,
            IFxResourceLoader fxResources, Func<double> readTime, Transform stagingRoot = null,
            bool pauseParticlesOutsideAoi = true)
        {
            this.fxResources = fxResources ?? throw new ArgumentNullException(nameof(fxResources));
            this.readTime = readTime ?? ReadUnityTime;
            this.stagingRoot = stagingRoot;
            this.pauseParticlesOutsideAoi = pauseParticlesOutsideAoi;
        }

        private static double ReadUnityTime() => Time.timeAsDouble;

        /// <summary>兼容旧入口；播放世界坐标 FX，不随施法者退役。</summary>
        public FxInstance PlayAt(string address, Vector3 position, Quaternion rotation, float duration = 0f)
        {
            FxHandle handle = Play(new FxRequest(address, readTime(), CompatibilitySettings(duration), position, rotation));
            return new FxInstance(this, handle);
        }

        /// <summary>兼容旧跟随入口；保持本次宿主退役时停止的原语义。</summary>
        public FxInstance PlayFollowing(string address, EntityPresentation target, string socketId, float duration = 0f)
        {
            if (target == null || !ReferenceEquals(target.Fx, this) || target.IsClosed ||
                string.IsNullOrWhiteSpace(socketId))
            {
                throw new ArgumentException("A current presentation from this FxPlayer and a socket are required.");
            }

            FxHandle handle = target.PlayFollowing(address, readTime(), CompatibilitySettings(duration),
                socketId, stopWithPresentation: true);
            return new FxInstance(this, handle);
        }

        /// <summary>兼容旧句柄，实际走同一条停止和资源归还路径。</summary>
        public bool Stop(FxInstance fx)
        {
            return fx != null && ReferenceEquals(fx.Owner, this) && Stop(fx.Handle);
        }

        private static FxPlaybackSettings CompatibilitySettings(float duration)
        {
            // 旧入口的零时长由业务停止，原先晚到的非 seek 媒体也会从头播放。
            return FxPlaybackSettings.Legacy(duration);
        }

        internal void Tick(float deltaTime)
        {
            TickPlaybacks();
        }

        internal void Close()
        {
            if (isClosed)
            {
                return;
            }

            isClosed = true;
            ClosePlaybacks();
        }
    }
}
