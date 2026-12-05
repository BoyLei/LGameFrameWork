using System;
using UnityEngine;

namespace LGameFramework.Core
{
    /// <summary>提供每类服务的全局实例和统一释放入口。</summary>
    /// <remarks>宿主在主线程显式初始化和释放服务。</remarks>
    public abstract class ServiceModule<T> : Module where T : ServiceModule<T>, new()
    {
        private static T instance = default(T);

        /// <summary>首次访问时创建实例，释放内部资源后继续返回同一实例。</summary>
        public static T Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = new T();
                }

                return instance;
            }
        }

        /// <summary>记录模块启动并检查是否已通过单例入口创建模块。</summary>
        protected void CheckSingleton()
        {
            DateTime currentTime = DateTime.Now;
            Debug.Log($"Current time is: {currentTime.ToString("HH:mm:ss")}" + GetType().Name + "模块启动");

            if (instance == null)
            {
                var exp = new Exception("ServiceModule<" + typeof(T).Name + "> 无法直接实例化，因为它是一个单例!");
                throw exp;
            }
        }

        /// <summary>调用模块释放入口，保留单例供下次初始化。</summary>
        public override void Release()
        {
            base.Release();
        }
    }
}
