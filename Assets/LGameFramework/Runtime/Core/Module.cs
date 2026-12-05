using UnityEngine;

namespace LGameFramework.Core
{
    /// <summary>提供模块公共的释放入口。</summary>
    public abstract class Module
    {
        /// <summary>释放模块。</summary>
        public virtual void Release()
        {
            Debug.Log($"{GetType().Name}: Release");
        }
    }
}
