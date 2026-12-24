using System;
using LGame.Game.Views;
using UnityEngine;

namespace LGame.Game.Entities
{
    /// <summary>一次实体表现的稳定平移根、当前模型和可缓存的挂点来源；不持有 FX 或模型租约。</summary>
    internal sealed class FxSocketBindings
    {
        private Transform translationRoot;
        private ViewSocketMap socketMap;

        internal FxSocketBindings(long entityId, Transform translationRoot)
        {
            if (translationRoot == null)
            {
                throw new ArgumentNullException(nameof(translationRoot));
            }

            EntityId = entityId;
            this.translationRoot = translationRoot;
        }

        internal long EntityId { get; }
        internal Transform TranslationRoot => translationRoot;
        internal Transform ModelRoot { get; private set; }
        internal string ModelAddress { get; private set; }
        internal bool HasModel => ModelRoot != null;
        internal bool ModelLoadFailed { get; private set; }
        internal bool IsRemoved { get; private set; }
        internal Vector3 BodyScale { get; private set; } = Vector3.one;
        internal int ModelVersion { get; private set; }
        internal event Action Changed;
        internal event Action Removing;

        /// <summary>只在新模型可用时刷新引用。加载待命模型时保留原挂点，不发清空通知。</summary>
        internal void SetModel(GameObject model, string address)
        {
            if (IsRemoved)
            {
                throw new InvalidOperationException("The FX socket source has been removed.");
            }

            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            ModelRoot = model.transform;
            socketMap = model.GetComponent<ViewSocketMap>();
            ModelLoadFailed = false;
            ModelAddress = address;
            ModelVersion++;
            Changed?.Invoke();
        }

        internal void SetModelLoadFailed(bool failed)
        {
            if (!IsRemoved && !HasModel && ModelLoadFailed != failed)
            {
                ModelLoadFailed = failed;
                Changed?.Invoke();
            }
        }

        internal void SetBodyScale(Vector3 scale)
        {
            if (IsRemoved)
            {
                throw new InvalidOperationException("The FX socket source has been removed.");
            }

            if (BodyScale != scale)
            {
                BodyScale = scale;
                Changed?.Invoke();
            }
        }

        internal Transform ResolveSocket(string socketId)
        {
            if (string.IsNullOrWhiteSpace(socketId))
            {
                return translationRoot;
            }

            return socketMap != null ? socketMap.Find(socketId) : null;
        }

        /// <summary>真实退役时先通知绑定读取最后姿态，再清引用；暂时出 AOI 不能走此入口。</summary>
        internal void Remove()
        {
            if (IsRemoved)
            {
                return;
            }

            IsRemoved = true;
            try
            {
                Removing?.Invoke();
            }
            finally
            {
                Removing = null;
                socketMap = null;
                ModelRoot = null;
                translationRoot = null;
                Action changed = Changed;
                Changed = null;
                changed?.Invoke();
            }
        }
    }
}
