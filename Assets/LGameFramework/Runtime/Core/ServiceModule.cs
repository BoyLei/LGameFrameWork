using System;

namespace LGameFramework.Core
{
    /// <summary>维护一类服务的全局实例，并统一处理显式启动和关闭。</summary>
    /// <remarks>由宿主在主线程按依赖顺序启动和关闭服务。</remarks>
    public abstract class ServiceModule<T> where T : ServiceModule<T>
    {
        private static T instance;
        private static bool isTransitioning;

        /// <summary>服务是否已由宿主启动。</summary>
        public static bool IsStarted => instance != null;

        /// <summary>当前服务实例。宿主尚未启动服务时抛出异常。</summary>
        public static T Instance => instance ??
            throw new InvalidOperationException(typeof(T).Name + " has not been started.");

        /// <summary>构造成功后发布服务实例。重复或重入启动会被拒绝。</summary>
        protected static T StartService(Func<T> create)
        {
            if (IsStarted || isTransitioning)
            {
                throw new InvalidOperationException(typeof(T).Name + " is already running or changing state.");
            }

            isTransitioning = true;
            try
            {
                instance = create() ?? throw new InvalidOperationException(typeof(T).Name + " did not create an instance.");
                return instance;
            }
            finally
            {
                isTransitioning = false;
            }
        }

        /// <summary>由宿主关闭当前实例，关闭钩子结束后撤下全局引用。</summary>
        public void Shutdown()
        {
            if (!ReferenceEquals(instance, this) || isTransitioning)
            {
                return;
            }

            isTransitioning = true;
            try
            {
                OnShutdown();
            }
            finally
            {
                instance = null;
                isTransitioning = false;
            }
        }

        /// <summary>释放服务自身持有的资源。宿主负责先停用依赖该服务的模块。</summary>
        protected abstract void OnShutdown();

        /// <summary>宿主入口销毁时撤下其注册的全局引用。</summary>
        protected void ClearServiceRegistration()
        {
            if (!isTransitioning && ReferenceEquals(instance, this))
            {
                instance = null;
            }
        }
    }
}
