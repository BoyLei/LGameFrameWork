using UnityEngine;

namespace LGameFramework.Core
{
    /// <summary>从 Unity 帧末推进托管对象回收，不向业务提供主动推进入口。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    internal sealed class RecycleFrameDriver : MonoBehaviour
    {
        private RecycleFactory factory;

        internal void Bind(RecycleFactory owner)
        {
            factory = owner;
            enabled = owner != null;
        }

        private void LateUpdate()
        {
            factory?.ProcessPendingRecycles();
        }
    }
}
