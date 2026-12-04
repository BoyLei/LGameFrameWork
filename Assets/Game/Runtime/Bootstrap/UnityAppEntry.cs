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
            if (!AppMain.TryStart(transform, out app))
            {
                Destroy(this);
                return;
            }

            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            app?.Tick();
        }

        private void LateUpdate()
        {
            if (app == null)
            {
                return;
            }

            if (AppMain.Instance == app || AppMain.Instance == null)
            {
                app.ProcessEndOfFrame(reportCleanupException);
            }

            if (app.Resources.IsShutdownComplete)
            {
                app = null;
            }
        }

        private void OnApplicationQuit()
        {
            app?.RequestStop();
        }

        private void OnDestroy()
        {
            app?.StopWithoutFrameDriver(reportCleanupException);
        }
    }
}
