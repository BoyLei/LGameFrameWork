namespace AddressableResources
{
    /// <summary>仅控制一次尚未交付的请求，不拥有交付后的资源。</summary>
    /// <remarks>
    /// 仅限 Unity 主线程使用。句柄保存请求对象和当次借出版本；
    /// 请求对象回池复用后，旧句柄的 IsDone 仍为 true，Cancel 不影响新请求。
    /// </remarks>
    public readonly struct RequestHandle
    {
        private readonly Request request;
        private readonly long version;

        /// <summary>请求是否已终结。默认句柄、旧版本或已取消请求均为 true。</summary>
        public bool IsDone =>
            request == null || request.IsDone || request.IsCancelled || request.Version != version;

        internal RequestHandle(Request request, long version)
        {
            this.request = request;
            this.version = version;
        }

        /// <summary>标记取消本次请求，不取消共享加载、不触发回调、不回收已交付资源。</summary>
        public void Cancel()
        {
            if (request != null)
            {
                request.Cancel(version);
            }
        }
    }
}
