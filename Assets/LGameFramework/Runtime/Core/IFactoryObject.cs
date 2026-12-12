namespace LGameFramework.Core
{
    /// <summary>业务工厂管理的托管对象。先结束本次业务，再由回收工厂在帧末入池。</summary>
    public interface IFactoryObject : IRecycle
    {
        /// <summary>仅由所属工厂在摘除活动记录后调用。对象自行清理，失败时不得复用。</summary>
        void ReleaseInFactory();
    }
}
