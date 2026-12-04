using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UObject = UnityEngine.Object;

namespace AddressableResources
{
    /// <summary>比较托管引用身份，供 Unity 对象销毁后的记录清理使用。</summary>
    internal sealed class ObjectReferenceComparer : IEqualityComparer<UObject>
    {
        internal static ObjectReferenceComparer Instance { get; } = new ObjectReferenceComparer();

        public bool Equals(UObject first, UObject second)
        {
            return ReferenceEquals(first, second);
        }

        public int GetHashCode(UObject value)
        {
            return RuntimeHelpers.GetHashCode(value);
        }
    }
}
