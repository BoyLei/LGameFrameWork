using System;
using System.Collections.Generic;
using UnityEngine;

namespace LGameFramework.Core
{
    /// <summary>为项目各模块按具体类型复用托管对象，在帧末回收已提交的对象。</summary>
    /// <remarks>请在 Unity 主线程使用。</remarks>
    public sealed class RecycleFactory : ServiceModule<RecycleFactory>
    {
        private readonly Dictionary<Type, ObjectPool<IRecycle>> availableByType = new Dictionary<Type, ObjectPool<IRecycle>>();
        private readonly Queue<IRecycle> pendingRecycles = new Queue<IRecycle>();
        private readonly Queue<FactoryObject> failedReleases = new Queue<FactoryObject>();
        private RecycleFrameDriver frameDriver;

        /// <summary>由宿主取得本次运行共用的回收工厂。</summary>
        public static RecycleFactory Init()
        {
            return Instance;
        }

        /// <summary>在应用宿主上启用框架的帧末回收驱动。</summary>
        public static RecycleFactory Init(Transform host)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            RecycleFactory factory = Instance;
            if (factory.frameDriver != null && factory.frameDriver.transform != host)
            {
                throw new InvalidOperationException("The recycle factory already has a frame driver.");
            }

            if (!host.TryGetComponent(out RecycleFrameDriver driver))
            {
                driver = host.gameObject.AddComponent<RecycleFrameDriver>();
            }

            factory.frameDriver = driver;
            driver.Bind(factory);
            return factory;
        }

        /// <summary>处理当前待回收的对象并清空托管对象库存。</summary>
        public override void Release()
        {
            if (frameDriver != null)
            {
                frameDriver.Bind(null);
            }

            frameDriver = null;
            try
            {
                ProcessPendingRecycles();
            }
            finally
            {
                pendingRecycles.Clear();
                failedReleases.Clear();
                availableByType.Clear();
            }
        }

        /// <summary>借出普通托管对象。业务对象必须由所属工厂初始化并登记。</summary>
        public T Create<T>() where T : Recyclable, new()
        {
            if (typeof(FactoryObject).IsAssignableFrom(typeof(T)))
            {
                throw new InvalidOperationException("Use the owning factory to create a business object.");
            }

            return Borrow<T>();
        }

        internal T Borrow<T>() where T : Recyclable, new()
        {
            ObjectPool<IRecycle> available = GetAvailablePool(typeof(T));
            T item = (T)available.Get() ?? new T();
            item.IsInUse = true;
            return item;
        }

        /// <summary>主动提交在用对象等待帧末回收。调用前须从持久状态和待执行操作中移除该对象。</summary>
        /// <remarks>提交后停止访问对象。帧末回收成功后，对象才可再次借出。</remarks>
        /// <exception cref="ArgumentNullException">对象为空。</exception>
        /// <exception cref="InvalidOperationException">对象由业务工厂管理，或不处于在用状态。</exception>
        public void Recycle(Recyclable item)
        {
            if (item is FactoryObject)
            {
                throw new InvalidOperationException("Use the owning factory to release a business object.");
            }

            Submit(item);
        }

        internal void Submit(Recyclable item)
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

        /// <summary>结束失败对象的借用，隔离至对应回收批次，不重试清理，也不允许复借。</summary>
        internal void Quarantine(FactoryObject failed)
        {
            failed.IsInUse = false;
            failedReleases.Enqueue(failed);
        }

        /// <summary>处理正常回收并解除对隔离对象的引用。隔离对象不执行 OnRecycle。</summary>
        /// <remarks>宿主在 Unity 主线程每帧末调用；对象通过被动的 <see cref="IRecycle.OnRecycle"/> 完成清理。回收期间提交的对象留到下一轮。</remarks>
        internal void ProcessPendingRecycles()
        {
            int count = pendingRecycles.Count;
            int failedCount = failedReleases.Count;
            for (int index = 0; index < count; index++)
            {
                RecycleItem(pendingRecycles.Dequeue());
            }

            if (pendingRecycles.Count == 0)
            {
                failedReleases.Clear();
                return;
            }

            // 回调中新增的普通归还留到下一批，对应的隔离记录也必须保留。
            for (int index = 0; index < failedCount; index++)
            {
                failedReleases.Dequeue();
            }
        }

        /// <summary>工厂主动回收单个对象：调用对象的被动清理回调，成功后按实际类型入池；失败报告后丢弃。</summary>
        /// <param name="item">已从待回收队列取出的对象。</param>
        private void RecycleItem(IRecycle item)
        {
            // 即使调用方违规提前提交，清理失败的同一实例也不能进入库存。
            foreach (FactoryObject failed in failedReleases)
            {
                if (ReferenceEquals(item, failed))
                {
                    return;
                }
            }

            try
            {
                item.OnRecycle();
            }
            catch (Exception exception)
            {
                ExceptionService.Instance.Report(exception);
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
