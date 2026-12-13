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
    /// 会话只维护实体 ID 与实体表现集合的关系；换装细节由 <see cref="EntityView"/> 负责。
    /// </remarks>
    public class EntitySession
    {
        private readonly ResourceManager resources;
        private readonly EntityFactory entities;
        private readonly ViewFactory views;
        private readonly EntityViewAddressResolver addressResolver;
        private readonly Dictionary<long, EntityView> entityViewsById = new Dictionary<long, EntityView>();
        private bool isClosed;

        /// <summary>使用宿主已初始化的共享资源和托管回收服务。</summary>
        /// <param name="resources">宿主已初始化的资源服务。</param>
        /// <param name="recycleFactory">宿主已初始化的托管回收工厂。</param>
        /// <param name="addressResolver">表现地址解析器；为 null 时不校验地址。</param>
        public EntitySession(
            ResourceManager resources,
            RecycleFactory recycleFactory,
            EntityViewAddressResolver addressResolver = null)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.addressResolver = addressResolver;
            entities = new EntityFactory(recycleFactory);
            views = new ViewFactory(recycleFactory);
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
                    entities.Release(entity);
                }
                catch (Exception exception)
                {
                    ExceptionService.Instance.Report(exception);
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

        /// <summary>为活动实体创建主模型表现。位置使用请求时的实体位置。</summary>
        /// <param name="entityId">当前活动的实体 ID。</param>
        /// <param name="address">主模型 Prefab 的稳定地址。</param>
        /// <exception cref="ArgumentException">地址为空。</exception>
        /// <exception cref="InvalidOperationException">
        /// 实体不活动（含会话已关闭）、该 ID 已有表现请求，或地址和保底地址都不可用。
        /// </exception>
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

            if (entityViewsById.TryGetValue(entityId, out EntityView entityView))
            {
                if (entityView.HasView)
                {
                    throw new InvalidOperationException("The entity already has a view request or bound view.");
                }
            }
            else
            {
                entityView = new EntityView(entityId, entity.GetType(), resources, views, addressResolver);
                entityViewsById.Add(entityId, entityView);
            }

            try
            {
                entityView.Create(address, entity.Position);
            }
            catch
            {
                if (!entityView.HasView)
                {
                    entityViewsById.Remove(entityId);
                    entityView.Close();
                }

                throw;
            }
        }

        /// <summary>用新地址替换指定实体的主模型；新实例绑定成功后旧实例才归还。</summary>
        /// <param name="entityId">当前活动且已有主模型的实体 ID。</param>
        /// <param name="address">新主模型的稳定地址。</param>
        /// <exception cref="ArgumentException">地址为空。</exception>
        /// <exception cref="InvalidOperationException">
        /// 实体不活动（含会话已关闭）、没有已绑定的主模型，或地址和保底地址都不可用。
        /// </exception>
        public void ReplaceView(long entityId, string address)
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

            if (!entityViewsById.TryGetValue(entityId, out EntityView entityView) || entityView.CurrentView == null)
            {
                throw new InvalidOperationException("The entity has no main view to replace.");
            }

            entityView.Replace(address, entity.Position);
        }

        /// <summary>查询指定实体当前已绑定的主模型表现。</summary>
        /// <param name="entityId">实体 ID。</param>
        /// <param name="view">当前已绑定的表现；没有时为 null。</param>
        public bool TryGetView(long entityId, out PrefabView view)
        {
            view = entityViewsById.TryGetValue(entityId, out EntityView entityView) ? entityView.CurrentView : null;
            return view != null;
        }

        /// <summary>结束指定实体的主模型表现，保留逻辑实体，之后可对同一 ID 再次请求。</summary>
        /// <returns>结束任意当前或待替换表现时返回 true。</returns>
        public bool ReleaseView(long entityId)
        {
            if (!entityViewsById.TryGetValue(entityId, out EntityView entityView))
            {
                return false;
            }

            bool hadView = entityView.HasView;
            entityViewsById.Remove(entityId);
            entityView.Close();
            return hadView;
        }

        /// <summary>释放活动实体，再关闭已摘下的旧表现。两者都失败时重抛实体异常，单独上报表现异常。</summary>
        /// <returns>实体不活动时返回 false；清理失败抛出异常。</returns>
        public bool TryRelease(long entityId)
        {
            if (!entities.TryGet(entityId, out Entity entity) || entity.EntityId != entityId)
            {
                return false;
            }

            // 清理期间同 ID 可能被重新使用，只关闭退出前摘下的旧表现。
            entityViewsById.Remove(entityId, out EntityView previous);
            bool released;
            try
            {
                released = entities.Release(entity);
            }
            catch
            {
                CloseViewAndReport(previous);
                throw;
            }

            previous?.Close();
            return released;
        }

        // 实体释放已失败，旧表现的关闭错误只上报，不覆盖实体异常。
        private static void CloseViewAndReport(EntityView previous)
        {
            try
            {
                previous?.Close();
            }
            catch (Exception cleanupError)
            {
                ExceptionService.Instance.Report(cleanupError);
            }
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
                        TryRelease(snapshot[index]);
                    }
                    catch (Exception exception)
                    {
                        ExceptionService.Instance.Report(exception);
                    }
                }
            }
            finally
            {
                ArrayPool<long>.Shared.Return(snapshot);
                try
                {
                    views.Close();
                }
                catch (Exception exception)
                {
                    ExceptionService.Instance.Report(exception);
                }

                entityViewsById.Clear();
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
