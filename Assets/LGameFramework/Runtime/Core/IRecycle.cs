namespace LGameFramework.Core
{
    /// <summary>提供托管对象被回收时的被动回调。</summary>
    public interface IRecycle
    {
        /// <summary>是否仍在借出状态，由回收工厂在借出和提交回收时设置。</summary>
        bool IsInUse { get; set; }

        /// <summary>由回收工厂在帧末主动回收时调用；对象在此清理本次使用留下的状态。</summary>
        void OnRecycle();
    }
}
