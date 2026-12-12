using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace AddressableResources
{
    /// <summary>维护一个 Prefab 地址的加载句柄、缓存时间及所有已登记实例的借还状态。</summary>
    internal sealed class PrefabRecord : IResourceReference, IRecycle
    {
        private readonly Dictionary<GameObject, (long Id, long BorrowVersion, InstanceState State)> instances =
            new Dictionary<GameObject, (long Id, long BorrowVersion, InstanceState State)>(ObjectReferenceComparer.Instance);

        internal string Address { get; private set; }
        public AsyncOperationHandle Handle { get; private set; }
        public int RefCount => instances.Count;
        public double IdleSince { get; set; }

        internal void Initialize(string address, AsyncOperationHandle handle, double now)
        {
            Address = address;
            Handle = handle;
            IdleSince = now;
        }

        internal void RegisterInstance(GameObject instance, long instanceId)
        {
            instances.Add(instance, (instanceId, 0, InstanceState.Reserved));
            IdleSince = -1;
        }

        internal void MarkPooled(GameObject instance)
        {
            var state = instances[instance];
            state.State = InstanceState.Pooled;
            instances[instance] = state;
        }

        internal (long Id, long BorrowVersion) Borrow(GameObject instance)
        {
            var state = instances[instance];
            state.BorrowVersion++;
            state.State = InstanceState.Borrowed;
            instances[instance] = state;
            return (state.Id, state.BorrowVersion);
        }

        internal bool IsBorrowed(GameObject instance, long borrowVersion)
        {
            var state = instances[instance];
            return state.State == InstanceState.Borrowed && state.BorrowVersion == borrowVersion;
        }

        internal bool TryBeginReturn(GameObject instance, long borrowVersion)
        {
            var state = instances[instance];
            if (state.State != InstanceState.Borrowed || state.BorrowVersion != borrowVersion)
            {
                return false;
            }

            state.State = InstanceState.Reserved;
            instances[instance] = state;
            return true;
        }

        internal bool TryMarkDestroying(GameObject instance, out bool wasPooled)
        {
            var state = instances[instance];
            wasPooled = state.State == InstanceState.Pooled;
            if (state.State == InstanceState.Destroying)
            {
                return false;
            }

            state.State = InstanceState.Destroying;
            instances[instance] = state;
            return true;
        }

        internal long RemoveInstance(GameObject instance, out bool wasPooled)
        {
            var state = instances[instance];
            instances.Remove(instance);
            wasPooled = state.State == InstanceState.Pooled;
            return state.Id;
        }

        public bool IsInUse { get; private set; }

        void IRecycle.SetInUse(bool value) => IsInUse = value;

        void IRecycle.OnRecycle()
        {
            instances.Clear();
            Address = null;
            Handle = default;
            IdleSince = 0;
        }
    }
}
