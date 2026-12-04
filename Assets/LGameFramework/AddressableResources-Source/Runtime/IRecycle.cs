namespace AddressableResources
{
    /// <summary>提供托管对象归还工厂时的状态清理操作。</summary>
    internal interface IRecycle
    {
        /// <summary>清理本次使用留下的状态。只有所属回收工厂负责调用。</summary>
        void Release();
    }
}
