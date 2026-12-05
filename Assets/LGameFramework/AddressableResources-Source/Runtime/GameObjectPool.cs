using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>维护一个地址的空闲库存，并按入池时间和容量交出待淘汰的节点。</summary>
    internal sealed class GameObjectPool : IObjectPool<GameObject>
    {
        internal const float InheritIdleSeconds = -1f;

        private readonly LinkedList<(GameObject Instance, double IdleSince)> idleInstances =
            new LinkedList<(GameObject Instance, double IdleSince)>();
        private readonly Dictionary<GameObject, LinkedListNode<(GameObject Instance, double IdleSince)>> idleNodes =
            new Dictionary<GameObject, LinkedListNode<(GameObject Instance, double IdleSince)>>(ObjectReferenceComparer.Instance);
        private readonly Queue<GameObject> pendingReleases = new Queue<GameObject>();

        public string Key { get; }

        public int Count => idleInstances.Count;

        internal int Capacity { get; set; }

        internal float IdleSeconds { get; set; }

        internal GameObjectPool(string key, int capacity)
        {
            Key = key;
            Capacity = capacity;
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

        /// <summary>立即清空可借库存，保留被摘除的节点供资源服务取走。</summary>
        public void Release()
        {
            while (idleInstances.First != null)
            {
                GameObject instance = idleInstances.First.Value.Instance;
                Remove(instance);
                pendingReleases.Enqueue(instance);
            }
        }

        /// <summary>取出一个已被显式清池摘除的节点。</summary>
        internal bool TryTakePendingRelease(out GameObject instance)
        {
            if (pendingReleases.Count == 0)
            {
                instance = null;
                return false;
            }

            instance = pendingReleases.Dequeue();
            return true;
        }

        /// <summary>按本轮截止时间摘除并返回最早的过期或超量节点。</summary>
        internal bool TryTakeEvictable(double cutoff, out GameObject instance)
        {
            instance = null;
            if (idleInstances.First == null)
            {
                return false;
            }

            (GameObject oldest, double idleSince) = idleInstances.First.Value;
            if (oldest != null &&
                (idleSince > cutoff || (cutoff - idleSince < IdleSeconds && !IsOverCapacity())))
            {
                return false;
            }

            Remove(oldest);
            instance = oldest;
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
    }
}
