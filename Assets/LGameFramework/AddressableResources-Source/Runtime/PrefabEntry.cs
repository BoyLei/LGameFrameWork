using LGameFramework.Core;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace AddressableResources
{
    /// <summary>持有 Prefab 的加载句柄和已登记且尚未确认销毁的实例数。</summary>
    internal sealed class PrefabEntry : IResourceReference, IRecycle
    {
        internal string Key { get; private set; }
        internal AsyncOperationHandle Handle { get; private set; }
        internal int RefCount { get; set; }
        internal double IdleSince { get; set; }

        internal void Initialize(string key, AsyncOperationHandle handle, double idleSince)
        {
            Key = key;
            Handle = handle;
            IdleSince = idleSince;
        }

        int IResourceReference.RefCount => RefCount;

        bool IRecycle.IsInUse { get; set; }

        void IResourceReference.Release()
        {
            Addressables.Release(Handle);
        }

        void IRecycle.Release()
        {
            Key = null;
            Handle = default;
            RefCount = 0;
            IdleSince = 0;
        }
    }
}
