using System;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace AddressableResources
{
    /// <summary>持有普通资源的加载句柄和成功交付后尚未归还的使用次数。</summary>
    internal sealed class AssetEntry : IResourceReference
    {
        internal (string Address, Type AssetType) Key { get; }
        internal AsyncOperationHandle Handle { get; }
        internal int RefCount { get; set; }
        internal double IdleSince { get; set; }

        internal AssetEntry((string Address, Type AssetType) key, AsyncOperationHandle handle, double idleSince)
        {
            Key = key;
            Handle = handle;
            IdleSince = idleSince;
        }

        int IResourceReference.RefCount => RefCount;

        void IResourceReference.Release()
        {
            Addressables.Release(Handle);
        }
    }
}
