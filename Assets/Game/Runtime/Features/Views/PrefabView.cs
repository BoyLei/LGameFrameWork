using System;
using AddressableResources;
using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>
    /// 加载和归还一次表现使用的 Prefab，并按请求绑定表现组件。
    /// </summary>
    /// <remarks>
    /// 普通加载不要求表现组件；绑定加载会在实例根获取或添加 ViewMonoComponent。
    /// 重载先归还上次实例，绑定状态在归还前清除。旧请求结果由原凭证处理。
    /// </remarks>
    public sealed class PrefabView : ViewObject
    {
        private ResourceManager resources;
        private PrefabResourceUsage currentUsage;

        /// <summary>最近一次请求的地址；尚未请求时为 null。</summary>
        public string CurrentAddress { get; private set; }

        /// <summary>当前请求是否完成了 ViewMonoComponent 的绑定。</summary>
        public bool IsBound => currentUsage != null && currentUsage.IsBound;

        internal GameObject InstanceRoot => currentUsage?.InstanceRoot;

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

        /// <summary>加载普通 Prefab，允许根节点没有 ViewMonoComponent。</summary>
        /// <param name="address">稳定的 Prefab 地址。</param>
        /// <param name="onReady">实例可用时的通知，可能在本次调用返回前执行。</param>
        /// <param name="onFailed">加载或装配失败时的通知。</param>
        /// <exception cref="InvalidOperationException">View 已结束、尚未配置资源服务，或本次请求登记被拒绝。</exception>
        /// <exception cref="ArgumentException">地址为空。</exception>
        public void Load(string address, Action<PrefabView, GameObject> onReady = null, Action<PrefabView> onFailed = null)
        {
            LoadPrefab(address, null, false, onReady, onFailed);
        }

        /// <summary>加载 Prefab，在实例根补齐并绑定 ViewMonoComponent。绑定失败时归还实例。</summary>
        /// <param name="address">稳定的 Prefab 地址。</param>
        /// <param name="position">组件绑定的世界位置。</param>
        /// <param name="onBound">绑定成功后的通知，可能在本次调用返回前执行。</param>
        /// <param name="onFailed">加载或装配失败时的通知。</param>
        public void LoadBound(
            string address, Vector3 position, Action<PrefabView, GameObject> onBound = null, Action<PrefabView> onFailed = null)
        {
            LoadPrefab(address, position, false, onBound, onFailed);
        }

        /// <summary>借用未激活的实例；指定位置时同时完成模型绑定。</summary>
        internal void LoadHidden(string address, Vector3? position,
            Action<PrefabView, GameObject> onBound, Action<PrefabView> onFailed)
        {
            LoadPrefab(address, position, true, onBound, onFailed);
        }

        private void LoadPrefab(
            string address, Vector3? bindingPosition, bool hideOnArrival, Action<PrefabView, GameObject> onReady,
            Action<PrefabView> onFailed)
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

            ViewFactory factory = Owner ?? throw new InvalidOperationException("The view request was rejected.");
            long lifecycleVersion = LifecycleVersion;
            PrefabResourceUsage previousUsage = currentUsage;
            PrefabResourceUsage usage = factory.BorrowResource<PrefabResourceUsage>();
            usage.BeginLoad(this, resources, factory, lifecycleVersion, bindingPosition, hideOnArrival, onReady, onFailed);
            currentUsage = usage;
            CurrentAddress = address;

            try
            {
                if (!TrackResource(usage, lifecycleVersion))
                {
                    throw new InvalidOperationException("The view request was rejected.");
                }

                if (previousUsage != null && !EndResource(previousUsage, lifecycleVersion))
                {
                    previousUsage.Release();
                }

                // 归还旧实例可能触发业务回调，结束或替换刚登记的请求。
                if (IsCurrentUsage(usage))
                {
                    usage.Start(address);
                }
            }
            catch
            {
                if (IsCurrentUsage(usage))
                {
                    currentUsage = null;
                    CurrentAddress = null;
                    try
                    {
                        if (!EndResource(usage, lifecycleVersion))
                        {
                            usage.Release();
                        }
                    }
                    catch (Exception cleanupError)
                    {
                        // 保留原始加载异常，清理错误只记录一次。
                        ExceptionService.Instance.Report(cleanupError);
                    }
                }

                throw;
            }
            finally
            {
                usage.EndUse();
            }
        }

        /// <summary>确认来源凭证仍是当前请求，并能继续访问该 View。</summary>
        private bool IsCurrentUsage(PrefabResourceUsage usage)
        {
            return !IsEnded && ReferenceEquals(currentUsage, usage);
        }

        /// <summary>结束本次借出：先解绑当前实例，再放掉资源服务和请求引用。</summary>
        /// <remarks>工厂随后结束登记过的凭证并归还实例。</remarks>
        protected internal override void OnRelease()
        {
            try
            {
                PrefabResourceUsage usage = currentUsage;
                currentUsage = null;
                usage?.Unbind();
            }
            finally
            {
                resources = null;
                CurrentAddress = null;
            }
        }

        /// <summary>持有一次 Prefab 请求、装配回调和实例，负责取消和归还。</summary>
        private sealed class PrefabResourceUsage : Recyclable, IViewResource
        {
            private readonly Action<Result<SpawnedInstance>> onSpawned;
            private PrefabView view;
            private ResourceManager resources;
            private ViewFactory viewFactory;
            private long lifecycleVersion;
            private Vector3? bindingPosition;
            private bool hideOnArrival;
            private Action<PrefabView, GameObject> onReady;
            private Action<PrefabView> onFailed;

            private RequestHandle handle;
            private SpawnedInstance instance;
            private ViewMonoComponent boundComponent;
            private bool hasInstance;
            private int activeCalls;
            private bool isReleased;
            private bool canRecycle;

            public PrefabResourceUsage()
            {
                onSpawned = OnSpawned;
            }

            /// <summary>初始化本次借出，保持凭证有效直到加载入口退出。</summary>
            internal void BeginLoad(
                PrefabView view,
                ResourceManager resources,
                ViewFactory viewFactory,
                long lifecycleVersion,
                Vector3? bindingPosition,
                bool hideOnArrival,
                Action<PrefabView, GameObject> onReady,
                Action<PrefabView> onFailed)
            {
                this.view = view;
                this.resources = resources;
                this.viewFactory = viewFactory;
                this.lifecycleVersion = lifecycleVersion;
                this.bindingPosition = bindingPosition;
                this.hideOnArrival = hideOnArrival;
                this.onReady = onReady;
                this.onFailed = onFailed;
                isReleased = false;
                activeCalls = 1;
            }

            internal bool IsBound => boundComponent != null && boundComponent.IsBound;

            internal GameObject InstanceRoot => hasInstance ? instance.GameObject : null;

            private bool IsCurrent => !isReleased && view.IsLifecycleCurrent(lifecycleVersion) && view.IsCurrentUsage(this);

            internal void Unbind()
            {
                ViewMonoComponent component = boundComponent;
                boundComponent = null;
                if (component != null)
                {
                    component.Unbind();
                }
            }

            internal void Start(string address)
            {
                // ResourceManager 按请求版本屏蔽取消后的交付，并在交付前将请求标记为终结。
                RequestHandle started = hideOnArrival
                    ? resources.SpawnInactive(address, onSpawned)
                    : resources.Spawn(address, onSpawned);
                if (IsCurrent)
                {
                    handle = started;
                }
                else
                {
                    // 回调可能已同步完成并结束本次使用，返回句柄后不能复活旧状态。
                    started.Cancel();
                }
            }

            public void Release()
            {
                if (isReleased)
                {
                    return;
                }

                isReleased = true;
                ClearCallbacks();
                try
                {
                    handle.Cancel();
                }
                finally
                {
                    handle = default;
                    EndInstance();
                }

                canRecycle = true;
                TryRecycle();
            }

            private void OnSpawned(Result<SpawnedInstance> result)
            {
                activeCalls++;
                try
                {
                    ApplySpawnResult(result);
                }
                finally
                {
                    EndUse();
                }
            }

            private void ApplySpawnResult(Result<SpawnedInstance> result)
            {
                if (!IsCurrent)
                {
                    if (result.Success)
                    {
                        resources.Recycle(result.Value);
                    }

                    return;
                }

                Action<PrefabView, GameObject> ready = onReady;
                Action<PrefabView> failed = onFailed;
                ClearCallbacks();
                handle = default;
                if (!result.Success)
                {
                    failed?.Invoke(view);
                    return;
                }

                hasInstance = true;
                instance = result.Value;
                try
                {
                    GameObject gameObject = instance.GameObject;
                    if (gameObject == null)
                    {
                        throw new InvalidOperationException("The spawned instance is unavailable.");
                    }

                    if (hideOnArrival)
                    {
                        gameObject.SetActive(false);
                        if (!IsCurrent)
                        {
                            return;
                        }
                    }

                    if (bindingPosition.HasValue)
                    {
                        boundComponent = gameObject.GetComponent<ViewMonoComponent>();
                        if (boundComponent == null)
                        {
                            boundComponent = gameObject.AddComponent<ViewMonoComponent>();
                        }

                        boundComponent.Bind(bindingPosition.Value);
                    }

                    if (IsCurrent)
                    {
                        ready?.Invoke(view, gameObject);
                    }
                }
                catch (Exception exception)
                {
                    // 装配失败先解绑并归还实例，再反馈；反馈中可能重入结束 View。
                    try
                    {
                        EndInstance();
                    }
                    finally
                    {
                        ExceptionService.Instance.Report(exception);
                        if (view.IsCurrentUsage(this))
                        {
                            failed?.Invoke(view);
                        }
                    }
                }
            }

            internal void EndUse()
            {
                activeCalls--;
                TryRecycle();
            }

            private void TryRecycle()
            {
                if (!canRecycle || activeCalls != 0)
                {
                    return;
                }

                ViewFactory factory = viewFactory;
                canRecycle = false;
                view = null;
                resources = null;
                viewFactory = null;
                lifecycleVersion = 0;
                bindingPosition = null;
                hideOnArrival = false;
                factory.RecycleResource(this);
            }

            /// <summary>帧尾入池前校验请求已经结束，当前没有加载入口或回调使用凭证。</summary>
            protected override void OnRecycle()
            {
                if (!isReleased || activeCalls != 0)
                {
                    throw new InvalidOperationException("Prefab 资源使用尚未结束，不能回收。");
                }
            }

            private void ClearCallbacks()
            {
                onReady = null;
                onFailed = null;
            }

            private void EndInstance()
            {
                if (!hasInstance)
                {
                    return;
                }

                SpawnedInstance released = instance;
                hasInstance = false;
                instance = default;
                try
                {
                    Unbind();
                }
                finally
                {
                    resources.Recycle(released);
                }
            }
        }
    }
}
