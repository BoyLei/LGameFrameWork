using System.Collections.Generic;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>记录一次真实实例化的归属、借还状态与空闲起点。</summary>
    internal sealed class InstanceRecord
    {
        internal ResourceRuntime Runtime { get; set; }

        internal GameObject Instance { get; set; }

        internal PrefabEntry Prefab { get; set; }

        internal InstanceState State { get; set; }

        internal double IdleSince { get; set; } = -1;

        internal LinkedListNode<InstanceRecord> Node { get; set; }
    }
}
