using System;
using UnityEngine;

namespace LGameFramework.Core
{
    /// <summary>跨场景驱动共享回收工厂的帧末清理。</summary>
    internal sealed class RecycleFactoryDriver : MonoBehaviour
    {
        private static readonly Action<Exception> reportCleanupException = Debug.LogException;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            var driverObject = new GameObject(nameof(RecycleFactoryDriver));
            DontDestroyOnLoad(driverObject);
            driverObject.AddComponent<RecycleFactoryDriver>();
        }

        private void LateUpdate()
        {
            RecycleFactory.Shared.ProcessPendingReleases(reportCleanupException);
        }
    }
}
