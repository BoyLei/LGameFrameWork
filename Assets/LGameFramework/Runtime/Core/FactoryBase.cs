using System;

namespace LGameFramework.Core
{
    /// <summary>负责借出、结束对象业务和回收分流。活动登记与归属校验由具体工厂负责。</summary>
    public abstract class FactoryBase<TObject> where TObject : FactoryObject
    {
        protected RecycleFactory Pool { get; }

        protected FactoryBase(RecycleFactory recycleFactory)
        {
            Pool = recycleFactory ?? throw new ArgumentNullException(nameof(recycleFactory));
        }

        /// <summary>只借出实例。子工厂完成业务初始化和登记后才能交付给调用方。</summary>
        protected T Borrow<T>() where T : TObject, new()
        {
            T item = Pool.Borrow<T>();
            item.IsEnded = false;
            return item;
        }

        /// <summary>对象自身清理成功就提交回收；失败则隔离并抛出原异常。提交错误不属于清理失败。</summary>
        protected void ReleaseAndRecycle(TObject item)
        {
            ReleaseObject(item);
            Submit(item);
        }

        /// <summary>对象自身已清理成功，且具体工厂已处理完关联凭证时提交回收。</summary>
        protected void Submit(TObject item)
        {
            Pool.Submit(item);
        }

        /// <summary>结束自身，失败时隔离并重抛。View 需要在此后先释放凭证，再提交回收。</summary>
        protected void ReleaseObject(TObject item)
        {
            item.IsEnded = true;
            try
            {
                item.ReleaseInFactory();
            }
            catch
            {
                Pool.Quarantine(item);
                throw;
            }
        }
    }
}
