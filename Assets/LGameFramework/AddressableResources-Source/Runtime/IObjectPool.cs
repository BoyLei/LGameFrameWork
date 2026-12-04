namespace AddressableResources
{
    /// <summary>提供按唯一键登记对象池和释放空闲库存的统一契约。</summary>
    public interface IObjectPool
    {
        /// <summary>当前池在管理器内的唯一键。</summary>
        string Key { get; }

        /// <summary>池中空闲库存的条目数。</summary>
        int Count { get; }

        /// <summary>清空空闲库存。</summary>
        void Release();
    }

    /// <summary>提供类型安全的对象借还操作。</summary>
    /// <typeparam name="T">池保存的引用类型。</typeparam>
    public interface IObjectPool<T> : IObjectPool where T : class
    {
        /// <summary>将一个已结束使用的对象归还到池。</summary>
        /// <param name="item">要存入空闲库存的对象。</param>
        void Put(T item);

        /// <summary>取出一个空闲对象，取空时返回 null。</summary>
        T Get();
    }
}
