using System;
using System.Collections.Generic;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>保存一次实体表现的 AOI 状态，并统一控制登记模型自带的 Renderer。</summary>
    internal sealed class AoiVisibilityGroup
    {
        private readonly Dictionary<GameObject, ModelRenderers> renderersByModel = new();
        private bool isModelVisible = true;

        internal bool IsVisible { get; private set; } = true;
        internal event Action Changed;

        /// <summary>在运行时武器与 FX 挂入之前采集模型，包括静态关闭的 Renderer；缓存换回时不重复采集。</summary>
        internal void RegisterModel(GameObject model, bool isAllowed = true)
        {
            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            if (renderersByModel.ContainsKey(model))
            {
                return;
            }

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            var states = new RendererState[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                states[i] = new RendererState(renderers[i]);
            }

            var registered = new ModelRenderers(states, isAllowed);
            renderersByModel.Add(model, registered);
            Apply(registered.States, IsVisible && isModelVisible && registered.IsAllowed);
        }

        /// <summary>用模型自己的渲染闸掩蔽换模预备阶段，不需要关闭层级或干预其它模型。</summary>
        internal void SetModelAllowed(GameObject model, bool isAllowed)
        {
            if (model == null || !renderersByModel.TryGetValue(model, out ModelRenderers registered))
            {
                throw new InvalidOperationException("The model is not registered in this AOI visibility group.");
            }

            if (registered.IsAllowed != isAllowed)
            {
                registered.IsAllowed = isAllowed;
                Apply(registered.States, IsVisible && isModelVisible && isAllowed);
            }
        }

        /// <summary>模型不再由本组持有时解除登记；由调用方在模型隐藏或归还前清理。</summary>
        internal void UnregisterModel(GameObject model)
        {
            if (!ReferenceEquals(model, null) && renderersByModel.Remove(model, out ModelRenderers registered))
            {
                Apply(registered.States, true);
            }
        }

        /// <summary>只更新 AOI；不改变节点 Active，也不关闭角色表现对象。</summary>
        internal void SetVisible(bool visible)
        {
            if (IsVisible == visible)
            {
                return;
            }

            IsVisible = visible;
            ApplyModels();
            Changed?.Invoke();
        }

        /// <summary>给模型增加外部显隐条件，不向独立 FX 广播成 AOI 变化。</summary>
        internal void SetModelVisible(bool visible)
        {
            if (isModelVisible != visible)
            {
                isModelVisible = visible;
                ApplyModels();
            }
        }

        private void ApplyModels()
        {
            foreach (ModelRenderers registered in renderersByModel.Values)
            {
                Apply(registered.States, IsVisible && isModelVisible && registered.IsAllowed);
            }
        }

        private static void Apply(RendererState[] states, bool visible)
        {
            foreach (RendererState state in states)
            {
                if (state.Renderer != null)
                {
                    state.Renderer.enabled = visible && state.AssetEnabled;
                }
            }
        }

        /// <summary>同一模型的源 Renderer 及换模准备闸，与游戏 AOI 无关。</summary>
        private sealed class ModelRenderers
        {
            internal ModelRenderers(RendererState[] states, bool isAllowed)
            {
                States = states;
                IsAllowed = isAllowed;
            }

            internal RendererState[] States { get; }
            internal bool IsAllowed { get; set; }
        }

        /// <summary>保存登记时美术资源声明的 Renderer 开关，不以临时显隐覆盖它。</summary>
        private readonly struct RendererState
        {
            internal RendererState(Renderer renderer)
            {
                Renderer = renderer;
                AssetEnabled = renderer.enabled;
            }

            internal Renderer Renderer { get; }
            internal bool AssetEnabled { get; }
        }
    }
}
