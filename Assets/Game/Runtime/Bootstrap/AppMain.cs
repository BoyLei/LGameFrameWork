using System;
using AddressableResources;
using LGame.Game.Settings;
using LGameFramework.Core;
using UnityEngine;

/// <summary>
/// 装配项目级服务，调度当帧和帧末工作，并负责关闭所持有的服务。
/// </summary>
public sealed class AppMain : ServiceModule<AppMain>
{
    private readonly PoolManager pools;
    private readonly RecycleFactory recycleFactory;

    /// <summary>由应用持有的资源服务，使用启动时的品质配置。</summary>
    public ResourceManager Resources { get; }

    private AppMain(Transform host)
    {
        ResourceConfiguration configuration = ResConfig.Get(GameQualitySettings.GetQualityLevel());
        recycleFactory = RecycleFactory.Start(Debug.LogException);
        try
        {
            pools = PoolManager.Start(configuration.DestroyBudget);
            Resources = ResourceManager.Start(host, configuration);
        }
        catch
        {
            try
            {
                pools?.Shutdown();
            }
            finally
            {
                recycleFactory.Shutdown();
            }

            throw;
        }
    }

    /// <summary>由 Unity 主线程调用，启动成功的入口取得关闭责任。</summary>
    internal static bool TryStart(Transform host, out AppMain app)
    {
        if (IsStarted)
        {
            app = null;
            return false;
        }

        if (host == null || host.parent != null)
        {
            throw new ArgumentException("AppMain requires a root GameObject as its host.", nameof(host));
        }

        app = StartService(() => new AppMain(host));
        return true;
    }

    /// <summary>业务停止后在 Unity 主线程关闭资源服务并撤下全局实例。</summary>
    public void RequestStop()
    {
        Shutdown();
    }

    /// <summary>按依赖顺序释放资源服务、池服务和回收工厂。</summary>
    protected override void OnShutdown()
    {
        try
        {
            Resources.Shutdown();
        }
        finally
        {
            try
            {
                pools.Shutdown();
            }
            finally
            {
                recycleFactory.Shutdown();
            }
        }
    }

    internal void Tick()
    {
        pools.Tick();
        Resources.Tick();
    }

    internal void ProcessEndOfFrame(Action<Exception> reportException)
    {
        recycleFactory.ProcessPendingReleases(reportException);
    }

    /// <summary>仅当当前实例仍由此对象代表时，撤下全局引用。</summary>
    internal void ClearInstance()
    {
        ClearServiceRegistration();
    }
}
