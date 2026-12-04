using System;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>资源服务交付的 Prefab 实例，提供 GameObject 访问和实例归还。</summary>
    /// <remarks>归还后由调用方结束对实例的使用，旧凭证无法访问后续借出的实例。</remarks>
    public readonly struct SpawnedInstance
    {
        private readonly WeakReference<ResourceRuntime> instanceResolver;
        private readonly long instanceId;
        private readonly long borrowVersion;

        /// <summary>本次借出的 Unity 对象。实例已归还或销毁时返回 null。</summary>
        public GameObject GameObject
        {
            get
            {
                if (instanceResolver != null &&
                    instanceResolver.TryGetTarget(out ResourceRuntime runtime) &&
                    runtime.TryGetBorrowedInstanceRecord(instanceId, borrowVersion, out InstanceRecord record))
                {
                    return record.Instance != null ? record.Instance : null;
                }

                return null;
            }
        }

        internal SpawnedInstance(ResourceRuntime runtime, InstanceRecord record)
        {
            instanceResolver = runtime.InstanceResolver;
            instanceId = record.InstanceId;
            borrowVersion = record.BorrowVersion;
        }

        internal bool TryGetBorrowedInstanceRecord(ResourceRuntime runtime, out InstanceRecord record)
        {
            if (ReferenceEquals(instanceResolver, runtime.InstanceResolver))
            {
                return runtime.TryGetBorrowedInstanceRecord(instanceId, borrowVersion, out record);
            }

            record = null;
            return false;
        }
    }
}
