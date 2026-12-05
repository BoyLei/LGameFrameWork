using UnityEngine.ResourceManagement.AsyncOperations;

namespace AddressableResources
{
    /// <summary>提供资源账本判断缓存是否可淘汰所需的数据。</summary>
    internal interface IResourceReference
    {
        AsyncOperationHandle Handle { get; }

        int RefCount { get; }

        double IdleSince { get; }
    }
}
