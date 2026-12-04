namespace AddressableResources
{
    /// <summary>提供缓存清理所需的使用引用数与底层加载引用的归还操作。</summary>
    internal interface IResourceReference
    {
        int RefCount { get; }

        void Release();
    }
}
