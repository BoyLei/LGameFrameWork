using System;
using LGameFramework.Core;

namespace LGame.Game.Views
{
    /// <summary>
    /// 由通用 View 工厂借出和复用的托管表现对象基类。
    /// </summary>
    /// <remarks>
    /// 在资源加载前即可创建；具体 View 通过类型化操作接收业务和资源参数。
    /// 通用层不引用实体或资源模块类型。业务解绑由 <see cref="OnEnd"/> 完成，
    /// 资源凭证的最终结束由工厂接管。每次借出递增生命周期版本，供异步回调判断归属。
    /// </remarks>
    public abstract class ViewObject : IRecycle
    {
        private long lifecycleVersion;
        private bool isEnded;
        private ViewFactory owner;

        /// <summary>是否仍处于借出状态，由回收工厂在借出和提交归还时维护。</summary>
        public bool IsInUse { get; set; }

        /// <summary>本次借出的生命周期版本；每次借出递增，用于识别旧回调。</summary>
        public long LifecycleVersion => lifecycleVersion;

        /// <summary>本次借出是否已经结束；结束后不得继续使用该 View。</summary>
        public bool IsEnded => isEnded;

        /// <summary>借出当前 View 的工厂；未借出时为 null。</summary>
        protected ViewFactory Owner => owner;

        /// <summary>判断回调是否仍属于给定的借出生命周期。</summary>
        /// <param name="version">发起异步操作时记录的 <see cref="LifecycleVersion"/>。</param>
        protected internal bool IsLifecycleCurrent(long version)
        {
            return !isEnded && lifecycleVersion == version;
        }

        /// <summary>把资源凭证交给当前工厂统一结束。</summary>
        /// <param name="resource">本次资源使用的生命周期凭证。</param>
        /// <param name="lifecycleVersion">发起本次请求时捕获的 <see cref="LifecycleVersion"/>。</param>
        /// <returns>登记成功返回 true；版本过期或 View 已结束时凭证会立即结束并返回 false。</returns>
        protected bool TrackResource(IViewResource resource, long lifecycleVersion)
        {
            if (resource == null)
            {
                throw new ArgumentNullException(nameof(resource));
            }

            if (owner != null)
            {
                return owner.TrackResource(this, lifecycleVersion, resource);
            }

            resource.Release();
            return false;
        }

        /// <summary>从工厂注销并结束一个已登记的资源凭证。</summary>
        /// <param name="resource">之前登记过的资源凭证。</param>
        /// <param name="lifecycleVersion">登记该凭证时捕获的 <see cref="LifecycleVersion"/>。</param>
        /// <returns>成功由工厂结束或注销时返回 true。</returns>
        protected bool EndResource(IViewResource resource, long lifecycleVersion)
        {
            return owner != null && owner.ReleaseResource(this, lifecycleVersion, resource);
        }

        /// <summary>回收工厂在帧末通过接口调用；业务清理已在 View 结束时完成。</summary>
        void IRecycle.OnRecycle()
        {
            End();
            owner = null;
        }

        /// <summary>工厂完成活动登记后调用，开始一次新的借出生命周期。</summary>
        internal void Begin()
        {
            lifecycleVersion++;
            isEnded = false;
            OnCreate();
        }

        /// <summary>立即结束本次借出：先让生命周期失效，再执行子类业务清理。</summary>
        internal void End()
        {
            if (isEnded)
            {
                return;
            }

            isEnded = true;
            OnEnd();
        }

        /// <summary>绑定所属工厂；由工厂在登记前调用。</summary>
        internal void Attach(ViewFactory factory)
        {
            owner = factory;
        }

        /// <summary>子类建立本次借出的初始状态；此时资源尚未加载。</summary>
        protected virtual void OnCreate()
        {
        }

        /// <summary>子类解除业务订阅、绑定并放掉自己的引用。</summary>
        protected virtual void OnEnd()
        {
        }
    }
}
