namespace AddressableResources
{
    /// <summary>已登记的 Prefab 实例在借还与销毁流程中的状态。</summary>
    internal enum InstanceState
    {
        Reserved,
        Borrowed,
        Pooled,
        Destroying
    }
}
