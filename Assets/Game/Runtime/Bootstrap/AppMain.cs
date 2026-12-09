using System;
using AddressableResources;
using LGame.Game.Entities;
using LGame.Game.Settings;
using LGameFramework.Core;
using UnityEngine;

/// <summary>
/// 装配项目级服务，调度当帧和帧末工作，并负责关闭所持有的服务。
/// </summary>
public sealed class AppMain : ServiceModule<AppMain>
{
    private PoolManager pools;
    private RecycleFactory recycleFactory;

    /// <summary>由应用持有的资源服务，使用启动时的品质配置。</summary>
    public ResourceManager Resources { get; private set; }

    /// <summary>应用持有的会话管理器；在资源服务初始化后创建，关闭时先于资源服务释放。</summary>
    public SessionManager Sessions { get; private set; }

    private void Initialize(Transform host)
    {
        ResourceConfiguration configuration = ResConfig.Get(GameQualitySettings.GetQualityLevel());
        recycleFactory = RecycleFactory.Init(Debug.LogException);
        try
        {
            pools = PoolManager.Init(configuration.DestroyBudget);
            Resources = ResourceManager.Init(host, configuration);
            Sessions = new SessionManager(Resources, recycleFactory);
        }
        catch
        {
            SessionManager sessions = Sessions;
            ResourceManager resources = Resources;
            PoolManager poolManager = pools;
            RecycleFactory factory = recycleFactory;
            Sessions = null;
            Resources = null;
            pools = null;
            recycleFactory = null;

            try
            {
                sessions?.Close();
            }
            finally
            {
                try
                {
                    resources?.Release();
                }
                finally
                {
                    try
                    {
                        poolManager?.Release();
                    }
                    finally
                    {
                        factory.Release();
                    }
                }
            }

            throw;
        }
    }

    /// <summary>由 Unity 主线程调用，启动成功的入口取得关闭责任。</summary>
    internal static bool TryInit(Transform host, out AppMain app)
    {
        app = null;
        AppMain service = Instance;
        if (service.Resources != null)
        {
            return false;
        }

        if (host == null || host.parent != null)
        {
            throw new ArgumentException("AppMain requires a root GameObject as its host.", nameof(host));
        }

        service.Initialize(host);
        app = service;
        return true;
    }

    /// <summary>按依赖顺序释放会话、资源服务、池服务和回收工厂。</summary>
    public override void Release()
    {
        SessionManager sessions = Sessions;
        ResourceManager resources = Resources;
        PoolManager poolManager = pools;
        RecycleFactory factory = recycleFactory;
        Sessions = null;
        Resources = null;
        pools = null;
        recycleFactory = null;

        try
        {
            sessions?.Close();
        }
        finally
        {
            try
            {
                resources?.Release();
            }
            finally
            {
                try
                {
                    poolManager?.Release();
                }
                finally
                {
                    factory?.Release();
                }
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
        recycleFactory.ProcessPendingRecycles(reportException);
    }
}
