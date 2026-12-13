namespace LGameFramework.Core
{
    /// <summary>业务工厂管理的托管对象。先结束本次业务，再由回收工厂在帧末入池。</summary>
    public interface IFactoryObject : IRecycle
    {
        /// <summary>本次业务是否已结束；与是否已提交回收是两个独立状态。</summary>
        bool IsEnded { get; }
    }
}
