using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>维护资源句柄、实例及普通资产交付的账本，负责追踪记录的创建和回收。</summary>
    internal sealed class ResourceRuntime
    {
        private readonly RecycleFactory recycleFactory;
        private readonly Dictionary<(string Address, Type AssetType), IResourceReference> entriesByKey =
            new Dictionary<(string Address, Type AssetType), IResourceReference>();
        private readonly LinkedList<(string Address, Type AssetType)> resourceKeys =
            new LinkedList<(string Address, Type AssetType)>();
        private readonly Dictionary<UObject, List<AssetEntry>> assetDeliveries =
            new Dictionary<UObject, List<AssetEntry>>(ObjectReferenceComparer.Instance);
        private readonly Dictionary<GameObject, LinkedListNode<(GameObject Instance, PrefabRecord Prefab)>> nodesByInstance =
            new Dictionary<GameObject, LinkedListNode<(GameObject Instance, PrefabRecord Prefab)>>(ObjectReferenceComparer.Instance);
        private readonly Dictionary<long, GameObject> instancesById = new Dictionary<long, GameObject>();
        private readonly LinkedList<(GameObject Instance, PrefabRecord Prefab)> instances =
            new LinkedList<(GameObject Instance, PrefabRecord Prefab)>();

        private LinkedListNode<(string Address, Type AssetType)> entryCursor;
        private LinkedListNode<(GameObject Instance, PrefabRecord Prefab)> scanCursor;
        private long nextInstanceId;

        internal WeakReference<ResourceRuntime> InstanceResolver { get; }

        internal int LiveInstanceCount => instances.Count;

        internal int ResourceCount => resourceKeys.Count;

        internal IEnumerable<(string Address, Type AssetType)> ResourceKeys => resourceKeys;

        internal ResourceRuntime(RecycleFactory recycleFactory)
        {
            this.recycleFactory = recycleFactory;
            InstanceResolver = new WeakReference<ResourceRuntime>(this);
        }

        internal bool TryGetHandle((string Address, Type AssetType) key, out AsyncOperationHandle handle)
        {
            if (entriesByKey.TryGetValue(key, out IResourceReference entry))
            {
                handle = entry.Handle;
                return true;
            }

            handle = default;
            return false;
        }

        /// <summary>重试时只摘除原批次零引用的失败条目，不动其他等待者已启动的新加载。</summary>
        internal bool TryTakeFailedResource((string Address, Type AssetType) key, AsyncOperationHandle failed)
        {
            if (!entriesByKey.TryGetValue(key, out IResourceReference entry) ||
                !entry.Handle.Equals(failed) || entry.RefCount != 0)
            {
                return false;
            }

            TakeResource(resourceKeys.Find(key));
            return true;
        }

        /// <summary>登记已由调用方获取的句柄。调用方负责实际加载与释放 Addressables 句柄。</summary>
        internal void RegisterResource((string Address, Type AssetType) key, AsyncOperationHandle handle, double now)
        {
            if (entriesByKey.ContainsKey(key))
            {
                throw new InvalidOperationException("Resource is already registered: " + key.Address);
            }

            IResourceReference entry;
            if (key.AssetType == typeof(GameObject))
            {
                PrefabRecord prefab = recycleFactory.Create<PrefabRecord>();
                prefab.Initialize(key.Address, handle, now);
                entry = prefab;
            }
            else
            {
                entry = new AssetEntry(handle, now);
            }

            entriesByKey.Add(key, entry);
            resourceKeys.AddLast(key);
        }

        internal void RegisterAssetDelivery((string Address, Type AssetType) key, UObject asset)
        {
            var entry = (AssetEntry)entriesByKey[key];
            if (!assetDeliveries.TryGetValue(asset, out List<AssetEntry> ledger))
            {
                ledger = new List<AssetEntry>();
                assetDeliveries.Add(asset, ledger);
            }

            ledger.Add(entry);
            entry.RefCount++;
            entry.IdleSince = -1;
        }

        internal bool ReleaseAssetDelivery(UObject asset, double now)
        {
            // 比较托管引用，使 Unity 已销毁的对象也能归还对应的使用次数。
            if (ReferenceEquals(asset, null) || !assetDeliveries.TryGetValue(asset, out List<AssetEntry> ledger))
            {
                return false;
            }

            int lastIndex = ledger.Count - 1;
            AssetEntry entry = ledger[lastIndex];
            ledger.RemoveAt(lastIndex);
            if (ledger.Count == 0)
            {
                assetDeliveries.Remove(asset);
            }

            if (--entry.RefCount == 0)
            {
                entry.IdleSince = now;
            }

            return true;
        }

        internal void ClearAssetDeliveries()
        {
            assetDeliveries.Clear();
        }

        /// <summary>检查轮转中的下一个缓存条目，摘除符合条件的条目并返还其底层句柄。</summary>
        internal bool TryTakeEvictableResource(
            double now, float prefabIdleSeconds, float assetIdleSeconds,
            Func<(string Address, Type AssetType), bool> hasPendingRequests, out AsyncOperationHandle handle)
        {
            LinkedListNode<(string Address, Type AssetType)> node = entryCursor ?? resourceKeys.First;
            entryCursor = node.Next;

            IResourceReference entry = entriesByKey[node.Value];
            float idleSeconds = entry is PrefabRecord ? prefabIdleSeconds : assetIdleSeconds;
            if (entry.Handle.IsDone && entry.RefCount == 0 && !hasPendingRequests(node.Value) &&
                (entry.Handle.Status == AsyncOperationStatus.Failed || now - entry.IdleSince >= idleSeconds))
            {
                handle = TakeResource(node);
                return true;
            }

            handle = default;
            return false;
        }

        /// <summary>关闭服务时逐个摘除剩余条目并返还底层句柄。</summary>
        internal bool TryTakeRemainingResource(out (string Address, Type AssetType) key, out AsyncOperationHandle handle)
        {
            if (resourceKeys.First == null)
            {
                key = default;
                handle = default;
                return false;
            }

            key = resourceKeys.First.Value;
            handle = TakeResource(resourceKeys.First);
            return true;
        }

        private AsyncOperationHandle TakeResource(LinkedListNode<(string Address, Type AssetType)> node)
        {
            IResourceReference entry = entriesByKey[node.Value];
            AsyncOperationHandle handle = entry.Handle;
            if (ReferenceEquals(entryCursor, node))
            {
                entryCursor = node.Next;
            }

            entriesByKey.Remove(node.Value);
            resourceKeys.Remove(node);
            if (entry is PrefabRecord prefab)
            {
                recycleFactory.Recycle(prefab);
            }

            return handle;
        }

        /// <summary>将真实实例登记到对应的 Prefab 记录，并建立查找与轮转索引。</summary>
        internal void RegisterInstance(string address, GameObject instance)
        {
            var prefab = (PrefabRecord)entriesByKey[(address, typeof(GameObject))];
            long instanceId = ++nextInstanceId;
            prefab.RegisterInstance(instance, instanceId);
            nodesByInstance.Add(instance, instances.AddLast((instance, prefab)));
            instancesById.Add(instanceId, instance);
        }

        internal void MarkInstancePooled(GameObject instance)
        {
            nodesByInstance[instance].Value.Prefab.MarkPooled(instance);
        }

        internal SpawnedInstance BorrowInstance(GameObject instance)
        {
            (long id, long borrowVersion) = nodesByInstance[instance].Value.Prefab.Borrow(instance);
            return new SpawnedInstance(this, id, borrowVersion);
        }

        internal GameObject ResolveBorrowedInstance(long instanceId, long borrowVersion)
        {
            if (instancesById.TryGetValue(instanceId, out GameObject instance) && instance != null &&
                nodesByInstance[instance].Value.Prefab.IsBorrowed(instance, borrowVersion))
            {
                return instance;
            }

            return null;
        }

        internal bool TryBeginReturn(
            long instanceId, long borrowVersion, out GameObject instance, out string address)
        {
            if (instancesById.TryGetValue(instanceId, out instance))
            {
                PrefabRecord prefab = nodesByInstance[instance].Value.Prefab;
                if (prefab.TryBeginReturn(instance, borrowVersion))
                {
                    address = prefab.Address;
                    return true;
                }
            }

            instance = null;
            address = null;
            return false;
        }

        /// <summary>标记待销毁状态。实例若仍在池中，返回其池的地址。</summary>
        internal bool TryMarkInstanceDestroying(GameObject instance, out string pooledAddress)
        {
            pooledAddress = null;
            if (ReferenceEquals(instance, null) ||
                !nodesByInstance.TryGetValue(instance, out LinkedListNode<(GameObject Instance, PrefabRecord Prefab)> node) ||
                !node.Value.Prefab.TryMarkDestroying(instance, out bool wasPooled))
            {
                return false;
            }

            pooledAddress = wasPooled ? node.Value.Prefab.Address : null;
            return true;
        }

        /// <summary>按登记顺序轮转读取一个实例。调用方须保证仍有实例记录。</summary>
        internal GameObject GetNextInstance()
        {
            LinkedListNode<(GameObject Instance, PrefabRecord Prefab)> current = scanCursor ?? instances.First;
            scanCursor = current.Next;
            return current.Value.Instance;
        }

        /// <summary>移除调用方已确认销毁的实例，返回仍需摘除的池地址。</summary>
        internal string ConfirmDestroyedInstance(GameObject instance, double now)
        {
            PrefabRecord prefab = UnregisterInstance(instance, out bool wasPooled);
            if (prefab.RefCount == 0)
            {
                prefab.IdleSince = now;
            }

            return wasPooled ? prefab.Address : null;
        }

        /// <summary>终止服务时移除实例记录。所有底层句柄将统一归还。</summary>
        internal void UnregisterInstanceForRelease(GameObject instance)
        {
            UnregisterInstance(instance, out _);
        }

        private PrefabRecord UnregisterInstance(GameObject instance, out bool wasPooled)
        {
            var node = nodesByInstance[instance];
            if (ReferenceEquals(scanCursor, node))
            {
                scanCursor = node.Next;
            }

            PrefabRecord prefab = node.Value.Prefab;
            long instanceId = prefab.RemoveInstance(instance, out wasPooled);
            nodesByInstance.Remove(instance);
            instancesById.Remove(instanceId);
            instances.Remove(node);
            return prefab;
        }
    }
}
