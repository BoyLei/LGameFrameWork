# LGameFramework

AI 协作从 [AGENTS.md](AGENTS.md) 开始；多人协作的目录、代码和资源约定见 [工程规范 v0.1（讨论草案）](Docs/Standards/ProjectConventions.md)。C# 规则见 [CSharpStyle.md](Docs/Standards/CSharpStyle.md)，编辑器格式设置见 [.editorconfig](.editorconfig)，新增资源归属与分包方向见 [资源目录规范](Docs/Standards/ResourceStructure.md)。当前目标先做单机版本，网络、热更新与美术细则保留为 TODO。

Unity 2022.3 游戏框架第一版，资源模块基于 Addressables 1.21.21。
现有工程记录为 **2022.3.62f3c1（中国版）**；目标 API 为用户指定的 2022.3.62f1。
没有改写 ProjectVersion.txt。请优先使用现有工程对应的编辑器打开。

## 目录

下方为现有布局；资源根目录已按 [资源目录规范](Docs/Standards/ResourceStructure.md) 调整，具体模块/地图有内容时再创建。

```text
Assets/
├── LGameFramework/
│   ├── Runtime/
│   │   ├── Core/                # 框架公共基础
│   │   └── Resource/           # 旧资源服务，由框架示例和测试使用
│   ├── AddressableResources-Source/  # 游戏使用的 ResourceManager
│   ├── Editor/Resource/         # 资源编辑器工具（独立 Editor 程序集）
│   ├── Samples/ResourceDemo/    # 可选示例（独立程序集）
│   └── Tests/EditMode/          # 资源生命周期测试
├── Game/
│   ├── Runtime/Bootstrap/      # UnityAppEntry 接入 Unity，AppMain 装配并驱动框架服务
│   ├── Runtime/Features/       # 以后按 Login、Battle 等业务功能扩展
│   ├── Runtime/Settings/       # 全局品质及生成的资源配置
│   ├── Editor/                 # 游戏专属编辑器工具，Unity 默认 Editor 编译边界
│   └── Content/
│       ├── Common/             # 跨模块共享资源
│       ├── Modules/            # 模块专属资源
│       └── Worlds/             # 地图共享与区块内容
├── ThirdParty/                 # 外部插件及许可证
├── Scenes/                     # 保留现有场景
└── Settings/                   # 保留现有 URP 设置
Docs/ResourceSystem/             # 模块计划、设计、Review、验证、下一轮
Tools/                          # 云端检查工具
```

框架借鉴 [UnityGameFramework](https://github.com/EllanJiang/UnityGameFramework/tree/master/Scripts) 的 Runtime/Editor 和职责模块划分，以及 [QFramework](https://github.com/liangxiegame/QFramework/tree/master/QFramework.Unity2018%2B/Assets) 的框架、工具和测试隔离。没有引入其代码。
游戏依赖 AddressableResources.Runtime 和框架 Core。资源运行时依赖 Addressables 和框架 Core。独立示例继续使用框架原有资源接口。
UI、网络和流程等模块未来按职责加入 Runtime。

Stars 中已评估或已迁移的设计见 [Stars 设计参考](Docs/Stars/README.md)。

继续实体工厂与 View 的工作时，先读 [实体模块交接](Docs/Entities/README.md)。会话分层、实体/AOI/场景内容作用域和接入点见 [会话分层设计与交接](Docs/Entities/session-architecture.md)。移动/同步相关的设计与实现先读 [移动同步设计与实现交接](Docs/Entities/movement-sync.md)。

## 本地快速体验

1. 拉取本分支，等待 Unity Package Manager 导入 Addressables 及 Scriptable Build Pipeline。
2. 菜单 **LGameFramework → Resources → Create Demo Addressable** 在 `Assets/LGameFramework/Samples/ResourceDemo/Prefabs` 创建 cube Prefab、默认 Addressables Settings 和 `demo/cube` 地址。重复执行保留已有 Prefab/地址设置。
3. 打开 SampleScene，新建空物体，挂载 `ResourceDemo`，进入 Play Mode，应出现一个 Cube；销毁示例物体后，实例应被释放。
4. 首次在 Groups 窗口使用 **Use Asset Database** 模式验证编辑器逻辑。验证真实 Bundle 时执行 **Build → New Build → Default Build Script**，再切换 **Use Existing Build**；Player 构建也需要有效的 Addressables 内容构建。
5. 在 Test Runner 的 **EditMode** 中运行 `ResourceServiceTests`。

`SampleScene` 的 `UnityAppEntry` 启动跨场景的 `AppMain`，在 `Update` 推进资源服务，由 `RecycleFrameDriver.LateUpdate` 调度共享回收工厂。业务通过 `AppMain.Instance.Resources` 取得 `ResourceManager`。应用启动时按全局品质选用资源配置，修改和生成见 [全局品质与资源配置](Docs/ResourceSystem/resource-config.md)。

继续讨论资源系统时，先读 [Project3D 资源系统交接](Docs/ResourceSystem/next-round.md)。

## 游戏资源 API

- 在 Unity 主线程操作。通过 `Spawn` 获取 Prefab 实例并配对 `Recycle`。通过 `Load<T>` 获取非 Prefab 资源并配对 `Release`。
- `Spawn`、`Load` 和 `Prewarm` 返回请求句柄。退出业务时取消未交付请求，并归还已经交付的资源。
- 关闭应用时先停用业务，再调用 `AppMain.Instance.Release()`，提交实例销毁并归还资源句柄。单例对象保留供下次初始化。
- `ResourceDemo` 与 `ResourceServiceTests` 继续使用旧服务的 Task、句柄和作用域，可独立运行。游戏服务的详细规则见 [资源模块设计](Assets/LGameFramework/AddressableResources-Source/DESIGN.md)。

## 云端验证

不需要 Unity 或许可证。安装 .NET 8 SDK 后：

```bash
python3 Tools/validate_framework.py
python3 Tools/test_resource_lifecycle.py
```

第二项使用仓库中同一组 NUnit 测试与实际 ResourceService/Handle/Scope 源码，在临时目录中以类型替身隔离 UnityEngine 和 Addressables 后端；验证生命周期逻辑，**不证明 Unity 编译、Bundle、实际 Prefab 销毁或平台构建通过**。首次执行需要访问 NuGet。真实引擎验收见 [模块测试记录](Docs/ResourceSystem/module-tests.md)。
