using System;
using LGameFramework.Core;

namespace LGame.Game.Views
{
    /// <summary>
    /// 由通用 View 工厂借出和复用的托管表现对象基类。
    /// </summary>
    /// <remarks>
    /// 在资源加载前即可创建；具体 View 通过类型化操作接收业务和资源参数。
    /// 通用层不引用实体或资源模块类型。业务解绑由 <see cref="OnRelease"/> 完成，
    /// 资源凭证的最终结束由工厂接管。每次借出递增生命周期版本，供异步回调判断归属。
    /// </remarks>
    public abstract class ViewObject : IFactoryObject
    {
        private long lifecycleVersion;

        /// <summary>是否仍处于借出状态，由回收工厂在借出和提交归还时维护。</summary>
        public bool IsInUse { get; private set; }

        void IRecycle.SetInUse(bool value) => IsInUse = value;

        /// <summary>本次借出的生命周期版本；每次借出递增，用于识别旧回调。</summary>
        public long LifecycleVersion => lifecycleVersion;

        /// <summary>本次借出是否已经结束；结束后不得继续使用该 View。</summary>
        public bool IsEnded { get; private set; }

        /// <summary>本次借出所属的工厂；结束清理完成后为 null。</summary>
        protected internal ViewFactory Owner { get; private set; }

        /// <summary>判断回调是否仍属于给定的借出生命周期。</summary>
        /// <param name="version">发起异步操作时记录的 <see cref="LifecycleVersion"/>。</param>
        protected internal bool IsLifecycleCurrent(long version)
        {
            return !IsEnded && lifecycleVersion == version;
        }

        /// <summary>把资源凭证交给当前工厂统一结束。</summary>
        /// <param name="resource">本次资源使用的生命周期凭证。</param>
        /// <param name="lifecycleVersion">发起本次请求时捕获的 <see cref="LifecycleVersion"/>。</param>
        /// <returns>登记成功返回 true；版本过期或 View 已结束时凭证会立即结束并返回 false。</returns>
        /// <remarks>View 已结束且断开工厂时，迟到凭证的释放异常交给异常服务。</remarks>
        protected bool TrackResource(IViewResource resource, long lifecycleVersion)
        {
            if (resource == null)
            {
                throw new ArgumentNullException(nameof(resource));
            }

            if (Owner != null)
            {
                return Owner.TrackResource(this, lifecycleVersion, resource);
            }

            try
            {
                resource.Release();
            }
            catch (Exception exception) when (IsEnded)
            {
                ExceptionService.Instance.Report(exception);
            }

            return false;
        }

        /// <summary>从工厂注销并结束一个已登记的资源凭证。</summary>
        /// <param name="resource">之前登记过的资源凭证。</param>
        /// <param name="lifecycleVersion">登记该凭证时捕获的 <see cref="LifecycleVersion"/>。</param>
        /// <returns>成功由工厂结束或注销时返回 true。</returns>
        protected bool EndResource(IViewResource resource, long lifecycleVersion)
        {
            return Owner != null && Owner.ReleaseResource(this, lifecycleVersion, resource);
        }

        /// <summary>
        /// 回收工厂处理待回收队列时通过接口调用，仅校验本次借出已结束。
        /// </summary>
        /// <exception cref="InvalidOperationException">对象尚未结束就被提交回收。</exception>
        void IRecycle.OnRecycle()
        {
            if (!IsEnded)
            {
                throw new InvalidOperationException("View 尚未结束，不能回收。");
            }
        }

        /// <summary>工厂完成活动登记后调用，开始一次新的借出生命周期。</summary>
        internal void Begin(ViewFactory owner)
        {
            Owner = owner;
            lifecycleVersion++;
            IsEnded = false;
            OnCreate();
        }

        /// <summary>先使旧回调失效；子类解绑时仍可使用工厂，解绑完成或失败后断开引用。</summary>
        void IFactoryObject.ReleaseInFactory()
        {
            IsEnded = true;
            try
            {
                OnRelease();
            }
            finally
            {
                Owner = null;
            }
        }

        /// <summary>子类建立本次借出的初始状态；此时资源尚未加载。</summary>
        protected virtual void OnCreate()
        {
        }

        /// <summary>
        /// 子类解除业务订阅和绑定，清除自己的引用。由基类在本次借用结束时调用一次。
        /// </summary>
        protected internal virtual void OnRelease()
        {
        }
    }
}
