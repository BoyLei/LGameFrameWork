using System;
using System.Collections.Generic;
using AddressableResources;
using LGame.Game.Views;
using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 从托管回收工厂借还实体及其可选表现，按实体 ID 统一维护活动登记。
    /// </summary>
    /// <remarks>
    /// 一个会话持有一个工厂，仅限 Unity 主线程使用。逻辑实体与实体表现协调对象分开借还；
    /// 不生成 ID，调用方按来源传入最终 ID，活动期间业务不得修改实体的运行时 ID。
    /// </remarks>
    public sealed class EntityFactory : FactoryBase<FactoryObject>
    {
        private readonly Dictionary<long, Entity> entitiesById = new Dictionary<long, Entity>();
        private readonly Dictionary<long, EntityView> viewsById = new Dictionary<long, EntityView>();

        /// <summary>绑定提供托管对象借还的回收工厂。</summary>
        public EntityFactory(RecycleFactory recycleFactory)
            : base(recycleFactory)
        {
        }

        /// <summary>当前仍在活动索引中的实体数量。</summary>
        public int ActiveCount => entitiesById.Count;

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

            if (entitiesById.ContainsKey(entityId))
            {
                throw new InvalidOperationException("The entity ID is already active in this factory.");
            }

            TEntity entity = Borrow<TEntity>();
            try
            {
                entity.Initialize(entityId, position);
                entitiesById.Add(entityId, entity);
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
                ReleaseObject(entity);
            }
            catch (Exception cleanupError)
            {
                ExceptionService.Instance.Report(cleanupError);
            }
        }

        /// <summary>获取同一活动 ID 的表现协调对象，首次请求时借出并登记。</summary>
        /// <exception cref="InvalidOperationException">实体已不活动。</exception>
        internal EntityView GetOrCreateView(long entityId, ResourceManager resources, ViewFactory views,
            EntityViewAddressResolver addressResolver, out Entity entity)
        {
            if (!entitiesById.TryGetValue(entityId, out entity))
            {
                throw new InvalidOperationException("The entity is no longer active.");
            }

            if (viewsById.TryGetValue(entityId, out EntityView view))
            {
                return view;
            }

            view = Borrow<EntityView>();
            view.Initialize(this, entityId, entity.GetType(), resources, views, addressResolver);
            viewsById.Add(entityId, view);
            return view;
        }

        internal EntityView FindView(long entityId)
        {
            return viewsById.TryGetValue(entityId, out EntityView view) ? view : null;
        }

        /// <summary>先摘下表现再归还，不退役实体。请求回滚时只归还仍属于该请求的对象。</summary>
        internal bool ReleaseView(long entityId, EntityView expected = null)
        {
            if (!viewsById.TryGetValue(entityId, out EntityView view) ||
                (expected != null && !ReferenceEquals(view, expected)))
            {
                return false;
            }

            bool hadView = view.HasView;
            viewsById.Remove(entityId);
            ReleaseDetachedView(view);
            return hadView;
        }

        private void ReleaseDetachedView(EntityView view)
        {
            if (view != null && ReferenceEquals(view.Owner, this) && !view.IsEnded)
            {
                ReleaseObject(view);
            }
        }

        /// <summary>按运行时 ID 查找指定具体类型的活动实体。</summary>
        /// <param name="entityId">创建时传入的运行时 ID。</param>
        /// <param name="entity">找到且类型匹配的活动实体；未找到或类型不符时为 null。</param>
        public bool TryGet<TEntity>(long entityId, out TEntity entity) where TEntity : Entity
        {
            if (entitiesById.TryGetValue(entityId, out Entity active) && active is TEntity typed)
            {
                entity = typed;
                return true;
            }

            entity = null;
            return false;
        }

        /// <summary>先摘下两张索引的旧记录，释放实体，再按旧引用关闭表现。</summary>
        /// <returns>空值、已释放或不属于本工厂时返回 false；清理或提交失败直接抛出。</returns>
        public bool Release(Entity entity)
        {
            if (entity == null || !entitiesById.TryGetValue(entity.EntityId, out Entity active) ||
                !ReferenceEquals(active, entity))
            {
                return false;
            }

            // 在任何清理回调前摘下两张表；即使重入并复用 ID，也只关闭已捕获的旧表现。
            long entityId = entity.EntityId;
            entitiesById.Remove(entityId);
            viewsById.Remove(entityId, out EntityView previousView);
            try
            {
                ReleaseObject(entity);
            }
            catch
            {
                try
                {
                    ReleaseDetachedView(previousView);
                }
                catch (Exception cleanupError)
                {
                    ExceptionService.Instance.Report(cleanupError);
                }

                throw;
            }

            ReleaseDetachedView(previousView);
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

            if (buffer.Length < entitiesById.Count)
            {
                throw new ArgumentException("The buffer is smaller than the active entity count.", nameof(buffer));
            }

            int count = 0;
            foreach (long entityId in entitiesById.Keys)
            {
                buffer[count] = entityId;
                count++;
            }

            return count;
        }
    }
}
