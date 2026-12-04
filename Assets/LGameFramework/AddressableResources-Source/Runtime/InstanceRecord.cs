using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>记录一次真实实例化的归属、借还状态与空闲起点。</summary>
    internal sealed class InstanceRecord : IRecycle
    {
        internal long InstanceId { get; set; }

        internal long BorrowVersion { get; set; }

        internal GameObject Instance { get; set; }

        internal PrefabEntry Prefab { get; set; }

        internal InstanceState State { get; set; }

        internal double IdleSince { get; set; } = -1;

        internal LinkedListNode<InstanceRecord> Node { get; }

        bool IRecycle.IsInUse { get; set; }

        public InstanceRecord()
        {
            Node = new LinkedListNode<InstanceRecord>(this);
        }

        void IRecycle.Release()
        {
            InstanceId = 0;
            BorrowVersion = 0;
            Instance = null;
            Prefab = null;
            State = InstanceState.Dead;
            IdleSince = -1;
        }
    }
}
