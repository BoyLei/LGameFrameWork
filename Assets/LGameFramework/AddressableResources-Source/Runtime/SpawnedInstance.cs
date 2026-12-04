using UnityEngine;

namespace AddressableResources
{
    /// <summary>资源服务交付的 Prefab 实例，提供 GameObject 访问和实例归还。</summary>
    /// <remarks>归还后由调用方结束对实例的使用。</remarks>
    public readonly struct SpawnedInstance
    {
        private readonly InstanceRecord record;

        /// <summary>此值关联的 Unity 对象。</summary>
        public GameObject GameObject => record == null ? null : record.Instance;

        internal InstanceRecord Record => record;

        internal SpawnedInstance(InstanceRecord record)
        {
            this.record = record;
        }
    }
}
