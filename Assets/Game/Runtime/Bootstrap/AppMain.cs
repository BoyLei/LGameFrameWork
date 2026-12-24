using System;
using System.Runtime.ExceptionServices;
using AddressableResources;
using LGame.Game.Entities;
using LGame.Game.Settings;
using LGameFramework.Core;
using UnityEngine;

/// <summary>
/// 装配项目级服务，调度当帧工作，并负责关闭所持有的服务。
/// </summary>
public sealed class AppMain : ServiceModule<AppMain>
{
    private ExceptionService exceptions;
    private PoolManager pools;
    private RecycleFactory recycleFactory;
    private GameObject fxStagingRoot;

    /// <summary>由应用持有的资源服务，使用启动时的品质配置。</summary>
    public ResourceManager Resources { get; private set; }

    /// <summary>应用持有的会话管理器；在资源服务初始化后创建，关闭时先于资源服务释放。</summary>
    public SessionManager Sessions { get; private set; }

    private void Initialize(Transform host)
    {
        exceptions = ExceptionService.Init();
        try
        {
            ResourceConfiguration configuration = ResConfig.Get(GameQualitySettings.GetQualityLevel());
            recycleFactory = RecycleFactory.Init(host);
            pools = PoolManager.Init(configuration.DestroyBudget);
            Resources = ResourceManager.Init(host, configuration);
            fxStagingRoot = new GameObject("FX Pending Model (Hidden)");
            fxStagingRoot.SetActive(false);
            if (Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(fxStagingRoot);
            }

            Sessions = new SessionManager(Resources, recycleFactory, null, null, fxStagingRoot.transform);
        }
        catch (Exception startupError)
        {
            ReleaseServices(startupError);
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

    /// <summary>逆序关闭各模块，最后关闭异常上报。全部尝试后重抛首个异常。</summary>
    public override void Release()
    {
        ReleaseServices(null);
    }

    private void ReleaseServices(Exception startupError)
    {
        SessionManager sessions = Sessions;
        GameObject stagingRoot = fxStagingRoot;
        ResourceManager resources = Resources;
        PoolManager poolManager = pools;
        RecycleFactory factory = recycleFactory;
        ExceptionService reports = exceptions;
        Sessions = null;
        fxStagingRoot = null;
        Resources = null;
        pools = null;
        recycleFactory = null;
        exceptions = null;

        // 启动回滚时原异常由 Initialize 重抛，后续清理错误只报告。
        Exception firstError = startupError;
        void Close(Action release)
        {
            try
            {
                release();
            }
            catch (Exception exception)
            {
                if (firstError == null)
                {
                    firstError = exception;
                }
                else
                {
                    reports.Report(exception);
                }
            }
        }

        if (sessions != null)
        {
            Close(sessions.Close);
        }

        if (stagingRoot != null)
        {
            Close(() =>
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(stagingRoot);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(stagingRoot);
                }
            });
        }

        if (resources != null)
        {
            Close(resources.Release);
        }

        if (poolManager != null)
        {
            Close(poolManager.Release);
        }

        if (factory != null)
        {
            Close(factory.Release);
        }

        reports?.Release();
        if (startupError == null && firstError != null)
        {
            ExceptionDispatchInfo.Capture(firstError).Throw();
        }
    }

    internal void Tick()
    {
        pools.Tick();
        Resources.Tick();
        Sessions?.Fx.Tick(Time.deltaTime);
    }
}
