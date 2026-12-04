using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>维护一个地址的空闲库存，并决定何时摘除和销毁其中的 GameObject。</summary>
    internal sealed class GameObjectPool : IObjectPool<GameObject>, IIncrementalPool
    {
        internal const float InheritIdleSeconds = -1f;

        private readonly LinkedList<(GameObject Instance, double IdleSince)> idleInstances =
            new LinkedList<(GameObject Instance, double IdleSince)>();
        private readonly Dictionary<GameObject, LinkedListNode<(GameObject Instance, double IdleSince)>> idleNodes =
            new Dictionary<GameObject, LinkedListNode<(GameObject Instance, double IdleSince)>>(ObjectReferenceComparer.Instance);
        private readonly Queue<GameObject> pendingReleases = new Queue<GameObject>();
        private readonly Action<GameObject> onRemovedForDestruction;

        public string Key { get; }

        public int Count => idleInstances.Count;

        internal int Capacity { get; set; }

        internal float IdleSeconds { get; set; }

        public bool HasPendingReleases => pendingReleases.Count != 0;

        internal GameObjectPool(string key, int capacity, Action<GameObject> onRemovedForDestruction)
        {
            Key = key;
            Capacity = capacity;
            this.onRemovedForDestruction = onRemovedForDestruction;
        }

        public void Put(GameObject item)
        {
            var node = new LinkedListNode<(GameObject Instance, double IdleSince)>((item, Time.realtimeSinceStartupAsDouble));
            idleNodes.Add(item, node);
            idleInstances.AddLast(node);
        }

        public GameObject Get()
        {
            while (idleInstances.Last != null)
            {
                GameObject instance = idleInstances.Last.Value.Instance;
                Remove(instance);
                if (instance != null)
                {
                    return instance;
                }

                onRemovedForDestruction(instance);
            }

            return null;
        }

        internal void Remove(GameObject item)
        {
            if (idleNodes.TryGetValue(item, out LinkedListNode<(GameObject Instance, double IdleSince)> node))
            {
                idleInstances.Remove(node);
                idleNodes.Remove(item);
            }
        }

        /// <summary>立即清空可借库存，摘除的实例等待后续预算提交销毁。</summary>
        public void Release()
        {
            while (idleInstances.First != null)
            {
                GameObject instance = idleInstances.First.Value.Instance;
                Remove(instance);
                onRemovedForDestruction(instance);
                pendingReleases.Enqueue(instance);
            }
        }

        /// <summary>处理一个已摘除的实例。调用者须先检查本池有待处理的归还。</summary>
        public void ProcessPendingRelease()
        {
            DestroyIfAlive(pendingReleases.Dequeue());
        }

        /// <summary>按本轮截止时间处理最早归还的空闲实例，返回是否摘除了一项。</summary>
        public bool TryReleaseOldest(double cutoff)
        {
            if (idleInstances.First == null)
            {
                return false;
            }

            (GameObject instance, double idleSince) = idleInstances.First.Value;
            if (instance != null &&
                (idleSince > cutoff || (cutoff - idleSince < IdleSeconds && !IsOverCapacity())))
            {
                return false;
            }

            Remove(instance);
            onRemovedForDestruction(instance);
            DestroyIfAlive(instance);
            return true;
        }

        private bool IsOverCapacity()
        {
            if (Count <= Capacity)
            {
                return false;
            }

            // 外部销毁的 Unity 对象可能还留在库存中，容量只计算存活实例。
            int liveCount = 0;
            foreach (var (instance, _) in idleInstances)
            {
                if (instance != null && ++liveCount > Capacity)
                {
                    return true;
                }
            }

            return false;
        }

        private static void DestroyIfAlive(GameObject instance)
        {
            if (instance != null)
            {
                UObject.Destroy(instance);
            }
        }
    }
}
