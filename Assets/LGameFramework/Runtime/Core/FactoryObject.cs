using System;

namespace LGameFramework.Core
{
    /// <summary>业务工厂对象的共用状态和入池校验。普通回收凭证不承担业务生命周期。</summary>
    public abstract class FactoryObject : Recyclable, IFactoryObject
    {
        /// <summary>工厂在借出后置为 false，在调用对象清理前置为 true。</summary>
        public bool IsEnded { get; internal set; }

        /// <summary>所属工厂摘除登记并标记业务结束后，对象自行清理持有的状态。</summary>
        protected internal abstract void ReleaseInFactory();

        /// <summary>业务已经结束的对象才可入池；具体业务清理在退役时完成。</summary>
        protected sealed override void OnRecycle()
        {
            if (!IsEnded)
            {
                throw new InvalidOperationException("业务对象尚未结束，不能回收。");
            }
        }
    }
}
