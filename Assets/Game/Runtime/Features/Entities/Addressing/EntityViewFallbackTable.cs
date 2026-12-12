using System;
using System.Collections.Generic;

namespace LGame.Game.Entities
{
    /// <summary>按实体具体类型保存主表现不可用时的保底地址。</summary>
    /// <remarks>当前由代码注册；后续由配置表填充。未注册具体类型的实体没有保底地址。</remarks>
    public sealed class EntityViewFallbackTable
    {
        private readonly Dictionary<Type, string> addresses = new Dictionary<Type, string>();

        /// <summary>为具体实体类型登记保底地址；重复登记覆盖旧值。</summary>
        /// <typeparam name="TEntity">具体实体类型。</typeparam>
        /// <param name="address">保底 Prefab 的稳定地址。</param>
        public void Register<TEntity>(string address) where TEntity : Entity
        {
            Register(typeof(TEntity), address);
        }

        /// <summary>为实体类型登记保底地址；重复登记覆盖旧值。</summary>
        /// <param name="entityType">具体实体类型。</param>
        /// <param name="address">保底 Prefab 的稳定地址。</param>
        /// <exception cref="ArgumentNullException">类型为空。</exception>
        /// <exception cref="ArgumentException">地址为空。</exception>
        public void Register(Type entityType, string address)
        {
            if (entityType == null)
            {
                throw new ArgumentNullException(nameof(entityType));
            }

            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("Address is required.", nameof(address));
            }

            addresses[entityType] = address;
        }

        /// <summary>按实体具体类型查找保底地址。</summary>
        /// <param name="entityType">具体实体类型。</param>
        /// <param name="address">找到的保底地址；未登记时为 null。</param>
        public bool TryGet(Type entityType, out string address)
        {
            if (entityType == null)
            {
                address = null;
                return false;
            }

            return addresses.TryGetValue(entityType, out address);
        }
    }
}
