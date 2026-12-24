using System;
using System.Runtime.ExceptionServices;
using AddressableResources;
using LGame.Game.Views;
using LGameFramework.Core;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>按实体 ID 选址并管理两个主模型槽，仅通知本次表现的同步切换和结束。</summary>
    /// <remarks>仅限 Unity 主线程使用，不负责配装或变身业务。</remarks>
    internal sealed class EntityView : FactoryObject
    {
        private long entityId;
        private Type entityType;
        private ResourceManager resources;
        private ViewFactory views;
        private EntityViewAddressResolver addressResolver;

        private PrefabView current;
        private PrefabView standby;
        private string desiredAddress;
        private Vector3 desiredPosition;
        private bool applyingModel;
        private bool initialModelFailed;
        private EntityPresentation presentation;

        internal EntityPresentation Presentation
        {
            get => presentation;
            set
            {
                presentation = value;
                if (initialModelFailed)
                {
                    presentation?.SetInitialModelLoadFailed(true);
                }
            }
        }

        internal EntityFactory Owner { get; private set; }

        public EntityView()
        {
        }

        /// <summary>初始化本次借用；此时尚未发起加载。</summary>
        internal void Initialize(
            EntityFactory owner, long entityId, Type entityType, ResourceManager resources,
            ViewFactory views, EntityViewAddressResolver addressResolver)
        {
            Owner = owner;
            this.entityId = entityId;
            this.entityType = entityType;
            this.resources = resources;
            this.views = views;
            this.addressResolver = addressResolver;
        }

        internal PrefabView CurrentView => current != null && current.IsBound ? current : null;

        internal bool HasView => current != null || standby != null;

        /// <summary>按当前外观地址匹配两个主模型槽。</summary>
        internal void RequestModel(Vector3 position)
        {
            EnsureOpen();
            if (addressResolver == null)
            {
                throw new InvalidOperationException("A current model address resolver is required to request a view.");
            }

            desiredAddress = addressResolver.Resolve(entityId, entityType);
            desiredPosition = position;
            if (initialModelFailed)
            {
                initialModelFailed = false;
                Presentation?.SetInitialModelLoadFailed(false);
            }

            ApplyDesiredModel();
        }

        // 加载、迁挂和显隐可能同步回调；重入只更新目标，由外层继续处理。
        private void ApplyDesiredModel()
        {
            if (IsEnded || applyingModel)
            {
                return;
            }

            applyingModel = true;
            try
            {
                while (!IsEnded)
                {
                    string target = desiredAddress;
                    if (CurrentView?.InstanceRoot != null && current.CurrentAddress == target)
                    {
                        return;
                    }

                    if (standby?.CurrentAddress != target)
                    {
                        LoadStandby(target);
                    }

                    if (!IsEnded && desiredAddress == target && standby?.IsBound == true)
                    {
                        SwitchToStandby();
                    }

                    if (desiredAddress == target)
                    {
                        return;
                    }
                }
            }
            finally
            {
                applyingModel = false;
            }
        }

        private void LoadStandby(string address)
        {
            bool needsView = standby == null;
            PrefabView model = standby ??= views.Create<PrefabView>();
            try
            {
                if (needsView)
                {
                    model.SetResources(resources);
                }

                Presentation?.ForgetModel(model.InstanceRoot);
                model.LoadHidden(address, desiredPosition, HandleStandbyReady, HandleStandbyFailed);
            }
            catch
            {
                HandleStandbyFailed(model, address);
                throw;
            }
        }

        private void HandleStandbyReady(PrefabView model, GameObject _)
        {
            // PrefabView 已确认本次资源凭证；这里只判断实体槽与最新目标。
            if (ReferenceEquals(standby, model) && model.CurrentAddress == desiredAddress)
            {
                ApplyDesiredModel();
            }
        }

        private void HandleStandbyFailed(PrefabView model)
        {
            HandleStandbyFailed(model, model.CurrentAddress);
        }

        private void HandleStandbyFailed(PrefabView model, string address)
        {
            if (IsEnded || !ReferenceEquals(standby, model))
            {
                return;
            }

            standby = null;
            ViewFactory factory = views;
            try
            {
                // 只终止无旧模型可用的当前位置请求；候选失败不影响正在使用的旧槽。
                if (address == desiredAddress && CurrentView?.InstanceRoot == null)
                {
                    initialModelFailed = true;
                    Presentation?.SetInitialModelLoadFailed(true);
                }
            }
            finally
            {
                factory.ReleaseAndReport(model);
            }
        }

        private void SwitchToStandby()
        {
            PrefabView next = standby;
            GameObject root = next.InstanceRoot;
            if (root == null)
            {
                HandleStandbyFailed(next);
                return;
            }

            PrefabView previous = current;
            current = next;
            standby = previous;
            root.transform.position = desiredPosition;

            // 激活会同步触发 OnEnable。新建的表现只登记当前模型，不接管本次旧层渲染闸。
            EntityPresentation presentation = Presentation;
            presentation?.StageModel(root);
            if (IsEnded)
            {
                return;
            }

            // 先激活被独立锁住渲染的新层级，禁止把外层挂点迁到 inactive 子树。
            root.SetActive(true);
            if (IsEnded)
            {
                return;
            }

            presentation?.Rebind(root, next.CurrentAddress);
            if (IsEnded)
            {
                return;
            }

            GameObject previousRoot = previous?.InstanceRoot;
            if (previousRoot != null)
            {
                presentation?.PublishModel(previousRoot, false);
                previousRoot.SetActive(false);
            }

            if (!IsEnded)
            {
                presentation?.PublishModel(root, true);
            }
        }

        /// <summary>先结束本次表现挂接，再归还两个主模型；保留第一个清理异常。</summary>
        protected override void ReleaseInFactory()
        {
            PrefabView lastCurrent = current;
            PrefabView lastStandby = standby;
            EntityPresentation lastPresentation = Presentation;
            current = null;
            standby = null;
            Presentation = null;
            desiredAddress = null;
            desiredPosition = default;
            initialModelFailed = false;

            Exception firstError = null;
            try
            {
                try
                {
                    lastPresentation?.Close();
                }
                catch (Exception error)
                {
                    firstError = error;
                }

                lastPresentation?.ForgetModel(lastStandby?.InstanceRoot);
                lastPresentation?.ForgetModel(lastCurrent?.InstanceRoot);
                ReleaseView(lastStandby, ref firstError);
                ReleaseView(lastCurrent, ref firstError);
            }
            finally
            {
                Owner = null;
                entityId = 0;
                entityType = null;
                resources = null;
                views = null;
                addressResolver = null;
            }

            if (firstError != null)
            {
                ExceptionDispatchInfo.Capture(firstError).Throw();
            }
        }

        private void ReleaseView(PrefabView view, ref Exception firstError)
        {
            if (view == null)
            {
                return;
            }

            try
            {
                views.Release(view);
            }
            catch (Exception error)
            {
                if (firstError == null)
                {
                    firstError = error;
                }
                else
                {
                    ExceptionService.Instance.Report(error);
                }
            }
        }

        private void EnsureOpen()
        {
            if (IsEnded)
            {
                throw new InvalidOperationException($"The view for entity {entityId} is closed.");
            }
        }
    }
}
