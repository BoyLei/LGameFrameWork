using System;
using LGameFramework.Core;
using LGameFramework.Resource;

/// <summary>
/// 装配项目级服务，调度帧末清理并负责关闭所持有的服务。
/// </summary>
public sealed class AppMain
{
    /// <summary>当前由 Unity 入口启动的实例，应用未运行时为空。</summary>
    public static AppMain Instance { get; private set; }

    /// <summary>由应用持有、按需初始化的资源服务。</summary>
    public IResourceService Resources { get; }

    private AppMain()
    {
        Resources = new ResourceService();
    }

    /// <summary>由 Unity 主线程调用，启动成功的入口取得关闭责任。</summary>
    internal static bool TryStart(out AppMain app)
    {
        if (Instance != null)
        {
            app = null;
            return false;
        }

        app = new AppMain();
        Instance = app;
        return true;
    }

    internal void ProcessEndOfFrame(Action<Exception> reportException)
    {
        RecycleFactory.Shared.ProcessPendingReleases(reportException);
    }

    /// <summary>由所属入口在 Unity 主线程调用，释放资源服务并清除实例。</summary>
    internal void Stop()
    {
        try
        {
            Resources.Dispose();
        }
        finally
        {
            Instance = null;
        }
    }
}
