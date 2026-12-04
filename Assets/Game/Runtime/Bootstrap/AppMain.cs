using System;
using AddressableResources;
using LGame.Game.Settings;
using LGameFramework.Core;
using UnityEngine;

/// <summary>
/// 装配项目级服务，调度当帧和帧末工作，并负责关闭所持有的服务。
/// </summary>
public sealed class AppMain
{
    /// <summary>当前由 Unity 入口启动的实例，应用未运行时为空。</summary>
    public static AppMain Instance { get; private set; }

    /// <summary>由应用持有的资源服务，使用启动时的品质配置。</summary>
    public ResourceManager Resources { get; }

    private AppMain(Transform host)
    {
        Resources = new ResourceManager(host, ResConfig.Get(GameQualitySettings.GetQualityLevel()));
    }

    /// <summary>由 Unity 主线程调用，启动成功的入口取得关闭责任。</summary>
    internal static bool TryStart(Transform host, out AppMain app)
    {
        if (Instance != null)
        {
            app = null;
            return false;
        }

        if (host == null || host.parent != null)
        {
            throw new ArgumentException("AppMain requires a root GameObject as its host.", nameof(host));
        }

        app = new AppMain(host);
        Instance = app;
        return true;
    }

    /// <summary>业务停止后在 Unity 主线程关闭资源服务并撤下全局实例。</summary>
    public void RequestStop()
    {
        try
        {
            Resources.Shutdown();
        }
        finally
        {
            ClearInstance();
        }
    }

    internal void Tick()
    {
        Resources.Tick();
    }

    internal void ProcessEndOfFrame(Action<Exception> reportException)
    {
        RecycleFactory.Shared.ProcessPendingReleases(reportException);
    }

    /// <summary>仅当当前实例仍由此对象代表时，撤下全局引用。</summary>
    internal void ClearInstance()
    {
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }
}
