using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>
    /// 由实体工厂管理的逻辑实体基类，保存本次借出使用的运行时身份和逻辑位置。
    /// </summary>
    /// <remarks>
    /// 对象由回收工厂按具体类型借出和复用。实体工厂写入基础身份并调用
    /// <see cref="OnCreate"/> 后才登记；退役时先摘除索引并调用 <see cref="OnEnd"/>
    /// 立即停止业务，帧末再由回收工厂通过 <see cref="IRecycle.OnRecycle"/> 完成托管清理。
    /// </remarks>
    public abstract class Entity : IRecycle
    {
        // 业务结束早于提交回收；防止重入或帧末 IRecycle.OnRecycle 再次调用 OnEnd。
        private bool isEnded;

        /// <summary>
        /// 本次借出期间使用的运行时 ID；正数为服务器 ID，负数为客户端本地 ID，
        /// 0 表示未初始化或已清理。活动期间由实体工厂维护，业务不可修改。
        /// </summary>
        public long EntityId { get; private set; }

        /// <summary>逻辑位置；本次借出结束后恢复为原点。</summary>
        public Vector3 Position { get; private set; }

        /// <summary>是否仍处于借出状态，由回收工厂在借出和提交归还时维护。</summary>
        public bool IsInUse { get; set; }

        /// <summary>记录调用方给定的最终 ID 和位置，再执行子类创建扩展。</summary>
        /// <param name="entityId">最终运行时 ID；正数为服务器 ID，负数为客户端本地 ID。</param>
        /// <param name="position">实体的初始逻辑位置。</param>
        internal void Initialize(long entityId, Vector3 position)
        {
            EntityId = entityId;
            Position = position;
            isEnded = false;
            OnCreate();
        }

        /// <summary>
        /// 立即结束本次借出：先标记业务结束，再执行子类 <see cref="OnEnd"/>，最后清除身份。
        /// 重复调用不重复清理。
        /// </summary>
        internal void End()
        {
            if (isEnded)
            {
                return;
            }

            isEnded = true;
            try
            {
                OnEnd();
            }
            finally
            {
                // OnEnd 执行期间保留本次身份，便于子类注销自己的业务索引或通知。
                EntityId = 0;
                Position = default;
            }
        }

        /// <summary>回收工厂在帧末通过接口调用；业务清理已在退役时完成，这里只保证身份被清除。</summary>
        void IRecycle.OnRecycle()
        {
            End();
        }

        /// <summary>子类在基础身份写入后建立本次借出的业务状态。</summary>
        protected virtual void OnCreate()
        {
        }

        /// <summary>子类立即结束本次借出的业务活动和订阅；具体实体必须提供或从基类继承实现。</summary>
        protected abstract void OnEnd();
    }
}
