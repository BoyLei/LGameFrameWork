using System;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>单次请求状态。终结后不复用，避免旧句柄取消新请求。</summary>
    internal sealed class Request
    {
        internal UObject Owner { get; set; }

        internal Action DetachLoadCompletion { get; set; }

        internal bool IsCancelled { get; set; }

        internal bool IsDone { get; private set; }

        internal bool IsValid => !IsCancelled && (ReferenceEquals(Owner, null) || Owner != null);

        internal void Finish()
        {
            IsDone = true;
            Owner = null;
        }
    }
}
