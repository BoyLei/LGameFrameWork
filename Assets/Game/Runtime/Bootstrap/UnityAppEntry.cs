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

        private static UnityAppEntry currentEntry;

        private bool DrivesApplication => ReferenceEquals(currentEntry, this) && AppMain.Instance.Resources != null;

        private void Awake()
        {
            if (!AppMain.TryInit(transform, out _))
            {
                Destroy(this);
                return;
            }

            currentEntry = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (DrivesApplication)
            {
                AppMain.Instance.Tick();
            }
        }

        private void LateUpdate()
        {
            if (DrivesApplication)
            {
                AppMain.Instance.ProcessEndOfFrame(reportCleanupException);
            }
        }

        private void OnApplicationQuit()
        {
            if (DrivesApplication)
            {
                AppMain.Instance.Release();
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(currentEntry, this))
            {
                currentEntry = null;
            }
        }
    }
}
