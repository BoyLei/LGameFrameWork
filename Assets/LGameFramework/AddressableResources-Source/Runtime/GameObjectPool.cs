using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;

namespace AddressableResources
{
    /// <summary>按归还顺序维护一个资源地址的空闲 GameObject 库存。</summary>
    internal sealed class GameObjectPool : IObjectPool<GameObject>
    {
        private readonly LinkedList<GameObject> idleInstances = new LinkedList<GameObject>();
        private readonly Dictionary<GameObject, LinkedListNode<GameObject>> idleNodes =
            new Dictionary<GameObject, LinkedListNode<GameObject>>(ObjectReferenceComparer.Instance);

        public string Key { get; }

        public int Count => idleInstances.Count;

        internal int Capacity { get; set; }

        internal float? IdleSecondsOverride { get; set; }

        internal GameObject Oldest => idleInstances.First?.Value;

        internal IEnumerable<GameObject> IdleInstances => idleInstances;

        internal GameObjectPool(string key, int capacity)
        {
            Key = key;
            Capacity = capacity;
        }

        public void Put(GameObject item)
        {
            var node = new LinkedListNode<GameObject>(item);
            idleNodes.Add(item, node);
            idleInstances.AddLast(node);
        }

        public GameObject Get()
        {
            LinkedListNode<GameObject> node = idleInstances.Last;
            if (node == null)
            {
                return null;
            }

            Remove(node.Value);
            return node.Value;
        }

        internal void Remove(GameObject item)
        {
            if (idleNodes.TryGetValue(item, out LinkedListNode<GameObject> node))
            {
                idleInstances.Remove(node);
                idleNodes.Remove(item);
            }
        }

        public void Release()
        {
            idleInstances.Clear();
            idleNodes.Clear();
        }
    }
}
