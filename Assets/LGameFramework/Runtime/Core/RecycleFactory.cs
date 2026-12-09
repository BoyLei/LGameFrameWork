using System;
using System.Collections.Generic;

namespace LGameFramework.Core
{
    /// <summary>为项目各模块按具体类型复用托管对象，在帧末回收已提交的对象。</summary>
    /// <remarks>请在 Unity 主线程使用。</remarks>
    public sealed class RecycleFactory : ServiceModule<RecycleFactory>
    {
        private readonly Dictionary<Type, ObjectPool<IRecycle>> availableByType = new Dictionary<Type, ObjectPool<IRecycle>>();
        private readonly Queue<IRecycle> pendingRecycles = new Queue<IRecycle>();

        private Action<Exception> reportRecycleException;

        /// <summary>由宿主初始化项目共用的回收工厂，并提供回收异常的报告入口。</summary>
        public static RecycleFactory Init(Action<Exception> reportException)
        {
            if (reportException == null)
            {
                throw new ArgumentNullException(nameof(reportException));
            }

            RecycleFactory service = Instance;
            service.reportRecycleException = reportException;
            return service;
        }

        /// <summary>处理当前待回收的对象并清空托管对象库存。</summary>
        public override void Release()
        {
            try
            {
                ProcessPendingRecycles(reportRecycleException);
            }
            finally
            {
                pendingRecycles.Clear();
                availableByType.Clear();
                reportRecycleException = null;
            }
        }

        /// <summary>按具体类型借出一个对象，空闲池为空时创建新对象。</summary>
        public T Create<T>() where T : class, IRecycle, new()
        {
            ObjectPool<IRecycle> available = GetAvailablePool(typeof(T));
            T item = (T)available.Get() ?? new T();
            item.IsInUse = true;
            return item;
        }

        /// <summary>主动提交在用对象等待帧末回收。调用前须从持久状态和待执行操作中移除该对象。</summary>
        /// <remarks>提交后停止访问对象。帧末回收成功后，对象才可再次借出。</remarks>
        /// <exception cref="ArgumentNullException">对象为空。</exception>
        /// <exception cref="InvalidOperationException">对象不处于在用状态。</exception>
        public void Recycle(IRecycle item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (!item.IsInUse)
            {
                throw new InvalidOperationException("The object is not in use.");
            }

            item.IsInUse = false;
            pendingRecycles.Enqueue(item);
        }

        /// <summary>主动回收本轮待处理对象，回收失败时报告异常并继续处理剩余对象。</summary>
        /// <remarks>宿主在 Unity 主线程每帧末调用；对象通过被动的 <see cref="IRecycle.OnRecycle"/> 完成清理。回收期间提交的对象留到下一轮。</remarks>
        /// <param name="reportException">非空的回收异常报告回调。</param>
        public void ProcessPendingRecycles(Action<Exception> reportException)
        {
            int count = pendingRecycles.Count;
            for (int index = 0; index < count; index++)
            {
                RecycleItem(pendingRecycles.Dequeue(), reportException);
            }
        }

        /// <summary>工厂主动回收单个对象：调用对象的被动清理回调，成功后按实际类型入池；失败报告后丢弃。</summary>
        /// <param name="item">已从待回收队列取出的对象。</param>
        /// <param name="reportException">非空的回收异常报告回调。</param>
        private void RecycleItem(IRecycle item, Action<Exception> reportException)
        {
            try
            {
                item.OnRecycle();
            }
            catch (Exception exception)
            {
                reportException(exception);
                return;
            }

            GetAvailablePool(item.GetType()).Put(item);
        }

        private ObjectPool<IRecycle> GetAvailablePool(Type type)
        {
            if (!availableByType.TryGetValue(type, out ObjectPool<IRecycle> available))
            {
                available = new ObjectPool<IRecycle>();
                availableByType.Add(type, available);
            }

            return available;
        }
    }
}
