namespace LGameFramework.Core
{
    /// <summary>提供回收工厂在对象入池前执行同步清理的被动回调。</summary>
    public interface IRecycle
    {
        /// <summary>默认未借出。Create 借出后为 true，Recycle 提交时立即变回 false。</summary>
        bool IsInUse { get; }

        /// <summary>
        /// 回收工厂处理待回收队列、对象入池前同步调用，通常在帧尾执行，关闭时也会处理。
        /// 实现方在此完成本次使用留下的收尾；接口不要求实现类型提供独立的立即结束钩子。
        /// </summary>
        void OnRecycle();
    }
}
