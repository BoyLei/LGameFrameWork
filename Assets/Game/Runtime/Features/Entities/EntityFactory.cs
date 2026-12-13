using System;
using System.Collections.Generic;
using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 从托管回收工厂借出具体实体，并按调用方给定的 ID 维护当前活动实体的索引。
    /// </summary>
    /// <remarks>
    /// 一个业务入口持有一个工厂，仅限 Unity 主线程使用。工厂只管理逻辑实体，不依赖表现层；
    /// 不生成 ID，调用方按来源传入最终 ID，活动期间业务不得修改实体的运行时 ID。
    /// </remarks>
    public sealed class EntityFactory : FactoryBase<Entity>
    {
        private readonly Dictionary<long, Entity> activeEntities = new Dictionary<long, Entity>();

        /// <summary>绑定提供托管对象借还的回收工厂。</summary>
        public EntityFactory(RecycleFactory recycleFactory)
            : base(recycleFactory)
        {
        }

        /// <summary>当前仍在活动索引中的实体数量。</summary>
        public int ActiveCount => activeEntities.Count;

        /// <summary>按调用方给定的 ID 借出具体实体，完成初始化后登记到活动索引。</summary>
        /// <remarks>
        /// 校验在借出托管对象之前完成，拒绝时不会改变活动索引。正数 ID 由服务器下发，
        /// 负数由客户端本地分配；工厂不补齐、改写或自行生成 ID。初始化失败时不登记，
        /// 并释放本次借出的对象；清理失败时隔离对象，保留原创建异常。
        /// </remarks>
        /// <typeparam name="TEntity">具体实体类型；按该类型从回收工厂复用对象。</typeparam>
        /// <param name="entityId">最终运行时 ID；正数为服务器 ID，负数为客户端本地 ID。</param>
        /// <param name="position">实体的初始逻辑位置。</param>
        /// <exception cref="ArgumentOutOfRangeException">ID 为 0。</exception>
        /// <exception cref="InvalidOperationException">该 ID 已有活动实体。</exception>
        public TEntity Create<TEntity>(long entityId, Vector3 position) where TEntity : Entity, new()
        {
            // 0 是未初始化哨兵，活动索引不能接受；重复 ID 不能覆盖旧实例。
            if (entityId == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(entityId), "Entity ID 0 is reserved for uninitialized or cleared state.");
            }

            if (activeEntities.ContainsKey(entityId))
            {
                throw new InvalidOperationException("The entity ID is already active in this factory.");
            }

            TEntity entity = Borrow<TEntity>();
            try
            {
                entity.Initialize(entityId, position);
                activeEntities.Add(entityId, entity);
                return entity;
            }
            catch
            {
                RollbackCreate(entity);
                throw;
            }
        }

        // 尚未登记，只清理本次借出的对象，不能按 ID 摘掉其他实体或覆盖创建异常。
        private void RollbackCreate(Entity entity)
        {
            try
            {
                ReleaseAndRecycle(entity);
            }
            catch (Exception cleanupError)
            {
                ExceptionService.Instance.Report(cleanupError);
            }
        }

        /// <summary>按运行时 ID 查找当前活动的实体。</summary>
        /// <param name="entityId">创建时传入的运行时 ID。</param>
        /// <param name="entity">找到的活动实体；未找到时为 null。</param>
        public bool TryGet(long entityId, out Entity entity)
        {
            return activeEntities.TryGetValue(entityId, out entity);
        }

        /// <summary>按运行时 ID 查找指定具体类型的活动实体。</summary>
        /// <param name="entityId">创建时传入的运行时 ID。</param>
        /// <param name="entity">找到且类型匹配的活动实体；未找到或类型不符时为 null。</param>
        public bool TryGet<TEntity>(long entityId, out TEntity entity) where TEntity : Entity
        {
            if (activeEntities.TryGetValue(entityId, out Entity active) && active is TEntity typed)
            {
                entity = typed;
                return true;
            }

            entity = null;
            return false;
        }

        /// <summary>核实归属后摘除实体，立即结束业务并提交回收。会话内由 EntitySession.TryRelease 调用。</summary>
        /// <returns>空值、已释放或不属于本工厂时返回 false；清理或提交失败直接抛出。</returns>
        public bool Release(Entity entity)
        {
            if (entity == null || !activeEntities.TryGetValue(entity.EntityId, out Entity active) ||
                !ReferenceEquals(active, entity))
            {
                return false;
            }

            activeEntities.Remove(entity.EntityId);
            ReleaseAndRecycle(entity);
            return true;
        }

        /// <summary>把活动实体的 ID 复制到调用方租借的数组，返回实际写入数量。</summary>
        /// <param name="buffer">容量不小于 <see cref="ActiveCount"/> 的数组。</param>
        internal int CopyActiveIds(long[] buffer)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (buffer.Length < activeEntities.Count)
            {
                throw new ArgumentException("The buffer is smaller than the active entity count.", nameof(buffer));
            }

            int count = 0;
            foreach (long entityId in activeEntities.Keys)
            {
                buffer[count] = entityId;
                count++;
            }

            return count;
        }
    }
}
