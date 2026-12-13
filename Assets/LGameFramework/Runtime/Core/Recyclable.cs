namespace LGameFramework.Core
{
    /// <summary>托管池对象共用的借用状态。只有回收工厂可以写入，业务代码只读。</summary>
    public abstract class Recyclable : IRecycle
    {
        /// <summary>借出时为 true；提交回收即为 false，帧末清理成功后才能复用。</summary>
        public bool IsInUse { get; internal set; }

        void IRecycle.OnRecycle() => OnRecycle();

        /// <summary>回收工厂在入池前调用；抛出异常时不再复用该对象。</summary>
        protected abstract void OnRecycle();
    }
}
