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
    public sealed class ViewFactory
    {
        private readonly RecycleFactory recycleFactory;
        private readonly Action<Exception> reportException;
        private readonly Dictionary<ViewObject, List<IViewResource>> activeViews =
            new Dictionary<ViewObject, List<IViewResource>>();

        private bool isClosed;

        /// <summary>绑定托管对象回收工厂和清理异常报告入口。</summary>
        /// <param name="recycleFactory">提供 View 对象借还的回收工厂。</param>
        /// <param name="reportException">清理失败时的异常报告回调；不能为空。</param>
        public ViewFactory(RecycleFactory recycleFactory, Action<Exception> reportException)
        {
            this.recycleFactory = recycleFactory ?? throw new ArgumentNullException(nameof(recycleFactory));
            this.reportException = reportException ?? throw new ArgumentNullException(nameof(reportException));
        }

        /// <summary>当前仍处于借出状态的 View 数量。</summary>
        public int ActiveCount => activeViews.Count;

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

            TView view = recycleFactory.Create<TView>();
            var resources = new List<IViewResource>();
            view.Attach(this);
            activeViews.Add(view, resources);
            try
            {
                view.Begin();
            }
            catch (Exception exception)
            {
                if (activeViews.Remove(view))
                {
                    CleanUp(view, resources);
                }

                ExceptionDispatchInfo.Capture(exception).Throw();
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
        /// <remarks>重复结束时返回 false；首次结束后不得再访问该 View。</remarks>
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
            CleanUp(view, resources);
            return true;
        }

        /// <summary>结束全部活动 View 并拒绝后续创建。可以重复调用。</summary>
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
                        Report(exception);
                    }
                }
            }
            finally
            {
                ArrayPool<ViewObject>.Shared.Return(snapshot, true);
            }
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

            EndResource(resource);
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
                EndResource(resource);
                return true;
            }

            return false;
        }

        private void CleanUp(ViewObject view, List<IViewResource> resources)
        {
            bool isViewClean = true;
            try
            {
                view.End();
            }
            catch (Exception exception)
            {
                isViewClean = false;
                Report(exception);
            }

            ReleaseResources(resources);

            if (isViewClean)
            {
                RecycleView(view);
            }
        }

        private void ReleaseResources(List<IViewResource> resources)
        {
            // 活动记录已摘除，登记表不会再被重入修改；直接消耗原列表，避免每次结束都复制数组。
            while (resources.Count > 0)
            {
                int lastIndex = resources.Count - 1;
                IViewResource resource = resources[lastIndex];
                resources.RemoveAt(lastIndex);
                EndResource(resource);
            }
        }

        private void EndResource(IViewResource resource)
        {
            try
            {
                resource.Release();
            }
            catch (Exception exception)
            {
                Report(exception);
            }
        }

        private void RecycleView(ViewObject view)
        {
            try
            {
                recycleFactory.Release(view);
            }
            catch (Exception exception)
            {
                Report(exception);
            }
        }

        private void Report(Exception exception)
        {
            reportException(exception);
        }
    }
}
