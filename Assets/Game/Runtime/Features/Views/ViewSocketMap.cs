using System;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>把模型的稳定挂点 ID 映射到此模型实例的 Transform。</summary>
    public sealed class ViewSocketMap : MonoBehaviour
    {
        /// <summary>模型挂点名称与骨骼引用的映射。</summary>
        [Serializable]
        private struct Socket
        {
            public string id;
            public Transform target;
        }

        [SerializeField] private Socket[] sockets = Array.Empty<Socket>();

        // 与模型导出约定一致：缺少 Top_D 时沿用原高度，新模型默认 2。
        [SerializeField] private float modelHeight = 2f;

        /// <summary>最后一次命中 Top_D 时烘焙的世界高度差。</summary>
        internal float ModelHeight => modelHeight;

        internal Transform Find(string id)
        {
            foreach (Socket socket in sockets)
            {
                if (string.Equals(socket.id, id, StringComparison.Ordinal))
                {
                    return socket.target;
                }
            }

            return null;
        }
    }
}
