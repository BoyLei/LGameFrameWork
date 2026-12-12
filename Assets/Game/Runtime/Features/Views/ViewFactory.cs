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
    public sealed class ViewFactory : FactoryBase<ViewObject>
    {
        private readonly Action<List<IViewResource>> releaseResources;
        private readonly Dictionary<ViewObject, List<IViewResource>> activeViews =
            new Dictionary<ViewObject, List<IViewResource>>();

        private bool isClosed;

        /// <summary>绑定托管对象回收工厂。</summary>
        /// <param name="recycleFactory">提供 View 对象借还的回收工厂。</param>
        public ViewFactory(RecycleFactory recycleFactory)
            : base(recycleFactory)
        {
            releaseResources = ReleaseResources;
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

            TView view = Borrow<TView>();
            var resources = new List<IViewResource>();
            activeViews.Add(view, resources);
            try
            {
                view.Begin(this);
            }
            catch
            {
                if (activeViews.Remove(view))
                {
                    RollbackCreate(view, resources, releaseResources);
                }

                throw;
            }

            // OnCreate 内重入 Release 后，对象已结束并提交回收，不能再作为活动 View 返回。
            if (!activeViews.ContainsKey(view))
            {
                throw new InvalidOperationException("The view ended during creation.");
            }

            return view;
        }

        /// <summary>结束指定 View：失效生命周期、执行业务清理、结束凭证并提交回收。</summary>
        /// <remarks>重复结束时返回 false；首次结束后不得再访问该 View。完成全部清理后重抛首个异常。</remarks>
        /// <param name="view">当前活动的 View。</param>
        /// <returns>找到并结束活动 View 时返回 true。</returns>
        public bool Release(ViewObject view)
        {
            if (view == null)
            {
                return false;
            }

            if (!activeViews.TryGetValue(view, out List<IViewResource> resources))
            {
                return false;
            }

            activeViews.Remove(view);
            ReleaseObject(view, resources, releaseResources);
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
        internal T BorrowResource<T>() where T : class, IViewResource, IRecycle, new()
        {
            if (isClosed)
            {
                throw new InvalidOperationException("The view factory is closed.");
            }

            return Pool.Create<T>();
        }

        /// <summary>凭证退出所有回调后归还到原池；工厂关闭时也要接收已借出的凭证。</summary>
        internal void RecycleResource<T>(T resource) where T : class, IViewResource, IRecycle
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

        private void ReleaseResources(List<IViewResource> resources)
        {
            // 活动记录已摘除；先移除凭证再调用，避免重入重复释放。
            Exception firstError = null;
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

            if (firstError != null)
            {
                ExceptionDispatchInfo.Capture(firstError).Throw();
            }
        }
    }
}
