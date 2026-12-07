using System;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>单次资源请求状态，按借出次数区分新旧凭证。</summary>
    /// <remarks>
    /// 实例由资源服务通过托管请求池复用。每次借出增加 Version 并重置状态；
    /// 归还后保持版本并视为终结。旧句柄通过版本与终结标记判断失效。
    /// </remarks>
    internal sealed class Request
    {
        /// <summary>本次借出的版本号；每次借出递增，归还后保持。</summary>
        internal long Version { get; private set; }

        internal UObject Owner { get; set; }

        internal Action DetachLoadCompletion { get; set; }

        /// <summary>本次借出是否已取消；取消后对外句柄立即视为终结。</summary>
        internal bool IsCancelled { get; private set; }

        /// <summary>本次借出是否已完成最终交付或取消清理。</summary>
        internal bool IsDone { get; private set; }

        /// <summary>是否正在完成回调或预热推进的当前栈上处理。</summary>
        internal bool IsProcessing { get; set; }

        /// <summary>是否仍登记在待处理索引中。</summary>
        internal bool IsProtected { get; set; }

        /// <summary>是否已经归还到请求池。</summary>
        internal bool IsReturned { get; private set; }

        /// <summary>是否仍可交付或继续处理；取消、终结和失效 owner 都不可用。</summary>
        internal bool IsValid => !IsCancelled && !IsDone && (ReferenceEquals(Owner, null) || Owner != null);

        /// <summary>借出时调用，递增版本并完整重置本次状态。</summary>
        internal void Begin(UObject owner)
        {
            Version++;
            Owner = owner;
            DetachLoadCompletion = null;
            IsCancelled = false;
            IsDone = false;
            IsProcessing = false;
            IsProtected = false;
            IsReturned = false;
        }

        /// <summary>核对捕获回调是否仍属于当前借出的同一版本且尚未终结。</summary>
        internal bool IsCurrent(long version)
        {
            return Version == version && !IsDone;
        }

        /// <summary>取消指定版本的本次请求；旧版本和已终结请求不生效。</summary>
        internal void Cancel(long version)
        {
            if (Version == version && !IsDone && !IsCancelled)
            {
                IsCancelled = true;
            }
        }

        /// <summary>在最终交付前设置终结状态，并解除业务 owner 引用。</summary>
        internal void Finish()
        {
            IsDone = true;
            Owner = null;
        }

        /// <summary>归还请求池前清空引用和瞬时状态，保留版本号。</summary>
        internal void ClearForPool()
        {
            Owner = null;
            DetachLoadCompletion = null;
            IsCancelled = false;
            IsDone = true;
            IsProcessing = false;
            IsProtected = false;
            IsReturned = true;
        }
    }
}
