using System;
using System.Buffers;
using System.Collections.Generic;
using AddressableResources;
using LGameFramework.Core;
using LGame.Game.Views;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>协调一批本地实体及其主模型表现的创建、退役和业务退出，并作为角色会话的公共基类。</summary>
    /// <remarks>
    /// 由业务持有，在关闭资源服务前调用 Close。仅在 Unity 主线程使用。
    /// 会话不生成 ID：服务器 ID 由协议下发后传入，客户端本地 ID 由业务宿主使用
    /// 共享的 <see cref="ClientEntityIdAllocator"/> 分配后传入。
    /// 会话只维护实体 ID 与主模型 View 的关系；通用 ViewFactory 可独立管理无实体表现。
    /// </remarks>
    public class EntitySession
    {
        private readonly ResourceManager resources;
        private readonly EntityFactory entities;
        private readonly ViewFactory views;
        private readonly Dictionary<long, EntityModelView> mainViews = new Dictionary<long, EntityModelView>();
        private bool isClosed;

        /// <summary>使用宿主已初始化的共享资源和托管回收服务。</summary>
        public EntitySession(ResourceManager resources, RecycleFactory recycleFactory)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            entities = new EntityFactory(recycleFactory);
            views = new ViewFactory(recycleFactory, Debug.LogException);
        }

        /// <summary>按调用方给定的最终 ID 创建具体类型的活动实体，表现由业务按需请求。</summary>
        /// <typeparam name="TEntity">具体实体类型；按该类型从回收工厂复用对象。</typeparam>
        /// <param name="entityId">最终运行时 ID；正数为服务器 ID，负数为客户端本地 ID。</param>
        /// <param name="position">实体的初始逻辑位置。</param>
        /// <exception cref="ArgumentOutOfRangeException">ID 为 0。</exception>
        /// <exception cref="InvalidOperationException">会话已关闭，或该 ID 已有活动实体。</exception>
        public TEntity Create<TEntity>(long entityId, Vector3 position) where TEntity : Entity, new()
        {
            EnsureOpen();
            TEntity entity = entities.Create<TEntity>(entityId, position);

            // 子类 OnCreate 可能在登记完成前关闭会话；返回前复核并回滚，不能留下活动实体。
            if (isClosed)
            {
                try
                {
                    entities.Retire(entity);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }

                throw new InvalidOperationException("The entity session is closed.");
            }

            return entity;
        }

        /// <summary>按本次使用的 ID 查询尚未退役的实体。</summary>
        public bool TryGet(long entityId, out Entity entity)
        {
            return entities.TryGet(entityId, out entity);
        }

        /// <summary>按本次使用的 ID 查询指定具体类型的活动实体。</summary>
        public bool TryGet<TEntity>(long entityId, out TEntity entity) where TEntity : Entity
        {
            return entities.TryGet(entityId, out entity);
        }

        /// <summary>为活动实体请求主模型表现。位置使用请求时的实体位置。</summary>
        /// <param name="entityId">当前活动的实体 ID。</param>
        /// <param name="address">主模型 Prefab 的稳定地址。</param>
        /// <exception cref="ArgumentException">地址为空。</exception>
        /// <exception cref="InvalidOperationException">会话已关闭、实体不活动或该 ID 已有表现请求。</exception>
        public void RequestView(long entityId, string address)
        {
            EnsureOpen();
            if (!entities.TryGet(entityId, out Entity entity))
            {
                throw new InvalidOperationException("The entity is no longer active.");
            }

            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("Address is required.", nameof(address));
            }

            if (mainViews.ContainsKey(entityId))
            {
                throw new InvalidOperationException("The entity already has a view request or bound view.");
            }

            EntityModelView view = views.Create<EntityModelView>();
            mainViews.Add(entityId, view);
            try
            {
                view.SetResources(resources);
                view.SetFailureHandler(HandleMainViewFailed);
                view.Load(new EntityViewBinding(entityId, address, entity.Position));
            }
            catch
            {
                RemoveMainView(entityId, view);
                views.Release(view);
                throw;
            }
        }

        /// <summary>结束指定实体的主模型表现，保留逻辑实体，之后可对同一 ID 再次请求。</summary>
        /// <returns>找到并结束主模型表现时返回 true。</returns>
        public bool ReleaseView(long entityId)
        {
            if (!mainViews.TryGetValue(entityId, out EntityModelView view))
            {
                return false;
            }

            mainViews.Remove(entityId);
            views.Release(view);
            return true;
        }

        /// <summary>退役实体并结束其表现；调用方应先停止使用逻辑对象。</summary>
        /// <returns>找到并退役活动实体时返回 true。</returns>
        public bool Retire(long entityId)
        {
            if (!entities.TryGet(entityId, out Entity entity))
            {
                return false;
            }

            entities.Retire(entity, EndMainView);
            return true;
        }

        /// <summary>停止创建与表现请求，退役所有活动实体并结束残留表现。可以重复调用。</summary>
        /// <remarks>实体 ID 快照使用共享数组池，只处理实际写入数量，并在 finally 归还数组。</remarks>
        public void Close()
        {
            if (isClosed)
            {
                return;
            }

            isClosed = true;
            long[] snapshot = ArrayPool<long>.Shared.Rent(entities.ActiveCount);
            try
            {
                int count = entities.CopyActiveIds(snapshot);
                for (int index = 0; index < count; index++)
                {
                    try
                    {
                        Retire(snapshot[index]);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }
            finally
            {
                ArrayPool<long>.Shared.Return(snapshot);
                views.Close();
            }
        }

        private void EndMainView(long entityId)
        {
            ReleaseView(entityId);
        }

        private void HandleMainViewFailed(EntityModelView view)
        {
            RemoveMainView(view.EntityId, view);
            views.Release(view);
        }

        private void RemoveMainView(long entityId, EntityModelView view)
        {
            if (mainViews.TryGetValue(entityId, out EntityModelView current) && ReferenceEquals(current, view))
            {
                mainViews.Remove(entityId);
            }
        }

        private void EnsureOpen()
        {
            if (isClosed)
            {
                throw new InvalidOperationException("The entity session is closed.");
            }
        }
    }
}
