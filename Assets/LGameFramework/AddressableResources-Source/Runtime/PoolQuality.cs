namespace AddressableResources
{
    /// <summary>全局对象池品质，用于在服务启动时选择各地址的容量和预热数。</summary>
    public enum PoolQuality
    {
        /// <summary>使用低品质配置。</summary>
        Low,

        /// <summary>使用中品质配置。</summary>
        Medium,

        /// <summary>使用高品质配置。</summary>
        High
    }
}
