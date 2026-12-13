using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 由实体工厂管理的逻辑实体基类，保存本次借出使用的运行时身份和逻辑位置。
    /// </summary>
    /// <remarks>
    /// 对象由回收工厂按具体类型借出和复用。实体初始化身份并调用
    /// <see cref="OnCreate"/> 后才登记；退役时由实体工厂摘除索引并调用
    /// <see cref="ReleaseInFactory"/> 立即执行一次业务清理。帧末回收工厂通过
    /// <see cref="IRecycle.OnRecycle"/> 确认对象已经结束，再完成入池前收尾。
    /// </remarks>
    public abstract class Entity : FactoryObject
    {
        /// <summary>
        /// 本次借出期间使用的运行时 ID；正数为服务器 ID，负数为客户端本地 ID，
        /// 0 表示未初始化或已清理。活动期间由实体初始化，业务不可修改。
        /// </summary>
        public long EntityId { get; private set; }

        /// <summary>逻辑位置；本次借出结束后恢复为原点。</summary>
        public Vector3 Position { get; internal set; }

        /// <summary>记录调用方给定的最终 ID 和位置，再执行子类创建扩展。</summary>
        /// <param name="entityId">最终运行时 ID；正数为服务器 ID，负数为客户端本地 ID。</param>
        /// <param name="position">实体的初始逻辑位置。</param>
        internal void Initialize(long entityId, Vector3 position)
        {
            EntityId = entityId;
            Position = position;
            OnCreate();
        }

        /// <summary>业务已结束，保留原身份供子类解绑；即使子类失败也清掉基础字段。</summary>
        protected sealed override void ReleaseInFactory()
        {
            try
            {
                OnRelease();
            }
            finally
            {
                EntityId = 0;
                Position = default;
            }
        }

        /// <summary>子类在基础身份写入后建立本次借出的业务状态。允许查询配置，不在钩子内创建实体。</summary>
        protected virtual void OnCreate()
        {
        }

        /// <summary>
        /// 结束本次借出的业务活动和订阅。子类清理期间可读取原 ID 和位置，不在钩子内创建实体。
        /// </summary>
        protected internal abstract void OnRelease();
    }
}
