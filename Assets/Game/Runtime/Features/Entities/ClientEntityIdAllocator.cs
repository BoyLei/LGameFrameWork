using System;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 为单个实体索引分配不重复的客户端本地实体 ID。
    /// </summary>
    /// <remarks>
    /// 由持有 EntitySession 的业务宿主创建并持有，同一索引的全部本地创建共享同一实例；
    /// 会话与工厂不自行生成 ID，也不持有分配器。仅限 Unity 主线程使用。
    /// ID 从 -1 开始递减，不使用 0 或正数；不提供重置、回收或全局静态机制。
    /// </remarks>
    public sealed class ClientEntityIdAllocator
    {
        private long nextEntityId = -1;

        /// <summary>分配下一个客户端本地实体 ID。</summary>
        /// <remarks>返回值始终为负数；同一实例的连续调用不会返回重复 ID。</remarks>
        /// <exception cref="InvalidOperationException">可用的负数 ID 已耗尽。</exception>
        public long Allocate()
        {
            if (nextEntityId == 0)
            {
                throw new InvalidOperationException("Client entity IDs are exhausted.");
            }

            long entityId = nextEntityId;
            // 0 保留给“已耗尽”状态，避免 long.MinValue 之后回绕到正数。
            nextEntityId = entityId == long.MinValue ? 0 : entityId - 1;
            return entityId;
        }
    }
}
