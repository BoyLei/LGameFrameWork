using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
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
    public sealed class EntityFactory
    {
        private readonly RecycleFactory recycleFactory;
        private readonly Dictionary<long, Entity> activeEntities = new Dictionary<long, Entity>();

        /// <summary>绑定提供托管对象借还的回收工厂。</summary>
        public EntityFactory(RecycleFactory recycleFactory)
        {
            this.recycleFactory = recycleFactory ?? throw new ArgumentNullException(nameof(recycleFactory));
        }

        /// <summary>当前仍在活动索引中的实体数量。</summary>
        public int ActiveCount => activeEntities.Count;

        /// <summary>按调用方给定的 ID 借出具体实体，完成初始化后登记到活动索引。</summary>
        /// <remarks>
        /// 校验在借出托管对象之前完成，拒绝时不会改变活动索引。正数 ID 由服务器下发，
        /// 负数由客户端本地分配；工厂不补齐、改写或自行生成 ID。初始化失败时不登记，
        /// 并结束或丢弃本次借出的对象。
        /// </remarks>
        /// <typeparam name="TEntity">具体实体类型；按该类型从回收工厂复用对象。</typeparam>
        /// <param name="entityId">最终运行时 ID；正数为服务器 ID，负数为客户端本地 ID。</param>
        /// <param name="position">实体的初始逻辑位置。</param>
        /// <exception cref="ArgumentOutOfRangeException">ID 为 0。</exception>
        /// <exception cref="InvalidOperationException">该 ID 已有活动实体。</exception>
        public TEntity Create<TEntity>(long entityId, Vector3 position) where TEntity : Entity, new()
        {
            if (entityId == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(entityId), "Entity ID 0 is reserved for uninitialized or cleared state.");
            }

            if (activeEntities.ContainsKey(entityId))
            {
                throw new InvalidOperationException("The entity ID is already active in this factory.");
            }

            TEntity entity = recycleFactory.Create<TEntity>();
            try
            {
                entity.Initialize(entityId, position);
            }
            catch (Exception exception)
            {
                DiscardBorrowedEntity(entity);
                ExceptionDispatchInfo.Capture(exception).Throw();
                throw;
            }

            try
            {
                activeEntities.Add(entityId, entity);
            }
            catch
            {
                DiscardBorrowedEntity(entity);
                throw;
            }

            return entity;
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

        /// <summary>将实体移出活动索引并提交回收工厂，帧末完成状态清理并允许复用。</summary>
        /// <remarks>
        /// 退役立即执行 <see cref="Entity.End"/> 停止业务，再通知业务结束关联表现；
        /// 子类清理失败时对象视为脏对象，不归还库存。任何一步失败都会继续结束其余已拥有对象，
        /// 最后重新抛出首个异常。
        /// </remarks>
        /// <param name="entity">当前活动索引中的实体。</param>
        /// <exception cref="ArgumentNullException">实体为空。</exception>
        /// <exception cref="InvalidOperationException">实体不属于当前活动索引。</exception>
        public void Retire(Entity entity)
        {
            Retire(entity, null);
        }

        /// <summary>先摘除活动实体并结束其业务，再通知关联表现退出，最后提交托管对象归还。</summary>
        internal void Retire(Entity entity, Action<long> onRemoved)
        {
            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            if (!activeEntities.TryGetValue(entity.EntityId, out Entity active) || !ReferenceEquals(active, entity))
            {
                throw new InvalidOperationException("The entity is not active in this factory.");
            }

            long entityId = entity.EntityId;
            activeEntities.Remove(entityId);

            Exception firstError = null;
            bool isEntityClean = true;
            try
            {
                entity.End();
            }
            catch (Exception exception)
            {
                isEntityClean = false;
                firstError = exception;
            }

            try
            {
                onRemoved?.Invoke(entityId);
            }
            catch (Exception exception)
            {
                firstError = RecordAdditionalError(firstError, exception);
            }

            if (isEntityClean)
            {
                try
                {
                    recycleFactory.Release(entity);
                }
                catch (Exception exception)
                {
                    firstError = RecordAdditionalError(firstError, exception);
                }
            }

            if (firstError != null)
            {
                ExceptionDispatchInfo.Capture(firstError).Throw();
            }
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

        /// <summary>结束并归还借出后未能成功启用的对象；清理失败时丢弃，避免脏对象复借。</summary>
        private void DiscardBorrowedEntity(Entity entity)
        {
            try
            {
                entity.End();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return;
            }

            try
            {
                recycleFactory.Release(entity);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static Exception RecordAdditionalError(Exception firstError, Exception exception)
        {
            if (firstError == null)
            {
                return exception;
            }

            Debug.LogException(exception);
            return firstError;
        }
    }
}
