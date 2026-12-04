using System;
using System.Collections.Generic;

namespace AddressableResources
{
    /// <summary>按后进先出顺序保存可复用的引用类型对象。</summary>
    /// <typeparam name="T">需要复用的对象类型。</typeparam>
    /// <remarks>调用方负责创建、归还和销毁对象，并确保同一对象只归还一次。实例不保证线程安全。</remarks>
    public sealed class ObjectPool<T> : IObjectPool<T> where T : class
    {
        private readonly Stack<T> items = new Stack<T>();

        /// <summary>当前可取出的对象数量。</summary>
        public int Count => items.Count;

        /// <summary>对象池的唯一键。构造时未指定键则自动生成。</summary>
        public string Key { get; }

        /// <summary>创建空池。传入键可用于按约定查找，省略时自动生成键。</summary>
        public ObjectPool(string key = null)
        {
            if (key != null && string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Pool key cannot be blank.", nameof(key));
            }

            Key = key ?? Guid.NewGuid().ToString("N");
        }

        /// <summary>清空空闲库存。普通对象由调用方决定如何销毁或复用。</summary>
        public void Release()
        {
            items.Clear();
        }

        /// <summary>将一个对象放回池中。</summary>
        /// <param name="item">已结束使用的非空对象。</param>
        /// <exception cref="ArgumentNullException">对象为空。</exception>
        public void Put(T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            items.Push(item);
        }

        /// <summary>取出最近放回的对象，池为空时返回 null。</summary>
        public T Get()
        {
            return items.Count == 0 ? null : items.Pop();
        }
    }
}
