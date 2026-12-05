using UnityEngine.ResourceManagement.AsyncOperations;

namespace AddressableResources
{
    /// <summary>记录普通资源的加载句柄和成功交付后尚未归还的使用次数。</summary>
    internal sealed class AssetEntry : IResourceReference
    {
        public AsyncOperationHandle Handle { get; }
        public int RefCount { get; set; }
        public double IdleSince { get; set; }

        internal AssetEntry(AsyncOperationHandle handle, double idleSince)
        {
            Handle = handle;
            IdleSince = idleSince;
        }
    }
}
