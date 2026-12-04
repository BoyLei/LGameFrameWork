using System.Collections.Generic;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>登记已交给服务的 Prefab 加载条目与真实实例，维护两者的归属和实例引用数。</summary>
    internal sealed class ResourceRuntime
    {
        private readonly Dictionary<string, PrefabEntry> prefabEntries = new Dictionary<string, PrefabEntry>();
        private readonly Dictionary<GameObject, InstanceRecord> recordsByInstance =
            new Dictionary<GameObject, InstanceRecord>(ObjectReferenceComparer.Instance);
        private readonly LinkedList<InstanceRecord> instanceRecords = new LinkedList<InstanceRecord>();

        private LinkedListNode<InstanceRecord> scanCursor;

        internal int LiveInstanceCount => instanceRecords.Count;

        internal bool TryGetPrefabEntry(string address, out PrefabEntry entry)
        {
            return prefabEntries.TryGetValue(address, out entry);
        }

        internal void RegisterPrefabEntry(PrefabEntry entry)
        {
            prefabEntries.Add(entry.Key, entry);
        }

        internal void UnregisterPrefabEntry(PrefabEntry entry)
        {
            prefabEntries.Remove(entry.Key);
        }

        internal InstanceRecord RegisterInstance(PrefabEntry entry, GameObject instance)
        {
            var record = new InstanceRecord
            {
                Runtime = this,
                Instance = instance,
                Prefab = entry,
                State = InstanceState.Reserved
            };
            recordsByInstance.Add(instance, record);
            record.Node = instanceRecords.AddLast(record);
            entry.RefCount++;
            entry.IdleSince = -1;
            return record;
        }

        internal InstanceRecord GetInstanceRecord(GameObject instance)
        {
            return recordsByInstance[instance];
        }

        /// <summary>按登记顺序轮转读取下一条记录。调用方须保证至少有一条记录。</summary>
        internal InstanceRecord GetNextInstanceRecord()
        {
            LinkedListNode<InstanceRecord> current = scanCursor ?? instanceRecords.First;
            scanCursor = current.Next;
            return current.Value;
        }

        /// <summary>移除调用方已确认销毁的实例。最后一个实例销毁后开始缓存计时。</summary>
        internal void ConfirmDestroyedInstance(InstanceRecord record, double now)
        {
            recordsByInstance.Remove(record.Instance);
            record.State = InstanceState.Dead;
            if (--record.Prefab.RefCount == 0)
            {
                record.Prefab.IdleSince = now;
            }

            instanceRecords.Remove(record.Node);
            record.Node = null;
        }
    }
}
