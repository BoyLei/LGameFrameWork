using System;
using UnityEngine;

namespace LGame.Game.Bootstrap
{
    /// <summary>
    /// 将启动场景的 Unity 生命周期转发给跨场景运行的 AppMain。
    /// </summary>
    public sealed class UnityAppEntry : MonoBehaviour
    {
        private static readonly Action<Exception> reportCleanupException = Debug.LogException;

        private AppMain app;

        private void Awake()
        {
            if (!AppMain.TryStart(out app))
            {
                Destroy(this);
                return;
            }

            DontDestroyOnLoad(gameObject);
        }

        private void LateUpdate()
        {
            app?.ProcessEndOfFrame(reportCleanupException);
        }

        private void OnDestroy()
        {
            app?.Stop();
        }
    }
}
