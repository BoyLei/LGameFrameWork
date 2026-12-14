# Project3D 资源系统交接

## 新对话入口

[现行类图、生命周期图与架构图](current-design.md) · [归档 1.0](../旧版本设计/资源管理/1.0版本/README.md) · [归档 1.1](../旧版本设计/资源管理/1.1版本/README.md) · [运行时设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)

请先读本文和 [AGENTS.md](../../AGENTS.md)，然后从用户在新窗口提出的具体问题继续。旧交接基于 `5bd4b7c`，现行说明已按 `b3accbd` 之后的本地资源工作区校订，动手前重新看工作区状态和相关源码。开工、修改范围和验收以仓库规则及用户本轮要求为准。

实际工程使用 Unity `2022.3.62f3c1`、Addressables `1.21.21`、Unity Test Framework `1.1.33`。以工程版本文件和包清单为准。

## 最近完成的工作

- 已移植 Stars 的 `Module` 和 `ServiceModule<T>`。`Instance` 首次访问时在基类中执行 `new T()`，`CheckSingleton()` 和委托给 `Module.Release()` 的基类实现都已补齐。移植适配了本项目命名空间和日志。具体服务有各自的 `Init` 与 `Release`，释放内部资源后复用原实例。现有初始化入口没有调用 `CheckSingleton()`。它的原版检查只看静态实例是否为空，不能用来校验对象身份。 [Module.cs](../../Assets/LGameFramework/Runtime/Core/Module.cs) · [ServiceModule.cs](../../Assets/LGameFramework/Runtime/Core/ServiceModule.cs)
- Stars 原稿位于 `Stars/Assets/Scripts/StarFramework/Module/Framework/Module.cs` 与同目录的 `ServiceModule.cs`。具体服务示例位于 `Stars/Assets/Scripts/StarGame/Service/AtlasManager/AtlasManager.cs`。若用户要求直接移植，应先读完整原文件及实际调用点，逐项对照成员和行为。用户已明确移除通用的 `IsInitialized`、`CheckCanInitialize`、实例登记和构造函数 `Obsolete` 限制。
- 最短启动链是 `UnityAppEntry.Awake → AppMain.TryInit → RecycleFactory.Init → PoolManager.Init → ResourceManager.Init`。`UnityAppEntry` 的根节点跨场景保留，`Update` 驱动池和资源服务，`RecycleFactory.Init(host)` 绑定 `RecycleFrameDriver`，由该组件的 `LateUpdate` 调度回收工厂。应用退出时由当前入口调用 `AppMain.Release()`，先关闭业务会话，再依次清理资源、通用池、回收工厂和异常报告服务。`OnDestroy` 只解除当前入口的驱动身份。 [UnityAppEntry.cs](../../Assets/Game/Runtime/Bootstrap/UnityAppEntry.cs) · [AppMain.cs](../../Assets/Game/Runtime/Bootstrap/AppMain.cs)

## 已确认的资源职责

| 部分 | 当前职责 |
| --- | --- |
| `ResourceManager` | 游戏通过 `AppMain.Instance.Resources` 访问。负责 Addressables 加载、Unity 实例化、借还和销毁提交。每帧按预算取走各池筛出的过期或超容量节点，再根据资源账本处理销毁和句柄。 |
| `ResourceRuntime` 与 `PrefabRecord` | Runtime 内部维护 Prefab、普通资源、实例映射与借出状态。每个 Prefab 地址用一个记录持有句柄及其全部实例。普通帧内清理时，实例创建登记增计数，确认实际销毁后减计数。借还及提交 `Destroy` 不改变计数。引用归零后进入缓存计时，符合条件时由 ResourceManager 释放句柄。 |
| `GameObjectPool` | 持有空闲节点及入池时间，负责 Put/Get、按超时和容量筛选以及交出节点。 |
| Core `PoolManager` 与 `RecycleFactory` | 池管理器是通用全局服务，负责登记、查找、调用池的 Release 及通用分帧调度。节点销毁和 Prefab 记账由资源层负责。工厂按类型复用托管对象，归还提交后由宿主在帧末清理并回池。 |

业务配对 `Spawn / Recycle` 和 `Load<T> / Release`，退出业务时取消未交付请求并归还已交付资源。旧 `IResourceService`、`ResourceScope` 仍供独立示例和对应测试使用。详细行为以源码和 [资源模块设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md) 为准，独立迁移及更早验证见 [模块迁移说明](../../Assets/LGameFramework/AddressableResources-Source/HANDOFF.md)。

## 后续对话需要保留的边界

- 被踢下线、回登录属于业务切换，资源服务继续运行。用户希望按业务范围清池，保留需要复用的启动预热和公共资源。具体怎样识别、保留和清理这几类资源，待用户继续确认。不要把切回登录接到全量 `Release()`。
- 应用整体退出时 `Release()` 直接提交清理。进程强杀由操作系统决定能执行多久，无需为它添加等待完成状态或无帧补救机制。应用退出时的全量清理和运行中的常规淘汰是不同路径。
- 策划 JSON 统一放 `Assets/Game/Config`。`ResourceQuality.json` 经工具生成 `ResConfig.cs`，低、中、高三档各缓存一份配置。 `GameQualitySettings` 提供全局读写入口，`AppMain` 启动时读取。现有运行中改档只更新设置值，资源配置在下次启动时生效。运行中重配和设置界面待后续要求。 [配置与生成说明](resource-config.md)

## 验证与历史记录

旧 `module-*.md` 对应旧 ResourceService；`review-89d1c81/` 和 `chat-diagrams/` 根目录两图为历史快照。关服顺序、失败重请、重开隔离、池入口和退订以现行设计及源码为准，旧评审中的原始现象仅描述当时版本。普通资源的逐次凭证、全局创建预算和职责拆分未定，不属于本次接口改动。

- 最近移植核对过四个相关程序集的独立 C# 编译。局部检查覆盖 `CheckSingleton()`、基类释放调用和实例复用。Unity 工程当时被现有 Editor 占用，未运行该版 EditMode。接手时按本轮改动选择局部验收。
- 旧配置接入阶段曾在隔离工程通过 22 项 EditMode、15 项 PlayMode。旧关闭简化阶段曾通过 1 项定向 EditMode、3 项定向 PlayMode。它们覆盖的是当时的实现，其中的跨帧关闭流程已被替换。这些结果不代表当前提交通过原生 Unity 验收。
- 旧两组计划、报告及完整命令可以在 Git 历史的 `5bd4b7c` 中查看，原路径为 `PLAN.md`、`RESULT.md` 和 `Docs/ResourceSystem/shutdown-cleanup/{PLAN,RESULT}.md`。历史报告中的临时验证工程为 `/tmp/project3d-addressables-playmode.NVzC34`。
- 当前仍需按实际改动安排 Unity 原生测试、真实 Bundle 或远程内容、目标平台 Player 及原生内存释放验证。旧 `ResourceServiceTests` 覆盖旧接口，游戏装配用例位于 [QualityResourceConfigTests.cs](../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs)。
