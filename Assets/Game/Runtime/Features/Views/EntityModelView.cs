using System;
using LGame.Game.Entities;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>
    /// 通过实体绑定数据装配 Prefab 上 EntityView 组件的具体 View。
    /// </summary>
    /// <remarks>
    /// 由实体业务协调层创建并持有；通用 ViewFactory 不需要知道该类型。
    /// Prefab 缺少 EntityView 组件或绑定失败时，实例由资源凭证归还，逻辑实体保持活动并允许重新请求。
    /// </remarks>
    public sealed class EntityModelView : PrefabView
    {
        private Action<EntityModelView> failed;
        private EntityView entityView;
        private EntityViewBinding binding;
        private bool isBound;

        /// <summary>本次表现对应的实体 ID；尚未加载绑定数据时为 0。</summary>
        public long EntityId => binding.EntityId;

        /// <summary>设置加载或装配失败时的反馈入口。</summary>
        /// <param name="handler">由业务协调层移除表现记录并释放本次 View。</param>
        public void SetFailureHandler(Action<EntityModelView> handler)
        {
            failed = handler;
        }

        /// <summary>按实体绑定数据加载并绑定主模型表现。</summary>
        /// <param name="binding">实体 ID、Prefab 地址和表现位置。</param>
        public void Load(EntityViewBinding binding)
        {
            this.binding = binding;
            base.Load(binding.Address);
        }

        /// <summary>查找并绑定 EntityView 组件；绑定期间 View 被结束时立即撤销组件绑定。</summary>
        protected override void OnInstanceReady(GameObject instance)
        {
            EntityView view = instance.GetComponent<EntityView>();
            if (view == null)
            {
                throw new InvalidOperationException(
                    "The spawned prefab has no EntityView component: " + CurrentAddress);
            }

            try
            {
                view.Bind(binding);
            }
            catch
            {
                try
                {
                    view.Unbind();
                }
                catch (Exception unbindException)
                {
                    Debug.LogException(unbindException);
                }

                throw;
            }

            if (IsEnded)
            {
                // 绑定期间业务已结束该 View；实例已由凭证归还，组件不能保留绑定状态。
                try
                {
                    view.Unbind();
                }
                catch (Exception unbindException)
                {
                    Debug.LogException(unbindException);
                }

                return;
            }

            entityView = view;
            isBound = true;
        }

        /// <summary>在实例归还前解除组件绑定，避免旧实例带着绑定回到资源池。</summary>
        /// <param name="instance">即将归还的 Prefab 实例。</param>
        protected override void OnInstanceReleasing(GameObject instance)
        {
            EntityView view = entityView;
            if (!isBound || view == null || view.gameObject != instance)
            {
                return;
            }

            entityView = null;
            isBound = false;
            try
            {
                view.Unbind();
            }
            catch (Exception unbindException)
            {
                Debug.LogException(unbindException);
            }
        }

        /// <summary>记录装配或无效交付异常，并交给创建方移除本次表现；实例已由凭证回收。</summary>
        /// <param name="error">缺组件、绑定失败或无效交付的原因。</param>
        protected override void OnInstanceRejected(Exception error)
        {
            if (error != null)
            {
                Debug.LogException(error);
            }

            NotifyFailure();
        }

        /// <summary>资源加载失败已由资源模块报告，这里只通知创建方结束本次表现。</summary>
        protected override void OnLoadFailed(Exception error)
        {
            NotifyFailure();
        }

        /// <summary>解除组件绑定并清空本次借出的引用。</summary>
        protected override void OnEnd()
        {
            EntityView view = entityView;
            bool wasBound = isBound;
            entityView = null;
            isBound = false;
            failed = null;
            binding = default;
            if (wasBound && view != null)
            {
                view.Unbind();
            }

            base.OnEnd();
        }

        private void NotifyFailure()
        {
            Action<EntityModelView> handler = failed;
            if (handler != null)
            {
                handler(this);
            }
        }
    }
}
