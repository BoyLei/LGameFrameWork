using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>记录一次真实实例化的归属和借还状态。</summary>
    internal sealed class InstanceRecord : IRecycle
    {
        internal long InstanceId { get; set; }

        internal long BorrowVersion { get; set; }

        internal GameObject Instance { get; set; }

        internal PrefabEntry Prefab { get; set; }

        internal InstanceState State { get; set; }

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
        }
    }
}
