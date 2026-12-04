using System;

namespace AddressableResources
{
    /// <summary>一次资源请求的交付结果。失败时由 Error 提供原因。</summary>
    public readonly struct Result<T>
    {
        /// <summary>成功交付的值；其释放责任由具体请求 API 约定。</summary>
        public T Value { get; }

        /// <summary>失败原因；成功时为 null。</summary>
        public Exception Error { get; }

        /// <summary>请求是否成功。</summary>
        public bool Success => Error == null;

        internal Result(T value, Exception error = null)
        {
            Value = value;
            Error = error;
        }
    }
}
