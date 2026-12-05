using System;
using System.Collections.Generic;

namespace LGameFramework.Core
{
    /// <summary>为项目各模块按具体类型复用托管对象，在帧末清理已提交归还的对象。</summary>
    /// <remarks>请在 Unity 主线程使用。</remarks>
    public sealed class RecycleFactory : ServiceModule<RecycleFactory>
    {
        private readonly Dictionary<Type, ObjectPool<IRecycle>> availableByType = new Dictionary<Type, ObjectPool<IRecycle>>();
        private readonly Queue<IRecycle> pendingReleases = new Queue<IRecycle>();

        private Action<Exception> reportReleaseException;

        /// <summary>由宿主初始化项目共用的回收工厂，并提供释放工厂时的异常报告入口。</summary>
        public static RecycleFactory Init(Action<Exception> reportException)
        {
            if (reportException == null)
            {
                throw new ArgumentNullException(nameof(reportException));
            }

            RecycleFactory service = Instance;
            service.reportReleaseException = reportException;
            return service;
        }

        /// <summary>处理当前待归还的对象并清空托管对象库存。</summary>
        public override void Release()
        {
            try
            {
                ProcessPendingReleases(reportReleaseException);
            }
            finally
            {
                pendingReleases.Clear();
                availableByType.Clear();
                reportReleaseException = null;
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

        /// <summary>提交归还在用对象。调用前须从持久状态和待执行操作中移除该对象。</summary>
        /// <remarks>提交后停止访问对象。帧末清理成功后，对象才可再次借出。</remarks>
        /// <exception cref="ArgumentNullException">对象为空。</exception>
        /// <exception cref="InvalidOperationException">对象不处于在用状态。</exception>
        public void Release(IRecycle item)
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
            pendingReleases.Enqueue(item);
        }

        /// <summary>清理本轮待归还对象，清理失败时报告异常并继续处理剩余对象。</summary>
        /// <remarks>宿主在 Unity 主线程每帧末调用。清理期间提交的归还留到下一轮。</remarks>
        /// <param name="reportException">非空的清理异常报告回调。</param>
        public void ProcessPendingReleases(Action<Exception> reportException)
        {
            int count = pendingReleases.Count;
            for (int index = 0; index < count; index++)
            {
                IRecycle item = pendingReleases.Dequeue();
                try
                {
                    item.Release();
                }
                catch (Exception exception)
                {
                    reportException(exception);
                    continue;
                }

                GetAvailablePool(item.GetType()).Put(item);
            }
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
