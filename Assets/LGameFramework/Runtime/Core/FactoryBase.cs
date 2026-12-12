using System;
using System.Runtime.ExceptionServices;

namespace LGameFramework.Core
{
    /// <summary>统一托管业务对象的借出、立即清理和回收提交。活动记录和关联对象由具体工厂管理。</summary>
    public abstract class FactoryBase<TObject> where TObject : class, IFactoryObject
    {
        protected RecycleFactory Pool { get; }

        protected FactoryBase(RecycleFactory recycleFactory)
        {
            Pool = recycleFactory ?? throw new ArgumentNullException(nameof(recycleFactory));
        }

        /// <summary>按具体类型借出本工厂管理的对象，业务初始化和登记由子类完成。</summary>
        protected T Borrow<T>() where T : class, TObject, new()
        {
            return Pool.Create<T>();
        }

        /// <summary>
        /// 摘除索引后调用。自身清理失败仍执行关联清理；只有自身清理成功才提交回收。
        /// 关联清理使用摘索引时保留的状态，不再访问已结束的对象。全部尝试后重抛首个异常。
        /// </summary>
        protected void ReleaseObject<TState>(TObject item, TState state, Action<TState> releaseRelated)
        {
            Exception firstError = null;
            try
            {
                item.ReleaseInFactory();
            }
            catch (Exception exception)
            {
                firstError = exception;
            }

            bool canRecycle = firstError == null;
            try
            {
                releaseRelated?.Invoke(state);
            }
            catch (Exception exception)
            {
                RecordError(ref firstError, exception);
            }

            if (canRecycle)
            {
                try
                {
                    Pool.Recycle(item);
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

        /// <summary>创建异常由调用方原样抛出；回滚产生的异常只能作为次级错误报告。</summary>
        protected void RollbackCreate<TState>(TObject item, TState state, Action<TState> releaseRelated)
        {
            try
            {
                ReleaseObject(item, state, releaseRelated);
            }
            catch (Exception exception)
            {
                ExceptionService.Instance.Report(exception);
            }
        }

        /// <summary>保留首个错误，后续错误只报告，不覆盖原始异常。</summary>
        protected void RecordError(ref Exception firstError, Exception exception)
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
