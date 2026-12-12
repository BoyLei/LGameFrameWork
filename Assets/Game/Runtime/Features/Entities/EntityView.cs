using System;
using AddressableResources;
using LGame.Game.Views;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>持有一个实体的表现集合，并协调新旧主实例的无缝替换。</summary>
    /// <remarks>
    /// 由 EntitySession 创建和关闭，仅限 Unity 主线程使用。
    /// 替换时旧实例继续显示；新实例完成绑定后才解绑并归还旧实例。新实例失败时保留旧实例。
    /// 本类只管理 View 和请求地址，不持有逻辑实体，也不处理武器挂点。
    /// </remarks>
    internal sealed class EntityView
    {
        private readonly long entityId;
        private readonly Type entityType;
        private readonly ResourceManager resources;
        private readonly ViewFactory views;
        private readonly EntityViewAddressResolver addressResolver;

        private PrefabView current;
        private PrefabView pending;
        private bool isClosed;

        /// <summary>为一个实体创建表现集合；此时尚未发起加载。</summary>
        internal EntityView(
            long entityId,
            Type entityType,
            ResourceManager resources,
            ViewFactory views,
            EntityViewAddressResolver addressResolver)
        {
            this.entityId = entityId;
            this.entityType = entityType ?? throw new ArgumentNullException(nameof(entityType));
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.views = views ?? throw new ArgumentNullException(nameof(views));
            this.addressResolver = addressResolver;
        }

        /// <summary>当前已绑定的主表现；尚未绑定时为 null。</summary>
        internal PrefabView CurrentView => current != null && current.IsBound ? current : null;

        /// <summary>是否存在当前或待替换的表现。</summary>
        internal bool HasView => current != null || pending != null;

        /// <summary>创建唯一的主表现；已有当前或待替换表现时失败。</summary>
        internal void Create(string address, Vector3 position)
        {
            EnsureOpen();
            if (HasView)
            {
                throw new InvalidOperationException("The entity already has a view request or bound view.");
            }

            PrefabView view = views.Create<PrefabView>();
            current = view;
            try
            {
                Load(view, address, position);
            }
            catch
            {
                if (ReferenceEquals(current, view))
                {
                    current = null;
                }

                views.ReleaseAndReport(view);
                throw;
            }
        }

        /// <summary>加载新主表现；新实例绑定成功后释放旧实例，失败时保留旧实例。</summary>
        internal void Replace(string address, Vector3 position)
        {
            EnsureOpen();
            if (CurrentView == null)
            {
                throw new InvalidOperationException("The entity has no main view to replace.");
            }

            if (pending != null)
            {
                ReleasePending();
            }

            PrefabView view = views.Create<PrefabView>();
            pending = view;
            try
            {
                Load(view, address, position);
            }
            catch
            {
                if (ReferenceEquals(pending, view))
                {
                    pending = null;
                }

                views.ReleaseAndReport(view);
                throw;
            }
        }

        /// <summary>结束当前和待替换表现，返回是否释放了至少一个实例。</summary>
        internal bool Release()
        {
            PrefabView previous = current;
            current = null;
            bool hadView = previous != null || pending != null;
            try
            {
                ReleasePending();
            }
            catch
            {
                views.ReleaseAndReport(previous);
                throw;
            }

            if (previous != null)
            {
                views.Release(previous);
            }

            return hadView;
        }

        /// <summary>结束全部表现并拒绝后续创建；可以重复调用。</summary>
        internal void Close()
        {
            if (isClosed)
            {
                return;
            }

            isClosed = true;
            Release();
        }

        private void Load(PrefabView view, string address, Vector3 position)
        {
            string resolvedAddress = addressResolver == null
                ? address
                : addressResolver.Resolve(entityType, address);
            view.SetResources(resources);
            view.LoadBound(resolvedAddress, position, HandleBound, HandleFailed);
        }

        private void HandleBound(PrefabView view, GameObject _)
        {
            if (isClosed)
            {
                if (!view.IsEnded)
                {
                    views.ReleaseAndReport(view);
                }

                return;
            }

            if (!ReferenceEquals(pending, view))
            {
                // 首次创建时 current 已在 Load 前写入，无需处理。
                return;
            }

            PrefabView previous = current;
            current = view;
            pending = null;
            if (previous != null)
            {
                // 新实例已经绑定。旧实例的清理失败不能被装配回调误判为新实例失败。
                views.ReleaseAndReport(previous);
            }
        }

        private void HandleFailed(PrefabView view)
        {
            if (ReferenceEquals(pending, view))
            {
                pending = null;
                views.ReleaseAndReport(view);
                return;
            }

            if (ReferenceEquals(current, view))
            {
                current = null;
                views.ReleaseAndReport(view);
            }
        }

        private void ReleasePending()
        {
            PrefabView view = pending;
            pending = null;
            if (view != null)
            {
                views.Release(view);
            }
        }

        private void EnsureOpen()
        {
            if (isClosed)
            {
                throw new InvalidOperationException($"The view for entity {entityId} is closed.");
            }
        }
    }
}
