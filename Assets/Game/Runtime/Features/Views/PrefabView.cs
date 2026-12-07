using System;
using AddressableResources;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>
    /// 使用宿主传入的资源服务加载 Prefab 的具体 View。
    /// </summary>
    /// <remarks>
    /// 可在资源加载前创建；每次调用 <see cref="Load"/> 先结束上次使用，再发起新地址请求。
    /// 加载回调通过本次资源凭证和借出生命周期校验，旧请求结果不会覆盖后续请求。
    /// 本类型只负责生命周期和加载选择，不包含距离、精度或模型过渡策略；
    /// Prefab 不要求带有 EntityView 组件。
    /// </remarks>
    public class PrefabView : ViewObject
    {
        private ResourceManager resources;
        private PrefabResourceUsage currentUsage;

        /// <summary>当前请求是否已交付并持有 Prefab 实例。</summary>
        public bool HasInstance => currentUsage != null && currentUsage.HasInstance;

        /// <summary>最近一次请求的地址；尚未请求时为 null。</summary>
        public string CurrentAddress { get; private set; }

        /// <summary>由业务宿主传入当前资源服务，后续加载都通过该服务发起。</summary>
        /// <param name="resources">宿主已初始化的资源服务。</param>
        /// <exception cref="ArgumentNullException">资源服务为空。</exception>
        /// <exception cref="InvalidOperationException">View 已经结束。</exception>
        public void SetResources(ResourceManager resources)
        {
            if (resources == null)
            {
                throw new ArgumentNullException(nameof(resources));
            }

            if (IsEnded)
            {
                throw new InvalidOperationException("The view is no longer active.");
            }

            this.resources = resources;
        }

        /// <summary>结束上次资源使用并加载指定地址的 Prefab。</summary>
        /// <remarks>请求发起前先登记资源凭证；同步完成和回调内退出由凭证负责收尾。</remarks>
        /// <param name="address">稳定的 Prefab 地址。</param>
        /// <exception cref="InvalidOperationException">View 已结束、尚未配置资源服务，或本次请求登记被拒绝。</exception>
        /// <exception cref="ArgumentException">地址为空。</exception>
        public void Load(string address)
        {
            if (IsEnded)
            {
                throw new InvalidOperationException("The view is no longer active.");
            }

            if (resources == null)
            {
                throw new InvalidOperationException("Resources are not configured.");
            }

            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("Address is required.", nameof(address));
            }

            long lifecycleVersion = LifecycleVersion;
            EndCurrentUsage();

            var usage = new PrefabResourceUsage(this, resources, lifecycleVersion);
            currentUsage = usage;
            CurrentAddress = address;
            if (!TrackResource(usage, lifecycleVersion))
            {
                currentUsage = null;
                CurrentAddress = null;
                throw new InvalidOperationException("The view request was rejected.");
            }

            usage.Start(address);
        }

        /// <summary>确认来源凭证仍是当前请求，并能继续访问该 View。</summary>
        private bool IsCurrentUsage(PrefabResourceUsage usage)
        {
            return !IsEnded && ReferenceEquals(currentUsage, usage);
        }

        /// <summary>把已交付实例交给具体 View 装配。</summary>
        private void ApplySpawned(PrefabResourceUsage usage, GameObject instance)
        {
            if (!IsCurrentUsage(usage))
            {
                return;
            }

            OnInstanceReady(instance);
        }

        /// <summary>把本次加载失败交给具体 View 反馈。</summary>
        private void NotifyLoadFailed(PrefabResourceUsage usage, Exception error)
        {
            if (!IsCurrentUsage(usage))
            {
                return;
            }

            OnLoadFailed(error);
        }

        /// <summary>子类在实例交付后完成绑定或装配。</summary>
        protected virtual void OnInstanceReady(GameObject instance)
        {
        }

        /// <summary>子类接收加载或装配失败；实例已由凭证归还。</summary>
        protected virtual void OnLoadFailed(Exception error)
        {
        }

        /// <summary>本次具体实例即将归还资源池前调用；子类应在此解绑或清除组件引用。</summary>
        /// <param name="instance">即将归还的 Prefab 实例。</param>
        protected virtual void OnInstanceReleasing(GameObject instance)
        {
        }

        /// <summary>已交付实例无法装配或不可用时调用；子类负责业务解绑和失败反馈。</summary>
        /// <param name="error">装配失败或无效交付的原因。</param>
        protected virtual void OnInstanceRejected(Exception error)
        {
        }

        /// <summary>结束本次借出：先解绑当前实例，再放掉资源服务和请求引用。</summary>
        /// <remarks>凭证仍由工厂在子类清理之后统一结束，避免同一凭证被结束两次。</remarks>
        protected override void OnEnd()
        {
            try
            {
                PrefabResourceUsage usage = currentUsage;
                currentUsage = null;
                if (usage != null)
                {
                    usage.NotifyInstanceReleasingOnce();
                }
            }
            finally
            {
                resources = null;
                CurrentAddress = null;
                base.OnEnd();
            }
        }

        private void EndCurrentUsage()
        {
            PrefabResourceUsage usage = currentUsage;
            currentUsage = null;
            if (usage == null)
            {
                return;
            }

            if (!EndResource(usage, usage.RequestLifecycleVersion))
            {
                usage.Release();
            }
        }

        /// <summary>在实例归还前通知具体 View 解绑。</summary>
        private void NotifyInstanceReleasing(GameObject instance)
        {
            OnInstanceReleasing(instance);
        }

        /// <summary>把实例装配失败交给具体 View。</summary>
        private void NotifyInstanceRejected(PrefabResourceUsage usage, Exception error)
        {
            if (!IsCurrentUsage(usage))
            {
                return;
            }

            OnInstanceRejected(error);
        }

        /// <summary>一次 Prefab 请求的资源凭证，负责同步完成、取消和实例归还。</summary>
        private sealed class PrefabResourceUsage : IViewResource
        {
            private readonly PrefabView view;
            private readonly ResourceManager resources;
            private readonly long lifecycleVersion;

            private RequestHandle handle;
            private SpawnedInstance instance;
            private bool hasInstance;
            private bool isReleaseNotified;
            private bool isEnded;

            internal PrefabResourceUsage(PrefabView view, ResourceManager resources, long lifecycleVersion)
            {
                this.view = view;
                this.resources = resources;
                this.lifecycleVersion = lifecycleVersion;
            }

            internal bool HasInstance => hasInstance;

            internal long RequestLifecycleVersion => lifecycleVersion;

            internal void NotifyInstanceReleasingOnce()
            {
                if (!hasInstance || isReleaseNotified)
                {
                    return;
                }

                isReleaseNotified = true;
                GameObject gameObject = instance.GameObject;
                if (gameObject != null)
                {
                    view.NotifyInstanceReleasing(gameObject);
                }
            }

            internal void Start(string address)
            {
                handle = resources.Spawn(address, OnSpawned);
                if (isEnded || !view.IsLifecycleCurrent(lifecycleVersion))
                {
                    // 回调可能已同步完成并结束本次使用，返回句柄后不能复活旧状态。
                    handle.Cancel();
                }
            }

            public void Release()
            {
                if (isEnded)
                {
                    return;
                }

                isEnded = true;
                handle.Cancel();
                handle = default;
                EndInstance();
            }

            private void OnSpawned(Result<SpawnedInstance> result)
            {
                if (isEnded || !view.IsLifecycleCurrent(lifecycleVersion))
                {
                    if (result.Success)
                    {
                        resources.Recycle(result.Value);
                    }

                    return;
                }

                if (!result.Success)
                {
                    isEnded = true;
                    handle = default;
                    view.NotifyLoadFailed(this, result.Error);
                    return;
                }

                SpawnedInstance spawned = result.Value;
                if (spawned.GameObject == null)
                {
                    // 成功交付也要按资源协议归还一次，不能因 Unity 对象不可用跳过凭证收尾。
                    isEnded = true;
                    handle = default;
                    try
                    {
                        resources.Recycle(spawned);
                    }
                    finally
                    {
                        view.NotifyInstanceRejected(
                            this, new InvalidOperationException("The spawned instance is unavailable."));
                    }

                    return;
                }

                hasInstance = true;
                instance = spawned;
                try
                {
                    view.ApplySpawned(this, spawned.GameObject);
                }
                catch (Exception exception)
                {
                    // 装配失败先解绑并归还实例，再反馈；反馈中可能重入结束 View。
                    isEnded = true;
                    handle = default;
                    try
                    {
                        EndInstance();
                    }
                    finally
                    {
                        view.NotifyInstanceRejected(this, exception);
                    }
                }
            }

            private void EndInstance()
            {
                if (!hasInstance)
                {
                    return;
                }

                SpawnedInstance released = instance;
                try
                {
                    NotifyInstanceReleasingOnce();
                }
                finally
                {
                    hasInstance = false;
                    instance = default;
                    resources.Recycle(released);
                }
            }
        }
    }
}
