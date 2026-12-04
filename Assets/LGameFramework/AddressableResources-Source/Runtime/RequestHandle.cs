namespace AddressableResources
{
    /// <summary>仅控制一次尚未交付的请求，不拥有交付后的资源。</summary>
    /// <remarks>仅限 Unity 主线程使用。请求对象不复用，旧句柄不能取消后续请求。</remarks>
    public readonly struct RequestHandle
    {
        private readonly Request request;

        /// <summary>请求是否已终结。默认句柄为 true。取消在加载完成或预热推进时确认，关闭服务时立即终结请求。</summary>
        public bool IsDone => request == null || request.IsDone;

        internal RequestHandle(Request request)
        {
            this.request = request;
        }

        /// <summary>标记取消本请求，不取消共享加载、不触发回调、不回收已交付资源。</summary>
        public void Cancel()
        {
            if (request != null && !request.IsDone)
            {
                request.IsCancelled = true;
            }
        }
    }
}
