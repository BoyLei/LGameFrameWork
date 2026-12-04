# 资源管理设计：新窗口交接

## 当前接入

Project3D 已由 `AppMain` 装配 `ResourceManager`。业务通过 `AppMain.Instance.Resources` 访问；旧 `IResourceService` 保留给独立示例和对应测试。运行时使用条件、归还方式和关闭时序见 [模块设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)。

`UnityAppEntry` 跨场景保留。`AppMain`、`RecycleFactory`、`PoolManager` 和 `ResourceManager` 均继承 `ServiceModule<T>`。`AppMain` 依次启动后三个服务，`Update` 推进池和资源服务，`LateUpdate` 调度回收工厂。业务停用后，`AppMain.RequestStop` 按相反顺序关闭服务。收到 Unity 退出通知时走同一关闭入口。`OnDestroy` 只撤下该入口持有的应用实例。退回登录时资源服务继续运行。

Game 层通过 `GameQualitySettings` 保存全局品质，并在启动时从生成的 `ResConfig` 取得资源参数。策划源、跨平台生成命令和参数约束见 [全局品质与资源配置](resource-config.md)。

> 后续讨论请先核对当前接入、模块 DESIGN 和配置说明。以下保留接入前的交接记录，供追踪此前的决定和未解决事项。

## 接入前交接记录

更新于 2026-12-04。用于在新窗口继续讨论 Project3D 的资源管理设计。本文基于本次源码与配置阅读，以及用户本轮补充；本次只更新文档，没有修改运行时代码、编译工程或运行测试。

### 已确认的方向

**用户明确：目前讨论的 resManager，即导入模块的 `ResourceManager`，就是后续会使用的资源管理。** 后续讨论以它为目标实现，不再把选择旧 `IResourceService` 还是新 ResourceManager 作为未决方向。

但目标方向不等于已经完成接入：当前 `AppMain.Resources` 仍创建和公开旧 `IResourceService`。如何把新 ResourceManager 接入启动、业务访问与关闭流程，以及旧服务如何退出，仍需具体设计，不擅自增加适配层或立即删除旧代码。

### 工程与阅读入口

工程目录：`/Users/dl/unity/Project3D`。继续使用这份现有源码；当前目标是继续讨论资源设计，讨论不等于授权实现。

1. 根目录 [AGENTS.md](../../AGENTS.md)、[C# 规范](../Standards/CSharpStyle.md)、[工程规范](../Standards/ProjectConventions.md) 和 [资源目录规范](../Standards/ResourceStructure.md)。全局执行规则由 Agent 入口加载，此处不复制派工规则。
2. [AppMain.cs](../../Assets/Game/Runtime/Bootstrap/AppMain.cs) 与 [UnityAppEntry.cs](../../Assets/Game/Runtime/Bootstrap/UnityAppEntry.cs)，确认项目装配和帧末调度。
3. 目标模块 [HANDOFF.md](../../Assets/LGameFramework/AddressableResources-Source/HANDOFF.md) 与 [DESIGN.md](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)，核对内部契约。
4. [ResourceManager.cs](../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs)、[ResourceManager.Operations.cs](../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs)、[ResourceRuntime.cs](../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceRuntime.cs) 和 Core 的 [RecycleFactory.cs](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs)。

### 实际版本与工作区

- `ProjectSettings/ProjectVersion.txt`：Unity `2022.3.62f3c1`。
- manifest 与 packages-lock：Addressables `1.21.21`、Unity Test Framework `1.1.33`。
- 本次开始时 `git status --short` 无输出。新窗口须重新检查工作区，保留后续改动。
- 旧资料中的 Unity `2022.3.62f1`、模块原验证所用 Addressables `1.22.3` 不代表当前工程版本，不据此升级或降级。

### 代码现状：旧服务与目标模块同时存在

| 位置 | 当前实际状态 |
| --- | --- |
| `Assets/LGameFramework/Runtime/Resource` | 旧 `LGameFramework.Resource` 服务，Task、ResourceHandle、ResourceScope；当前 AppMain 仍装配这套实现。 |
| `Assets/LGameFramework/AddressableResources-Source/Runtime` | 后续使用的 Addressable Resources 0.3.0；独立程序集 `AddressableResources.Runtime`，ResourceManager 为 MonoBehaviour，提供回调式 Spawn、Load、预热与关闭接口。 |
| `Assets/LGameFramework/Runtime/Core` | 通用 ObjectPool、IObjectPool、RecycleFactory、IRecycle，供资源及其他模块共用。 |

`AppMain` 构造仍执行 `Resources = new ResourceService()`，公开类型为 `IResourceService`。没有创建、持有新 ResourceManager，也没有将其 `Shutdown / IsShutdownComplete` 协议接入退出流程。

`LGame.Game` 程序集当前只引用 `LGameFramework.Runtime`。目标模块引用 `LGameFramework.Runtime`、`Unity.Addressables` 和 `Unity.ResourceManager`。Core 已共用不等于两套资源 API 已统一，不能混用释放和关闭协议。

项目根规范目前仍要求业务通过 `IResourceService`。这与后续使用 ResourceManager 的新方向需要在具体接入任务中同步：明确业务访问方式、程序集引用、所有权与迁移范围，再更新受影响规则。不要把旧项目规范理解为用户否定了新方向，也不要在本次文档交接中擅自实施替换。

### 当前启动与帧末调度

```text
UnityAppEntry.Awake
  → AppMain.TryStart
  → 创建旧 ResourceService，设置 AppMain.Instance

UnityAppEntry.LateUpdate
  → AppMain.ProcessEndOfFrame(Debug.LogException)
  → RecycleFactory.Shared.ProcessPendingReleases

UnityAppEntry.OnDestroy
  → AppMain.Stop
  → Resources.Dispose
  → finally 清除 AppMain.Instance
```

- UnityAppEntry 是跨场景生命周期适配器，重复启动失败的入口销毁自身，不持有关闭责任。
- AppMain 是普通 C# 装配方。读取 Instance 不触发启动；旧资源服务按需初始化。
- 共享回收工厂没有独立自动启动器。这里的“帧末”实际是 LateUpdate 转发，不承诺其他组件的所有 LateUpdate 或 Destroy 回调均已结束。
- AppMain.Stop 当前没有额外清空共享工厂或等待新 ResourceManager 关闭。退出顺序和收尾策略仍待接入设计。

### Core 已实现的复用契约

- RecycleFactory.Shared 按具体类型管理 ObjectPool。Create 从池中借出或创建对象，设置 `IsInUse = true`。
- 工厂 Release 只提交归还：检查非空与在用标记，清除标记并排入待处理队列。调用方先解除持久状态和异步引用，提交后停止访问对象。
- ProcessPendingReleases 只处理调用开始时的队列数量，调用对象的 IRecycle.Release 清理，成功后才入池。清理期间新增提交留到下一轮。
- 清理异常通过宿主回调报告，失败对象不入池；异常报告回调不抛异常时，其他对象继续处理。宿主按契约传入非空回调，当前使用 Debug.LogException。
- ObjectPool 只管理空闲库存，后进先出，空池 Get 返回 null；Release 清空库存，不负责 Unity 对象销毁或资源引用计数。

### ResourceManager 设计中应保持的关键事实

- GameObjectPool 只管空闲库存，资源层统一追踪实例、Prefab 条目与状态。池 Count 是空闲条目数，容量按存活空闲库存判断。
- Prefab 引用随真实实例创建登记增加，确认 Unity 对象销毁后减少。借还、请求数量和仅提交 Destroy 不改变计数。轮转扫描覆盖 never-active、外部销毁及场景卸载。
- SpawnedInstance 是一次借出的凭证，归还后旧凭证失效。GameObject 借还不等于托管 InstanceRecord 归还回收工厂。
- 普通资源 Load / Release 配对。Owner 和 RequestHandle 仅保护未交付请求，已交付对象由业务负责；不把旧 ResourceScope API 套到新模块。
- 目标模块手动 Object.Instantiate，再由资源层销毁并确认，不调用 Addressables.ReleaseInstance。旧服务实例句柄的释放规则不能直接套用。
- 新模块关闭时先停业务、调用 Shutdown、保持组件运行直至 IsShutdownComplete，再销毁。AppMain 当前 Dispose 不等于已执行这套流程。
- 其他详细契约以模块 DESIGN 和实际实现核对；不要将历史提案或旧版本说明当成现状。

### 下一窗口的讨论入口

以下是衔接问题，不是本轮已授权的改造清单：

1. 以 ResourceManager 为后续资源入口，明确它由谁创建和持有，业务怎样获取，以及与 AppMain 的关系。
2. 明确组件 Update 与 AppMain 生命周期的职责边界，谁等待 Shutdown 完成，退出时如何保持必要的驱动。
3. 明确共享回收工厂的待归还对象在退出时由谁收尾。先确认现有问题，再决定是否增加关闭或清空机制。
4. 明确旧 IResourceService、ResourceScope、示例和测试的迁移范围；不先批量删除或建立未要求的兼容层。
5. 从用户接下来提出的资源问题开始，先定本轮行为、接口与验收范围，不顺带实现网络、热更新或场景管理服务。

### 验证记录的边界

- 模块 HANDOFF 已记录独立工程的 PlayMode 回归、Core 对象池 EditMode 验证等历史结果。本次未重跑，也未重新核验原始日志，不能当作本次或当前完整工程验收通过。
- 当前仓库的 `Assets/LGameFramework/Tests/EditMode/ResourceServiceTests.cs` 对应旧服务，不能据此认为新 ResourceManager 和当前启动链已覆盖。
- 当前完整工程编译、真实 Bundle 内容构建及加载、共享依赖、远程内容、原生内存释放和启动／关闭衔接，应按具体改动选择验证。
- 先跑修改部分直接相关的局部测试，必要时再扩大；同一验证工程和模式可合并执行。不为继续讨论预先跑全量或另建工程。

### 新窗口可直接使用的说明

> 请先阅读 `Docs/ResourceSystem/next-round.md`，再核对 AppMain、UnityAppEntry、Core 回收工厂及目标模块的 HANDOFF 和 DESIGN。我们已确认后续使用当前讨论的 ResourceManager（resManager），现在继续讨论资源管理设计，先明确本轮问题和生命周期边界，不直接改代码。AppMain 目前仍装配旧 IResourceService，新 ResourceManager 尚未完成业务接入；历史测试不是本轮验收。
