namespace LGameFramework.Core
{
    /// <summary>提供托管对象归还工厂时的状态清理操作。</summary>
    public interface IRecycle
    {
        /// <summary>是否仍在借出状态，由回收工厂在借出和提交归还时设置。</summary>
        bool IsInUse { get; set; }

        /// <summary>清理本次使用留下的状态，由回收工厂在帧末调用。</summary>
        void Release();
    }
}
