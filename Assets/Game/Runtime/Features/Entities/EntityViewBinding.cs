using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>描述一次实体表现绑定所需的身份、Prefab 地址和位置。</summary>
    public readonly struct EntityViewBinding
    {
        /// <summary>绑定目标实体的运行时 ID；正数为服务器 ID，负数为客户端本地 ID。</summary>
        public long EntityId { get; }

        /// <summary>表现 Prefab 的稳定地址。</summary>
        public string Address { get; }

        /// <summary>表现使用的世界位置。</summary>
        public Vector3 Position { get; }

        /// <summary>创建一份表现绑定数据。</summary>
        /// <param name="entityId">绑定目标实体的运行时 ID。</param>
        /// <param name="address">表现 Prefab 的稳定地址。</param>
        /// <param name="position">表现使用的世界位置。</param>
        public EntityViewBinding(long entityId, string address, Vector3 position)
        {
            EntityId = entityId;
            Address = address;
            Position = position;
        }
    }
}
