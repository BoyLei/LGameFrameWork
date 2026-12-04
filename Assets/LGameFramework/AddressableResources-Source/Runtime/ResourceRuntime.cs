using System;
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
        private readonly Dictionary<long, InstanceRecord> recordsById = new Dictionary<long, InstanceRecord>();
        private readonly LinkedList<InstanceRecord> instanceRecords = new LinkedList<InstanceRecord>();

        private LinkedListNode<InstanceRecord> scanCursor;
        private long nextInstanceId;

        internal WeakReference<ResourceRuntime> InstanceResolver { get; }

        internal int LiveInstanceCount => instanceRecords.Count;

        internal ResourceRuntime()
        {
            InstanceResolver = new WeakReference<ResourceRuntime>(this);
        }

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

        internal void RegisterInstance(InstanceRecord record, PrefabEntry entry, GameObject instance)
        {
            record.InstanceId = ++nextInstanceId;
            record.Instance = instance;
            record.Prefab = entry;
            record.State = InstanceState.Reserved;
            recordsByInstance.Add(instance, record);
            recordsById.Add(record.InstanceId, record);
            instanceRecords.AddLast(record.Node);
            entry.RefCount++;
            entry.IdleSince = -1;
        }

        internal InstanceRecord GetInstanceRecord(GameObject instance)
        {
            return recordsByInstance[instance];
        }

        internal bool TryGetBorrowedInstanceRecord(long instanceId, long borrowVersion, out InstanceRecord record)
        {
            return recordsById.TryGetValue(instanceId, out record) &&
                record.State == InstanceState.Borrowed && record.BorrowVersion == borrowVersion;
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
            if (--record.Prefab.RefCount == 0)
            {
                record.Prefab.IdleSince = now;
            }

            UnregisterInstance(record);
        }

        /// <summary>移除实例追踪。终止服务时所有 Prefab 句柄一并归还，无需更新计数。</summary>
        internal void UnregisterInstance(InstanceRecord record)
        {
            recordsByInstance.Remove(record.Instance);
            recordsById.Remove(record.InstanceId);
            record.State = InstanceState.Dead;
            instanceRecords.Remove(record.Node);
        }
    }
}
