using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AddressableResources
{
    /// <summary>按具体类型复用托管对象，登记本工厂借出的对象。</summary>
    internal sealed class RecycleFactory
    {
        private readonly Dictionary<Type, Stack<IRecycle>> availableByType = new Dictionary<Type, Stack<IRecycle>>();
        private readonly Dictionary<IRecycle, Stack<IRecycle>> borrowedObjects =
            new Dictionary<IRecycle, Stack<IRecycle>>(RecycleReferenceComparer.Instance);

        internal T Create<T>() where T : class, IRecycle, new()
        {
            Type type = typeof(T);
            if (!availableByType.TryGetValue(type, out Stack<IRecycle> available))
            {
                available = new Stack<IRecycle>();
                availableByType.Add(type, available);
            }

            T item = available.Count == 0 ? new T() : (T)available.Pop();
            borrowedObjects.Add(item, available);
            return item;
        }

        /// <summary>清理并归还本工厂借出的对象。调用前须从持久状态和待执行操作中移除该对象。</summary>
        /// <exception cref="InvalidOperationException">对象未由本工厂借出或已归还。</exception>
        internal void Release(IRecycle item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (!borrowedObjects.TryGetValue(item, out Stack<IRecycle> available))
            {
                throw new InvalidOperationException("Object is not borrowed from this recycle factory.");
            }

            // 先解除在用登记，清理期间的重复归还会被拒绝，清理失败的对象不会入池。
            borrowedObjects.Remove(item);
            item.Release();
            available.Push(item);
        }

        /// <summary>按对象引用登记借还，避免业务值相等的对象被视为同一对象。</summary>
        private sealed class RecycleReferenceComparer : IEqualityComparer<IRecycle>
        {
            internal static RecycleReferenceComparer Instance { get; } = new RecycleReferenceComparer();

            public bool Equals(IRecycle first, IRecycle second)
            {
                return ReferenceEquals(first, second);
            }

            public int GetHashCode(IRecycle item)
            {
                return RuntimeHelpers.GetHashCode(item);
            }
        }
    }
}
