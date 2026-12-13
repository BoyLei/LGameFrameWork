using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using LGameFramework.Core;

namespace LGame.Game.Views
{
    /// <summary>
    /// 按具体类型借出、登记和结束托管 View，并接管其登记资源凭证的最终清理。
    /// </summary>
    /// <remarks>
    /// 仅限主线程使用。工厂不依赖实体或资源模块：具体 View 自行决定资源与装配方式。
    /// 结束时先使 View 生命周期失效并摘除活动记录，再执行子类业务清理，
    /// 随后结束所有登记凭证，最后提交托管对象回收。
    /// </remarks>
    public sealed class ViewFactory : FactoryBase<ViewObject>, IFactory<ViewObject>
    {
        private readonly Dictionary<ViewObject, List<IViewResource>> activeViews =
            new Dictionary<ViewObject, List<IViewResource>>();

        private bool isClosed;

        /// <summary>绑定托管对象回收工厂。</summary>
        /// <param name="recycleFactory">提供 View 对象借还的回收工厂。</param>
        public ViewFactory(RecycleFactory recycleFactory)
            : base(recycleFactory)
        {
        }

        /// <summary>按具体类型借出一个 View 并登记为活动状态。</summary>
        /// <remarks>可在任何资源加载前调用；具体业务参数由随后的类型化操作传入。</remarks>
        /// <typeparam name="TView">具体 View 类型；按该类型从回收工厂复用对象。</typeparam>
        /// <exception cref="InvalidOperationException">工厂已关闭，或 View 在创建扩展中结束了自身。</exception>
        public TView Create<TView>() where TView : ViewObject, new()
        {
            if (isClosed)
            {
                throw new InvalidOperationException("The view factory is closed.");
            }

            var resources = new List<IViewResource>();
            TView view = Borrow<TView>();
            bool registered = false;
            try
            {
                activeViews.Add(view, resources);
                registered = true;
                view.Begin(this);
                if (!OwnsRegistration(view, resources))
                {
                    throw new InvalidOperationException("The view ended during creation.");
                }

                return view;
            }
            catch
            {
                RollbackCreate(view, resources, registered);
                throw;
            }
        }

        // 只撤销本次登记。重入释放或复借后不能清理下一次借用。
        private void RollbackCreate(ViewObject view, List<IViewResource> resources, bool registered)
        {
            try
            {
                if (!registered || (OwnsRegistration(view, resources) && activeViews.Remove(view)))
                {
                    ReleaseDetached(view, resources);
                }
            }
            catch (Exception cleanupError)
            {
                ExceptionService.Instance.Report(cleanupError);
            }
        }

        // 初始化中可能结束自身。即使同一个对象被立即复借，也只认本次凭证列表。
        private bool OwnsRegistration(ViewObject view, List<IViewResource> resources)
        {
            return activeViews.TryGetValue(view, out List<IViewResource> current) && ReferenceEquals(current, resources);
        }

        /// <summary>摘下本次登记后依次结束 View 和凭证。重复释放或归属不符返回 false。</summary>
        public bool Release(ViewObject view)
        {
            if (view == null || !ReferenceEquals(view.Owner, this) ||
                !activeViews.Remove(view, out List<IViewResource> resources))
            {
                return false;
            }

            ReleaseDetached(view, resources);
            return true;
        }

        /// <summary>用于已有主异常的回滚或异步通知边界，不让清理异常覆盖原始结果。</summary>
        internal void ReleaseAndReport(ViewObject view)
        {
            try
            {
                Release(view);
            }
            catch (Exception exception)
            {
                ExceptionService.Instance.Report(exception);
            }
        }

        /// <summary>拒绝后续创建，尝试结束全部活动 View 后重抛首个异常。可以重复调用。</summary>
        public void Close()
        {
            if (isClosed)
            {
                return;
            }

            isClosed = true;
            if (activeViews.Count == 0)
            {
                return;
            }

            Exception firstError = null;
            ViewObject[] snapshot = ArrayPool<ViewObject>.Shared.Rent(activeViews.Count);
            try
            {
                int count = 0;
                foreach (ViewObject view in activeViews.Keys)
                {
                    snapshot[count] = view;
                    count++;
                }

                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        Release(snapshot[index]);
                    }
                    catch (Exception exception)
                    {
                        RecordError(ref firstError, exception);
                    }
                }
            }
            finally
            {
                ArrayPool<ViewObject>.Shared.Return(snapshot, true);
            }

            if (firstError != null)
            {
                ExceptionDispatchInfo.Capture(firstError).Throw();
            }
        }

        /// <summary>只借出可回收的 View 资源凭证，不向外暴露通用回收工厂。</summary>
        internal T BorrowResource<T>() where T : Recyclable, IViewResource, new()
        {
            if (isClosed)
            {
                throw new InvalidOperationException("The view factory is closed.");
            }

            return Pool.Create<T>();
        }

        /// <summary>凭证退出所有回调后归还到原池；工厂关闭时也要接收已借出的凭证。</summary>
        internal void RecycleResource<T>(T resource) where T : Recyclable, IViewResource
        {
            Pool.Recycle(resource);
        }

        /// <summary>登记一个资源凭证，返回 false 时凭证已经结束。</summary>
        internal bool TrackResource(ViewObject view, long lifecycleVersion, IViewResource resource)
        {
            if (resource == null)
            {
                throw new ArgumentNullException(nameof(resource));
            }

            if (view != null && activeViews.TryGetValue(view, out List<IViewResource> resources) &&
                view.IsLifecycleCurrent(lifecycleVersion))
            {
                if (!resources.Contains(resource))
                {
                    resources.Add(resource);
                }

                return true;
            }

            resource.Release();
            return false;
        }

        /// <summary>注销并结束一个已登记凭证；版本过期、未登记或 View 已结束时返回 false 且不重复结束。</summary>
        internal bool ReleaseResource(ViewObject view, long lifecycleVersion, IViewResource resource)
        {
            if (view == null || resource == null)
            {
                return false;
            }

            if (activeViews.TryGetValue(view, out List<IViewResource> resources) &&
                view.IsLifecycleCurrent(lifecycleVersion) &&
                resources.Remove(resource))
            {
                resource.Release();
                return true;
            }

            return false;
        }

        private void ReleaseDetached(ViewObject view, List<IViewResource> resources)
        {
            Exception firstError = null;
            try
            {
                ReleaseObject(view);
            }
            catch (Exception exception)
            {
                firstError = exception;
            }

            // 自身失败也要逐个结束凭证；只有自身清理结果决定能否回收。
            bool canRecycle = firstError == null;
            while (resources.Count > 0)
            {
                int lastIndex = resources.Count - 1;
                IViewResource resource = resources[lastIndex];
                resources.RemoveAt(lastIndex);
                try
                {
                    resource.Release();
                }
                catch (Exception exception)
                {
                    RecordError(ref firstError, exception);
                }
            }

            if (canRecycle)
            {
                try
                {
                    Submit(view);
                }
                catch (Exception recycleError) when (firstError != null)
                {
                    ExceptionService.Instance.Report(recycleError);
                }
            }

            if (firstError != null)
            {
                ExceptionDispatchInfo.Capture(firstError).Throw();
            }
        }

        // 释放一批凭证或 View 时保留首个异常，其他错误单独报告。
        private static void RecordError(ref Exception firstError, Exception exception)
        {
            if (firstError == null)
            {
                firstError = exception;
            }
            else
            {
                ExceptionService.Instance.Report(exception);
            }
        }
    }
}
