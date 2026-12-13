using System.Runtime.CompilerServices;

// 测试专用：Editor 测试程序集通过 internal IResourceBackend 与 ResourceService(IResourceBackend) 注入替身后端，
// 验证资源服务的句柄与释放契约。该可见性不开放 Runtime 公共 API，也不参与运行时装配；
// 因跨程序集测试必须访问内部接口与构造，移除会破坏现有隔离测试，故保留并在此显式标记。
[assembly: InternalsVisibleTo("LGameFramework.Tests.EditMode")]

// 独立测试可模拟帧末；游戏运行时程序集不具备内部权限。
[assembly: InternalsVisibleTo("LGame.Game.Tests.EditMode")]
[assembly: InternalsVisibleTo("LGame.Game.Tests.PlayMode")]
