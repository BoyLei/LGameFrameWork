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
                if (instanceResolver != null && instanceResolver.TryGetTarget(out ResourceRuntime runtime))
                {
                    return runtime.ResolveBorrowedInstance(instanceId, borrowVersion);
                }

                return null;
            }
        }

        internal SpawnedInstance(ResourceRuntime runtime, long instanceId, long borrowVersion)
        {
            instanceResolver = runtime.InstanceResolver;
            this.instanceId = instanceId;
            this.borrowVersion = borrowVersion;
        }

        internal bool TryBeginReturn(ResourceRuntime runtime, out GameObject instance, out string address)
        {
            if (ReferenceEquals(instanceResolver, runtime.InstanceResolver))
            {
                return runtime.TryBeginReturn(instanceId, borrowVersion, out instance, out address);
            }

            instance = null;
            address = null;
            return false;
        }
    }
}
