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

        /// <summary>结束对象自身。成功归还到待回收队列，失败隔离并保留原异常。</summary>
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

            Pool.Recycle(item);
        }
    }
}
