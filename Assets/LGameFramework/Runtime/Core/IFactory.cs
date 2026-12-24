namespace LGameFramework.Core
{
    /// <summary>适用于无需业务参数即可交付可用对象的工厂。</summary>
    public interface IFactory<TObject> where TObject : class, IFactoryObject
    {
        /// <summary>创建指定类型的可用对象。</summary>
        T Create<T>() where T : TObject, new();

        /// <summary>结束活动对象；不属于本工厂或已结束时返回 false，清理失败时重抛首个异常。</summary>
        bool Release(TObject item);
    }
}
