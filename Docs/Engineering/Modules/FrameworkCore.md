# framework-core：模块、对象回收、异常与池调度（legacy）

> 状态：`legacy`。基线：Mac checkout `08d90f7`；本轮只读核对当前源码、既有文档与测试文件，**未运行 Unity、EditMode/PlayMode、Player 或任何测试/检查命令，未渲染 Mermaid，也未修改其他文件**。
> 本文只补模块导航、Core 总体架构与真实签名、实际 API 生命周期/失败路径、扩展示例与测试缺口；实体/View 工厂的详细状态表和流程图复用既有文档，不复制。
> 规则入口：[MODULE_DELIVERY.md](../MODULE_DELIVERY.md)、[MODULE_TEMPLATE.md](../MODULE_TEMPLATE.md)。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `framework-core` |
| 状态 | `legacy`（有文档不代表已达到完整验收） |
| 负责人 | 待指定 |
| 基线 | Mac HEAD `08d90f7`，只读静态核对；测试未运行 |
| 职责 | 提供 `LGameFramework.Core` 的服务单例基类、统一异常上报出口、按具体类型复用纯 C# 对象的回收工厂与帧末驱动、业务工厂/对象基类、通用对象池与按预算调度的池管理器。不负责 Unity 对象销毁、Addressables/资源加载、实体/View 业务登记、会话编排、网络或热更新。 |
| 源码目录 | `Assets/LGameFramework/Runtime/Core/`：`Module.cs`、`ServiceModule.cs`、`ExceptionService.cs`、`RecycleFactory.cs`、`RecycleFrameDriver.cs`、`IRecycle.cs`、`Recyclable.cs`、`FactoryBase.cs`、`FactoryObject.cs`、`IFactory.cs`、`IFactoryObject.cs`、`PoolManager.cs`、`ObjectPool.cs`、`IObjectPool.cs`、`IIncrementalPool.cs`、`AssemblyInfo.cs`；程序集定义 `Assets/LGameFramework/Runtime/LGameFramework.Runtime.asmdef` |
| 程序集 | `LGameFramework.Runtime`（`rootNamespace: LGameFramework`；命名空间 `LGameFramework.Core`）；asmdef 引用 `Unity.Addressables`、`Unity.ResourceManager`，Core 源码未直接使用这两个包；不引用 `UnityEditor`。`AssemblyInfo.cs` 通过 `InternalsVisibleTo` 向 `LGameFramework.Tests.EditMode`、`LGame.Game.Tests.EditMode`、`LGame.Game.Tests.PlayMode` 开放 internal 成员。 |
| 配置/资源 | 无 JSON 配置、Prefab、场景、GUID 或 Addressables 条目；`RecycleFrameDriver` 是运行时由 `RecycleFactory.Init(Transform host)` 添加或复用的组件。 |
| 直接依赖 | 无模块直接依赖（`dependencies: []`）；外部依赖 `UnityEngine`、`System`。上游调用方见架构图。 |
| 现有文档 | [工厂生命周期](../../Entities/factory-lifecycle.md)：[创建和释放接口](../../Entities/factory-lifecycle.md#创建和释放接口)、[状态与时点](../../Entities/factory-lifecycle.md#状态与时点)、[释放链](../../Entities/factory-lifecycle.md#释放链)、[回调重入](../../Entities/factory-lifecycle.md#回调重入)、[错误边界](../../Entities/factory-lifecycle.md#错误边界)；[工厂类图](../../Entities/factory-diagrams/factory-diagrams.md#工厂类图)、[生命周期流程图](../../Entities/factory-diagrams/factory-diagrams.md#生命周期流程图)；[回收对象提交检查](../../Entities/recycle-lint.md)：[借用和业务状态写入限制](../../Entities/recycle-lint.md#借用和业务状态写入限制)、[检查边界](../../Entities/recycle-lint.md#检查边界)；[实体模块交接](../../Entities/README.md)：[运行时架构图](../../Entities/README.md#运行时架构图)、[帧末回收](../../Entities/README.md#帧末回收)、[所有权与不可误读的边界](../../Entities/README.md#所有权与不可误读的边界)；[启动模块](Bootstrap.md)：[实际类关系](Bootstrap.md#12-实际类关系)、[启动、每帧与关闭流程](Bootstrap.md#13-启动每帧与关闭流程)；[工程规范](../../Standards/ProjectConventions.md#unity-入口与项目级唯一服务)；[资源系统当前设计](../../ResourceSystem/current-design.md)、[AddressableResources DESIGN](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)；[Stars 设计参考](../../Stars/README.md#模块和单例服务)（参考/历史背景，不是当前契约）。 |
| 测试入口 | `MODULES.json` 的 `testPaths`：[ExceptionServiceTests.cs](../../../Assets/LGameFramework/Tests/EditMode/ExceptionServiceTests.cs)（4 个 EditMode `[Test]`）、[RecycleFrameDriverTests.cs](../../../Assets/Game/Tests/PlayMode/RecycleFrameDriverTests.cs)（1 个 PlayMode `[UnityTest]`）；均未在本轮运行。跨模块实际覆盖与缺口见 §4。 |

## 1. 设计（先图后文）

### 1.1 总体依赖与边界

```mermaid
flowchart LR
    subgraph Callers["上游调用方（其他模块）"]
        App["AppMain<br/>game-bootstrap"]
        Res["ResourceManager / ResourceRuntime<br/>framework-resource"]
        Game["EntityFactory / ViewFactory / Entity / EntityView / ViewObject<br/>game-entities、game-views"]
    end

    subgraph Core["framework-core · LGameFramework.Runtime · namespace LGameFramework.Core"]
        SM["Module / ServiceModule~T~"]
        EX["ExceptionService"]
        RF["RecycleFactory"]
        FD["RecycleFrameDriver<br/>internal MonoBehaviour"]
        FB["FactoryBase~TObject~ / IFactory~TObject~ / FactoryObject"]
        RC["IRecycle / Recyclable / IFactoryObject"]
        PM["PoolManager"]
        OP["ObjectPool~T~ / IObjectPool / IIncrementalPool"]
    end

    App -->|"Init / Release"| EX
    App -->|"Init(host) / Release"| RF
    App -->|"Init / Tick / Release"| PM
    Res -->|"RegisterPool / ReleaseAndUnregisterPools"| PM
    Res -->|"Create / Recycle 托管对象"| RF
    Res -->|"Report"| EX
    Game -->|"继承"| FB
    Game -->|"继承"| RC
    FB -->|"Borrow / Recycle(FactoryObject) / Quarantine"| RF
    RF -->|"Init(host) 绑定；LateUpdate 驱动"| FD
    RF -->|"OnRecycle 抛错时 Report"| EX
    RF -->|"按具体 Type 保存 ObjectPool~IRecycle~"| OP
    PM -->|"登记 / 查找 / 调度"| OP
    SM -.->|"ServiceModule 基类"| EX
    SM -.->|"ServiceModule 基类"| RF
    SM -.->|"ServiceModule 基类"| PM
```

- 输入：宿主/调用方显式调用 `Init`、提交回收对象或提交池清理请求；输出：进程内共享服务实例、异常上报出口、可复借的对象池库存与回收/清理状态。Core 不持有业务索引，也不接管 Unity 资源所有权。
- **当前实际接线（静态核对）**：`AppMain` 依次 `ExceptionService.Init()` → `RecycleFactory.Init(host)` → `PoolManager.Init(...)`，由 `UnityAppEntry.Update` 调用 `AppMain.Tick()`，再由 `AppMain.Tick()` 调 `pools.Tick()`，关闭时逆序释放（详见 [Bootstrap 启动、每帧与关闭流程](Bootstrap.md#13-启动每帧与关闭流程)）。`ResourceManager` 通过 `PoolManager.Instance` 登记 `GameObjectPool`（只实现 `IObjectPool`）并在释放时调用 `ReleaseAndUnregisterPools`；`ResourceRuntime` 用 `RecycleFactory.Create<PrefabRecord>()`/`Recycle(prefab)` 复用 Prefab 记录。
- **边界与未接入事实**：当前 `Assets` 生产源码未发现 `IIncrementalPool` 实现，也未发现对 `PoolManager.ReleaseExpiredPools*`、`CancelExpiredCleanup`、`ReleasePool(string)` 的调用；`Find<T>` 目前只见于测试。`ResourceManager` 的实例清理由自己的 `DestroyBudget`/`Tick` 轮转处理，不经过 `PoolManager` 的增量调度路径（见 [资源系统当前设计](../../ResourceSystem/current-design.md)、[DESIGN §5](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#5-缓存池与预算)）。Core 不销毁 GameObject/Prefab/资源，也不实现全局日志钩子、线程调度或后台队列。

### 1.2 实际类关系（真实签名）

```mermaid
classDiagram
    class IRecycle {
        <<interface>>
        +bool IsInUse
        +OnRecycle() void
    }
    class Recyclable {
        <<abstract>>
        +bool IsInUse
        #OnRecycle() void
    }
    class IFactoryObject {
        <<interface>>
        +bool IsEnded
    }
    class FactoryObject {
        <<abstract>>
        +bool IsEnded
        #ReleaseInFactory() void
        #OnRecycle() void
    }
    class FactoryBase~TObject~ {
        <<abstract>>
        #RecycleFactory Pool
        #FactoryBase(RecycleFactory recycleFactory)
        #Borrow() T
        #ReleaseObject(TObject item) void
    }
    class IFactory~TObject~ {
        <<interface>>
        +Create() T
        +Release(TObject item) bool
    }
    class RecycleFactory {
        -Dictionary availableByType
        -Queue pendingRecycles
        -Queue failedReleases
        -RecycleFrameDriver frameDriver
        +Init() RecycleFactory$
        +Init(Transform host) RecycleFactory$
        +Release() void
        +Create() T
        +Recycle(Recyclable item) void
        ~Borrow() T
        ~Recycle(FactoryObject item) void
        ~Quarantine(FactoryObject failed) void
        ~ProcessPendingRecycles() void
    }
    class RecycleFrameDriver {
        <<internal MonoBehaviour>>
        -RecycleFactory factory
        ~Bind(RecycleFactory owner) void
        -LateUpdate() void
    }

    IRecycle <|.. Recyclable
    Recyclable <|-- FactoryObject
    IRecycle <|-- IFactoryObject
    IFactoryObject <|.. FactoryObject
    FactoryBase~TObject~ ..> FactoryObject : TObject 约束
    FactoryBase~TObject~ --> RecycleFactory : Pool
    IFactory~TObject~ ..> IFactoryObject : TObject 约束
    RecycleFactory --> RecycleFrameDriver : frameDriver
    RecycleFrameDriver ..> RecycleFactory : LateUpdate 调 ProcessPendingRecycles
    RecycleFactory ..> Recyclable : 借出 / 提交 / 入池
    RecycleFactory ..> FactoryObject : 内部 Recycle / Quarantine
```

```mermaid
classDiagram
    class Module {
        <<abstract>>
        +Release() void
    }
    class ServiceModule~T~ {
        <<abstract>>
        -T instance$
        +T Instance$
        +Release() void
        #CheckSingleton() void
    }
    class ExceptionService {
        -Action destination
        -bool isReporting
        +ExceptionService Init(Action~Exception~ destination = null)$
        +Report(Exception exception) void
        +Release() void
    }
    class PoolManager {
        -int cleanupBudget
        -Dictionary pools
        -LinkedList poolsPendingRelease
        -Queue activeCleanup
        -Dictionary pendingCleanup
        +PoolManager Init(int cleanupBudget)$
        +RegisterPool(IObjectPool pool) void
        +Find() IObjectPool~T~
        +ReleasePool(string key) void
        +ReleaseAndUnregisterPools(IEnumerable~IObjectPool~ selectedPools) void
        +ReleaseExpiredPools(IEnumerable~IIncrementalPool~ selectedPools, double cutoff) void
        +ReleaseExpiredPoolsImmediately(IEnumerable~IIncrementalPool~ selectedPools, double cutoff) void
        +CancelExpiredCleanup(IEnumerable~IIncrementalPool~ selectedPools) void
        +Tick() void
        +Release() void
    }
    class IObjectPool {
        <<interface>>
        +string Key
        +int Count
        +Release() void
    }
    class IObjectPool~T~ {
        <<interface>>
        +Put(T item) void
        +Get() T
    }
    class IIncrementalPool {
        <<interface>>
        +bool HasPendingReleases
        +ProcessPendingRelease() void
        +TryReleaseOldest(double cutoff) bool
    }
    class ObjectPool~T~ {
        -Stack items
        +ObjectPool(string key = null)
        +string Key
        +int Count
        +Release() void
        +Put(T item) void
        +Get() T
    }

    class RecycleFactory {
        <<sealed>>
    }
    Module <|-- ServiceModule~T~
    ServiceModule~T~ <|-- ExceptionService
    ServiceModule~T~ <|-- PoolManager
    ServiceModule~T~ <|-- RecycleFactory
    IObjectPool <|-- IObjectPool~T~
    IObjectPool <|-- IIncrementalPool
    IObjectPool~T~ <|.. ObjectPool~T~
    PoolManager o-- "0..*" IObjectPool : pools
    PoolManager ..> IIncrementalPool : 按预算调度
```

图注（与源码一致的精确化，避免 Mermaid 泛型限制）：

- 两图中的 `RecycleFactory`（继承关系见第二张图）、`ExceptionService`、`PoolManager` 都继承 `ServiceModule<自身>`；`AppMain`、`ResourceManager` 也继承该基类。
- 方法泛型：`RecycleFactory.Create<T>() where T : Recyclable, new()`、`~Borrow<T>() where T : Recyclable, new()`；`FactoryBase.Borrow<T>() where T : TObject, new()`；`IFactory<TObject>.Create<T>() where T : TObject, new()`；`PoolManager.Find<T>(string key) where T : class`。`IFactory<TObject>` 当前只有 `ViewFactory` 实现。
- 成员可见性：`IRecycle.IsInUse` 只有 getter；`Recyclable.IsInUse` 是 `public bool IsInUse { get; internal set; }`；`IFactoryObject.IsEnded` 只有 getter；`FactoryObject.IsEnded` 是 `public bool IsEnded { get; internal set; }`；`FactoryObject.ReleaseInFactory` 为 `protected internal abstract`；`FactoryObject.OnRecycle` 为 `protected sealed override`；`Recyclable` 显式实现 `IRecycle.OnRecycle()` 并转调 `protected abstract void OnRecycle()`。
- 私有字段实际类型：`RecycleFactory` 为 `Dictionary<Type, ObjectPool<IRecycle>> availableByType`、`Queue<IRecycle> pendingRecycles`、`Queue<FactoryObject> failedReleases`、`RecycleFrameDriver frameDriver`；`PoolManager` 为 `int cleanupBudget`、`Dictionary<string, IObjectPool> pools`（`StringComparer.Ordinal`）、`LinkedList<IIncrementalPool> poolsPendingRelease`、`Queue<(IIncrementalPool Pool, double Cutoff)> activeCleanup`、`Dictionary<IIncrementalPool, double> pendingCleanup`；`ExceptionService` 为 `Action<Exception> destination`、`bool isReporting`；`ServiceModule<T>` 为 `static T instance`；`ObjectPool<T>` 为 `Stack<T> items`。
- `RecycleFrameDriver` 实际带 `[DisallowMultipleComponent]` 和 `[DefaultExecutionOrder(10000)]`。

### 1.3 关键流程与失败路径（Core 补充）

实体/View 工厂的创建、退役、凭证处理与帧末回收完整流程见 [生命周期流程图](../../Entities/factory-diagrams/factory-diagrams.md#生命周期流程图)，状态/失败分支见 [状态与时点](../../Entities/factory-lifecycle.md#状态与时点)、[错误边界](../../Entities/factory-lifecycle.md#错误边界)；这里不重复，只补 Core 自有服务边界。

```mermaid
flowchart TD
    I1["RecycleFactory.Init()"] --> R1["返回 Instance；不绑定帧驱动"]
    I2["RecycleFactory.Init(host)"] --> Q1{"host == null?"}
    Q1 -->|是| E1["抛出 ArgumentNullException"]
    Q1 -->|否| Q2{"已有 frameDriver 且<br/>transform != host?"}
    Q2 -->|是| E2["抛出 InvalidOperationException"]
    Q2 -->|否| B1["TryGetComponent 或 AddComponent<br/>RecycleFrameDriver；Bind(factory)；enabled = true"]
    B1 --> F1["LateUpdate（DefaultExecutionOrder 10000）<br/>调用 ProcessPendingRecycles()"]
    F1 --> P1["按本轮开始时 count 逐个 Dequeue → RecycleItem"]
    P1 --> C1{"IRecycle.OnRecycle()"}
    C1 -->|成功| P2["按 item.GetType() Put 到对应 ObjectPool"]
    C1 -->|抛异常| E3["ExceptionService.Instance.Report；对象丢弃，不入池"]
    P1 --> N1["本轮结束 failedReleases.Clear()"]
    P1 --> N2["回调内新提交的普通对象<br/>留到下一轮（未处理）"]
    R2["RecycleFactory.Release()"] --> U1["Bind(null) → enabled = false；frameDriver = null"]
    U1 --> U2["ProcessPendingRecycles() 处理当前队列"]
    U2 --> U3["finally：清空 pendingRecycles、failedReleases、availableByType"]
    U3 --> L1["关闭期间回调新提交的对象也会被 finally 清空而不执行 OnRecycle。"]
```

```mermaid
flowchart TD
    R["ExceptionService.Report(exception)"] --> C{"destination == null<br/>或 isReporting<br/>或 exception == null?"}
    C -->|是| I["直接返回；不缓存、不转发"]
    C -->|否| S["isReporting = true"]
    S --> D["调用 destination(exception)"]
    D -->|正常返回| F["finally：isReporting = false"]
    D -->|destination 抛异常| T["System.Diagnostics.Trace.TraceError(...)<br/>不重抛、不再调用 destination"]
    T --> F
    Re["回调内再次调用 Report"] --> C
```

```mermaid
flowchart TD
    R1["RegisterPool(pool)"] --> D1{"pool.Key 已登记?"}
    D1 -->|是| E1["Dictionary.Add 抛 ArgumentException"]
    D1 -->|否| S1["登记到 pools"]
    S1 --> T1["PoolManager.Tick()（由 UnityAppEntry.Update → AppMain.Tick 驱动）"]
    T1 --> B1["budget = cleanupBudget"]
    B1 --> L1["显式待释放阶段：从 poolsPendingRelease 取头节点<br/>ProcessPendingRelease()；仍有待释放则移回队尾；每次消耗 1 budget"]
    L1 --> L2["StartNextCleanupBatch()：仅当 activeCleanup 为空<br/>把 pendingCleanup 中 Count != 0 的池装入 activeCleanup 并清空 pendingCleanup"]
    L2 --> L3["过期/超预算阶段：budget > 0 且 activeCleanup 非空时出队<br/>TryReleaseOldest(cutoff)；成功且 Count != 0 则重新入队；每次消耗 1 budget"]
    I1["ReleaseExpiredPoolsImmediately(selected, cutoff)"] --> I2["CancelExpiredCleanup(selected)<br/>对每个登记且引用相同的池同步清空显式待释放<br/>并循环 TryReleaseOldest(cutoff) 直到 false"]
    X1["PoolManager.Release()"] --> X2["遍历 pools.Values：pool.Release()<br/>对增量池 CompletePendingReleases() 清空待释放"]
    X2 -->|任一池抛异常| X3["异常向上传播，余下池不再释放<br/>finally 仍清空全部登记表与队列"]
    X2 --> X4["finally：清空 pools、poolsPendingRelease、activeCleanup、pendingCleanup"]
```

流程补充：`ProcessPendingRecycles` 与 `PoolManager.Tick` 都无锁、按主线程调用使用；`RecycleFactory.Release()` 的 finally 会清掉关闭期间新增的待回收对象；`PoolManager.Release()` 对池没有逐项 try/catch，失败时不会继续释放余下已登记池。上述为当前源码行为，不是已批准的修复项。

### 1.4 结构说明

- **当前真实实现**：Core 是 `LGameFramework.Runtime` 中的纯 C# 基础层，唯一 MonoBehaviour 是仅供内部帧驱动的 `RecycleFrameDriver`。对象所有权按“借出方/业务工厂 → `RecycleFactory` 待回收队列 → 帧末回调后入空闲池”管理；Unity 资产与实例销毁不在 Core。业务层和资源层只通过公开 API 或派生基类访问，内部 `Borrow`/`Recycle(FactoryObject)`/`Quarantine`/`ProcessPendingRecycles` 仅供同程序集（`LGameFramework.Runtime`，含同在其中的 `Runtime/Resource/` 源码）与友元测试程序集使用。
- **实际调用方**：`AppMain` 拥有服务启停与逐帧调度；`ResourceManager`/`ResourceRuntime` 使用 `PoolManager` 登记与 `RecycleFactory` 复用 Prefab 记录；`EntityFactory`/`ViewFactory` 继承 `FactoryBase`，`Entity`/`EntityView`/`ViewObject` 继承 `FactoryObject`（详见 [工厂生命周期](../../Entities/factory-lifecycle.md) 与 [实体模块交接](../../Entities/README.md#运行时架构图)）。
- **文档状态区分**：`Docs/Stars/README.md` 描述的是 Stars 源码参考及 Project3D 早期对照（其中“业务释放与入池”的 `OnRecycle` 职责标注为待确认，属于历史/参考，不是当前状态）；当前行为以本页表和 [recycle-lint](../../Entities/recycle-lint.md) 所载源码契约为准。`ProjectConventions` 中 Loading/热更新更新模块等属于尚未实现的工程规划，不在 Core 源码中。`IIncrementalPool` 是已实现的公共 API，但当前没有生产实现/生产调用，不等同于已接入的调度路径。

## 2. 接口契约（当前真实实现）

### 2.1 服务基类 `Module` / `ServiceModule<T>`

| 入口 | 当前真实行为、生命周期与失败边界 |
| --- | --- |
| `Module.Release()` | `public virtual void Release()`，仅向 Unity 日志输出 `"{GetType().Name}: Release"`；无内置资源清理；由子类覆写。 |
| `ServiceModule<T>.Instance` | `public static T Instance`；首次访问且 `instance == null` 时执行 `new T()` 并保存；释放后实例不置空，后续 `Init()`/`Instance` 复用同一实例。无锁，非线程安全；构造抛异常时不赋值，下次访问会重试。 |
| `ServiceModule<T>.CheckSingleton()` | `protected`；每次调用先写 Unity 日志（当前时间 `HH:mm:ss` + 类型名 + `模块启动`），再在 `instance == null` 时抛出 `Exception("ServiceModule<...> 无法直接实例化，因为它是一个单例!")`。当前 `Assets` 源码无调用方；由于 `Instance` 在 `new T()` 返回后才赋值，首次构造过程中调用它会看到 null 并抛出。 |
| `ServiceModule<T>.Release()` | 覆写 `Module.Release()` 并调用 `base.Release()`（只记录日志）；不清理派生类状态、不置空实例。实际清理由 `ExceptionService`/`RecycleFactory`/`PoolManager` 等子类覆写，宿主在使用前 `Init`、再次初始化前先 `Release`（见 [工程规范](../../Standards/ProjectConventions.md#unity-入口与项目级唯一服务)）。 |
| 构造约束 | `ServiceModule<T>` 只约束 `where T : ServiceModule<T>, new()`；现有 Core 服务未声明私有构造，`new RecycleFactory()` 在 `ViewFactoryTests`/`QualityResourceConfigTests` 中实际可用。生产装配应走 `Instance`/`Init`，单例约束不是编译期强制。 |

### 2.2 回收对象与业务工厂

详细状态表、释放链与错误边界见 [factory-lifecycle.md](../../Entities/factory-lifecycle.md#状态与时点)；此处只列 Core 精确签名和源码中的补充边界。

| 类型/成员 | 实际行为与失败边界 |
| --- | --- |
| `IRecycle` | `bool IsInUse { get; }`、`void OnRecycle()`。工厂写借用状态；`OnRecycle` 是入池前被动清理回调，通常在帧尾或关闭时由工厂调用；接口不提供立即结束入口。 |
| `Recyclable` | `public abstract class Recyclable : IRecycle`；唯一一份 `public bool IsInUse { get; internal set; }`（默认 false）；显式实现 `IRecycle.OnRecycle()` 并调用 `protected abstract void OnRecycle()`。`RecycleFactory.Create` 置 true，`Recycle`/`Submit` 置 false。 |
| `IFactoryObject` | `public interface IFactoryObject : IRecycle`，新增只读 `bool IsEnded { get; }`；与 `IsInUse` 独立。 |
| `FactoryObject` | 继承 `Recyclable` 并实现 `IFactoryObject`；`public bool IsEnded { get; internal set; }`；`protected internal abstract void ReleaseInFactory()`；`protected sealed override void OnRecycle()` 在 `!IsEnded` 时抛 `InvalidOperationException("业务对象尚未结束，不能回收。")`，否则不做业务清理（业务清理在 `ReleaseInFactory` 中完成）。 |
| `IFactory<TObject>` | `T Create<T>() where T : TObject, new();`、`bool Release(TObject item);`；只约定无参数创建和释放。具体工厂负责归属核实与活动登记；Core 不提供普通业务工厂实现。 |
| `FactoryBase<TObject>` | `protected RecycleFactory Pool { get; }`；构造接收 `RecycleFactory`，为 null 抛 `ArgumentNullException`。`protected T Borrow<T>() where T : TObject, new()` 调 `Pool.Borrow<T>()`（置 `IsInUse = true`）并置 `IsEnded = false`。`protected void ReleaseObject(TObject item)` 先置 `IsEnded = true`，调用 `item.ReleaseInFactory()`；失败时 `Pool.Quarantine(item)` 并 `throw;` 保留原异常；成功时 `Pool.Recycle(item)` 进入正常待回收队列。对 null/外厂对象/未登记处理由具体工厂负责；提交失败不转为隔离（见 [错误边界](../../Entities/factory-lifecycle.md#错误边界)）。 |
| `RecycleFactory.Init()` | 返回 `Instance`，不创建或绑定 `RecycleFrameDriver`；仅适合无帧驱动的场景（测试中由友元直接调用 `ProcessPendingRecycles`）。 |
| `RecycleFactory.Init(Transform host)` | `host == null` 抛 `ArgumentNullException`；已有 `frameDriver` 且其 `transform != host` 抛 `InvalidOperationException("The recycle factory already has a frame driver.")`；同一宿主复用已有组件或 `AddComponent<RecycleFrameDriver>()`，`driver.Bind(factory)` 将驱动设为启用；返回 `Instance`。 |
| `RecycleFactory.Create<T>()` | `where T : Recyclable, new()`；若 `typeof(FactoryObject).IsAssignableFrom(typeof(T))` 抛 `InvalidOperationException("Use the owning factory to create a business object.")`；否则从 `ObjectPool<IRecycle>` 取空闲对象（LIFO，空则 `new T()`），置 `IsInUse = true`。无构造参数。 |
| `RecycleFactory.Recycle(Recyclable item)` | `item is FactoryObject` 抛 `InvalidOperationException("Use the owning factory to release a business object.")`；`Submit` 对 null 抛 `ArgumentNullException`，对 `!IsInUse` 抛 `InvalidOperationException("The object is not in use.")`；成功则立即置 `IsInUse = false` 并入 `pendingRecycles`。公开入口不接受业务工厂对象。 |
| internal `RecycleFactory.Borrow<T>()` / `Recycle(FactoryObject)` / `Quarantine(FactoryObject)` / `ProcessPendingRecycles()` | 仅供同程序集与友元测试使用：`Borrow` 是 `FactoryBase` 的借出入口；`Recycle(FactoryObject)` 跳过公开入口的 FactoryObject 拒绝检查后走 `Submit`；`Quarantine` 置 `IsInUse = false` 并入 `failedReleases`，不调用 `OnRecycle`、不重试、不入库存，不校验空值；`ProcessPendingRecycles` 按进入时的 count 逐个处理本轮正常项，`OnRecycle` 失败经 `ExceptionService.Instance.Report` 上报后丢弃（不入池），本轮结束清空 `failedReleases`；本轮回调中新提交的正常项留到下一轮。 |
| `RecycleFactory.Release()` | 若已绑定，先 `Bind(null)` 停用 `RecycleFrameDriver` 并清空字段；执行 `ProcessPendingRecycles()`；`finally` 清空 `pendingRecycles`、`failedReleases`、`availableByType`。组件本身不从 GameObject 移除，之后 `Init(host)` 可重新绑定同一实例/组件。关闭处理期间由 `OnRecycle` 回调新提交的正常项会被 finally 清空而不执行 `OnRecycle`。 |
| `RecycleFrameDriver` | `internal sealed class : MonoBehaviour`，`[DisallowMultipleComponent]`、`[DefaultExecutionOrder(10000)]`；`Bind(owner)` 保存工厂并 `enabled = owner != null`；`LateUpdate()` 调用 `factory?.ProcessPendingRecycles()`。由 `RecycleFactory.Init(host)` 添加/复用，业务程序集不能直接调用内部方法。 |

业务对象的完整时点表、Quarantine 与实体/View 的关系见 [状态与时点](../../Entities/factory-lifecycle.md#状态与时点)；`IsInUse`/`IsEnded` 写入权限和静态检查约束见 [借用和业务状态写入限制](../../Entities/recycle-lint.md#借用和业务状态写入限制)。

### 2.3 异常服务 `ExceptionService`

| 入口 | 当前真实行为、生命周期与失败边界 |
| --- | --- |
| `ExceptionService.Init(Action<Exception> destination = null)` | 取得 `Instance` 并设置 `destination = destination ?? Debug.LogException`，返回同一实例；重复调用直接覆盖上一个出口，源码未要求先 `Release`。默认出口即 Unity 日志（`Debug.LogException`）。 |
| `Report(Exception exception)` | 若 `destination == null`（未启动/关闭后）、`isReporting == true` 或 `exception == null`，立即返回；不排队、不缓存。否则置 `isReporting = true`，调用 `destination(exception)`；若出口抛异常，捕获后通过 `System.Diagnostics.Trace.TraceError("异常上报失败：{0}；原异常：{1}", reportError, exception)` 记录，**不重抛、不再调用 destination**；`finally` 复位 `isReporting = false`。回调内重入 `Report` 会被忽略；本次回调结束后后续 `Report` 仍正常转发（即使发生过出口异常）。不决定业务是否继续或重抛，不订阅 `Application.logMessageReceived`，无远程 SDK。 |
| `Release()` | 仅将 `destination` 置 null（幂等）；不销毁实例、不重置其他状态；关闭后 `Report` 静默返回；下次 `Init` 复用同一实例并采用新出口，不会调用旧出口。 |

当前宿主顺序为 `AppMain` 最先 `Init`、最后 `Release`；`ExceptionService.Instance.Report` 被 `RecycleFactory` 及资源/实体/View 模块用于次级错误或清理失败上报（见 [启动流程](Bootstrap.md#13-启动每帧与关闭流程) 与 [错误边界](../../Entities/factory-lifecycle.md#错误边界)）。`ExceptionService` 仅限 Unity 主线程，无锁。

### 2.4 对象池与池管理器

| 类型/成员 | 当前真实行为、生命周期与失败边界 |
| --- | --- |
| `IObjectPool` / `IObjectPool<T>` / `IIncrementalPool` | 非泛型接口：`string Key`、`int Count`、`void Release()`；泛型接口继承非泛型并增加 `void Put(T item)`、`T Get()`；`IIncrementalPool : IObjectPool` 增加 `bool HasPendingReleases`、`void ProcessPendingRelease()`、`bool TryReleaseOldest(double cutoff)`。 |
| `ObjectPool<T>` | `sealed`，LIFO `Stack<T>`；`ObjectPool(string key = null)`：显式空白键抛 `ArgumentException("Pool key cannot be blank.")`，null 键自动生成 `Guid.NewGuid().ToString("N")`；`Count` 为栈内数量；`Release()` 只清空库存；`Put(null)` 抛 `ArgumentNullException`；`Get()` 空池返回 null；不负责销毁对象、不防重复归还、不保证线程安全。`RecycleFactory` 内部按类型使用它，资源模块的 `Request` 复用也使用它。 |
| `PoolManager.Init(int cleanupBudget)` | `cleanupBudget < 1` 抛 `ArgumentOutOfRangeException`；取得 `Instance` 并设置 `cleanupBudget` 后返回；重复调用只覆盖预算，不清空已登记池。无自动帧驱动，需宿主调用 `Tick()`。 |
| `PoolManager.RegisterPool(IObjectPool pool)` | 用 `StringComparer.Ordinal` 的 `Dictionary.Add(pool.Key, pool)` 登记；key 重复抛 `ArgumentException`；未显式校验 `pool == null`（解引用时会产生空引用异常）。 |
| `PoolManager.Find<T>(string key) where T : class` | 找到 key 后按 `IObjectPool<T>` 转型，缺失或类型不匹配返回 null。因此只实现非泛型 `IObjectPool` 的 `GameObjectPool` 不会被 `Find<GameObject>` 暴露；当前生产源码未见调用。 |
| `PoolManager.ReleasePool(string key)` | 若存在对应 key，调用该池 `Release()`；若为 `IIncrementalPool` 且 `HasPendingReleases` 且尚未在 `poolsPendingRelease` 中，则加入队尾等待 `Tick` 处理；不注销登记、不清除已排期的过期清理。当前生产源码未见调用。 |
| `PoolManager.ReleaseAndUnregisterPools(IEnumerable<IObjectPool> selectedPools)` | 对输入中每个池，仅当 `pools` 中同 key 的登记引用与输入引用相同（`ReferenceEquals`）时移除登记、调用 `pool.Release()`；若为增量池，加入本次集合并 `CompletePendingReleases`（从待释放链表移除并循环 `ProcessPendingRelease()` 直到 `HasPendingReleases` 为 false）；最后仅取消本次增量池集合的过期清理计划。没有逐池 try/catch，异常会中止本次处理并跳过后续步骤。 |
| `PoolManager.ReleaseExpiredPools(IEnumerable<IIncrementalPool> selectedPools, double cutoff)` | 对每个已登记且引用相同的选中池写入 `pendingCleanup[pool] = cutoff`（同一池后写覆盖）；随后 `StartNextCleanupBatch()`：若 `activeCleanup` 非空则先返回（新请求等待），否则把 `pendingCleanup` 中 `Count != 0` 的池按当前 cutoff 装入 `activeCleanup` 并清空 `pendingCleanup`。只排期，不立即释放、不消耗本轮预算。当前生产源码未见调用。 |
| `PoolManager.ReleaseExpiredPoolsImmediately(IEnumerable<IIncrementalPool> selectedPools, double cutoff)` | 先 `CancelExpiredCleanup(selected)`，再对每个已登记且引用相同的池执行 `CompletePendingReleases`（同步清空显式待释放）、然后 `while (pool.TryReleaseOldest(cutoff)) {}` 同步清空符合截止时间的过期项；不占预算。无逐池异常捕获。 |
| `PoolManager.CancelExpiredCleanup(IEnumerable<IIncrementalPool> selectedPools)` | 从 `pendingCleanup` 移除选中池，并重建 `activeCleanup` 队列剔除选中池；不处理 `poolsPendingRelease`（显式待释放仍会处理），不调用池 `Release`，不改登记表。 |
| `PoolManager.Tick()` | 本地 `budget = cleanupBudget`。第一阶段（显式待释放优先）：`budget > 0` 且 `poolsPendingRelease` 非空时取头节点，调用 `ProcessPendingRelease()`；若仍 `HasPendingReleases` 则放回队尾；每步消耗 1 budget。随后调用 `StartNextCleanupBatch()`；第二阶段：`budget > 0` 且 `activeCleanup` 非空时出队 `(pool, cutoff)`，调用 `TryReleaseOldest(cutoff)`，返回 true 且 `Count != 0` 时重新入队；每步消耗 1 budget。批次开始后新排期的池要等 `activeCleanup` 清空后的下一次 `Tick` 才启动。当前生产接线中由 `UnityAppEntry.Update` → `AppMain.Tick` 每帧调用，但生产未注册 `IIncrementalPool`，实际调度队列为空；资源池清理走 `ResourceManager` 自己的 `DestroyBudget`。 |
| `PoolManager.Release()` | `try` 遍历 `pools.Values`：调用 `pool.Release()`；对 `IIncrementalPool` 调用 `CompletePendingReleases` 直到无待释放。`finally` 清空 `pools`、`poolsPendingRelease`、`activeCleanup`、`pendingCleanup`。单个池 `Release` 抛异常会直接传播并中止余下池的释放，`finally` 仍清空全部登记表/队列；未释放的池不会被重试。 |

## 3. 扩展方式（示例：新增一个 `IIncrementalPool` 实现并接入池调度）

> 以下为操作示例，**当前源码不存在该实现，也不建议据此直接改动 `ResourceManager` 的现有清理路径**；任何实际接入需另行确认模块归属与资源所有权。

1. **真实文件与归属**：在拥有该池的模块新增一个纯 C# 类（例如 `Assets/Game/Runtime/Features/<Feature>/MyIncrementalPool.cs` 或资源模块内部文件），实现 `LGameFramework.Core.IIncrementalPool`：`Key`（在同 `PoolManager` 内唯一且稳定）、`Count`（空闲库存数）、`Release()`（清空库存）、`HasPendingReleases`、`ProcessPendingRelease()`（只执行一步）、`TryReleaseOldest(double cutoff)`（按自身截止时间判断，成功一步返回 true）。对象创建/销毁和业务状态由该池所有者负责；`PoolManager` 只调度，不负责循环创建或销毁对象。新增 `.cs` 需由 Unity 生成 `.meta`，不手改 GUID；纯 C# 类型不需要 Prefab/Addressables/场景资源。
2. **依赖与接线**：实现方程序集引用 `LGameFramework.Runtime` 并使用 `LGameFramework.Core`。由宿主（现有 `AppMain` 已负责 `PoolManager.Init/Tick/Release`）在 `Init` 后、首次 `Tick` 前调用 `PoolManager.Instance.RegisterPool(pool)`；主动触发使用 `ReleaseExpiredPools(new[] { pool }, cutoff)`、`ReleaseExpiredPoolsImmediately(...)`、`CancelExpiredCleanup(...)`；移除登记用 `ReleaseAndUnregisterPools(new IObjectPool[] { pool })` 或随服务 `Release()`。若在非 `AppMain` 测试宿主中使用，必须自行按 `Init` → 每帧 `Tick` → `Release` 驱动，并确保只在 Unity 主线程调用。不要把该池同时接入新的帧驱动或另建单例，避免与 `RecycleFrameDriver`/`AppMain` 冲突。
3. **验收（最小真实调用链）**：在拥有模块的 EditMode 测试中直接通过真实 `PoolManager` 公开入口验证：`Init(2)` → `RegisterPool(pool)` → `ReleaseExpiredPools(new[]{pool}, cutoff)` 后在调用当前帧的 `Tick()` 验证受预算限制的清理步数、`TryReleaseOldest` 返回 false 后不再重排、`Count == 0` 的池不进入 active 批次、`ReleaseExpiredPoolsImmediately` 同步清空、`CancelExpiredCleanup` 停止未开始/进行中的选中池、`ReleaseAndUnregisterPools` 只处理引用相同的已登记池且未登记同 key 替换池不受影响、重复 key 抛 `ArgumentException`；另覆盖池抛异常时 `Tick`/`Release` 的传播和大批次未完成时新请求等待下一批。若池操作 Unity 对象，改用真实 PlayMode 入口验证主线程与组件生命周期。完成新增测试后需把测试路径登记到所属模块的 `MODULES.json`（本轮未修改索引）。
4. **普通对象扩展（非增量池）**：若只是新增可复用纯 C# 对象，继承 `Recyclable` 并实现 `protected override void OnRecycle()`，由 `RecycleFactory` 的公开 `Create<T>()`/`Recycle(Recyclable)` 借还（`Recycle` 前先移除业务引用）；若要使用 `FactoryBase`/`FactoryObject` 的业务生命周期，由具体业务工厂管理并只经该工厂释放，不直接调用 `IRecycle.OnRecycle()` 或绕过工厂提交。

## 4. 测试与证据

### 4.1 `MODULES.json` 归属测试（均未在本轮运行）

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| 异常默认出口、释放重启、回调重入、出口抛错 | [ExceptionServiceTests.cs](../../../Assets/LGameFramework/Tests/EditMode/ExceptionServiceTests.cs)：`DefaultDestinationLogsOnce`、`ReleaseDetachesDestinationAndRestartUsesOnlyNewDestination`、`ReentrantReportIsIgnoredWithoutBlockingLaterReports`、`BrokenDestinationDoesNotInterruptCallerOrDisableLaterReports` | 当前读取 `08d90f7` 源码；未运行 | [实体模块交接](../../Entities/README.md) 2026-12-12 19:41 历史记录记载“异常服务 4”通过（Unity 2022.3.62f3c1）；非当前基线复跑 | 未运行（有历史通过记录，不能当当前通过） |
| 帧末驱动在 Unity LateUpdate 才入池 | [RecycleFrameDriverTests.cs](../../../Assets/Game/Tests/PlayMode/RecycleFrameDriverTests.cs)：`PendingObjectIsNotBorrowableUntilUnityDrivesLateUpdate`（`RecycleFactory.Init(host.transform)` → `Recycle` 后立即可创建不同实例 → `yield return null` → 下一帧复用同实例） | 当前读取 `08d90f7` 源码；PlayMode 未运行 | 源码见该文件；已读文档只证实 PlayMode 测试程序集曾编译，未找到本用例在 `08d90f7` 的通过证据 | 未运行 |
| 源码/文档静态核对 | 逐文件阅读 Core 源码、asmdef、`AssemblyInfo.cs`、上述两份测试及现有文档；未运行 `validate_framework.py`/`recycle_lint.py` | `08d90f7`，Mac 工作区 | 本文与源码引用 | 静态核对完成；不等于编译/运行验收 |

### 4.2 跨模块实际覆盖（不属于 `framework-core` 的 `testPaths`）

- [QualityResourceConfigTests.cs](../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs)（`game-settings` 模块测试）直接覆盖部分 Core 契约：`BorrowStateChangesAtCreateAndSubmissionNotAtFrameEnd`、`BorrowStateIsReadOnlyAcrossThePublicApi`、`PrefabRecordCanBeReborrowedOnlyAfterFrameEnd`（`RecycleFactory`/`Recyclable`）；`ApplicationReportsFrameAndShutdownErrorsBeforeClosingExceptionService`（`ExceptionService` 与 `RecycleFrameDriver`/`RecycleFactory`）；`RecycleFrameDriverIsNotPublicAndOnlyRunsUntilFactoryShutdown`（`ProcessPendingRecycles` 非公开、驱动停用/重绑、单组件）；`RejectsDuplicatePoolAddressesBeforeCreatingRoots`、`ResourceManagerOnlyReleasesItsOwnPools`（`PoolManager` 登记/查找/所有权隔离）；`PoolServiceCanInitializeAfterTheCurrentInstanceIsReleased`、`ApplicationReusesServiceInstancesWhenInitializedAgain`（`ServiceModule<T>` 实例复用）。
- [EntityFactoryTests.cs](../../../Assets/Game/Tests/EditMode/EntityFactoryTests.cs)（`game-entities`）与 [ViewFactoryTests.cs](../../../Assets/Game/Tests/EditMode/ViewFactoryTests.cs)（`game-views`）覆盖 `FactoryBase`/`FactoryObject`/`Recyclable`、借出状态、清理失败隔离与复借；`EntityFactoryTests` 也实际调用 `recycleFactory.Create<T>()`/`Recycle` 检验普通对象与业务对象入口分离。
- 上述跨模块用例均未在本轮运行；[实体模块交接](../../Entities/README.md) 的 2026-12-12 记录是历史版本证据（例如 7 组 EditMode 66/66、含异常服务 4/启动与配置 10 等），不能替代 `08d90f7` 下的当前结果。

### 4.3 已知缺口

- `Module`/`ServiceModule<T>.CheckSingleton()`：无专属测试（当前源码也无调用方）；首次构造期间调用抛异常的行为未经验证。
- `PoolManager`：无专属测试覆盖 `IIncrementalPool` 调度、`ReleaseExpiredPools`/`ReleaseExpiredPoolsImmediately`/`CancelExpiredCleanup`、`Tick` 预算轮转与批次边界、`ReleasePool(string)`、`RegisterPool(null)` 以及 `Release` 中单池异常中断后续池释放；现有测试仅覆盖登记/查找/所有权和单例复用。
- `ObjectPool<T>`：无独立测试覆盖 LIFO 顺序、null `Put`、空白/自动 key、`Get` 空池、`Release` 清空；生产源码仅通过 `RecycleFactory` 与资源模块间接使用（测试中 `QualityResourceConfigTests` 直接构造 `ObjectPool<object>`/`ObjectPool<GameObject>` 并调用 `Put`，见 §4.2）。
- `RecycleFactory`：无 `framework-core` 专属测试覆盖 `Init()` 不绑定驱动、`Init(null host)`、不同 host 的重复绑定异常、`Release` 期间回调新提交对象被清空等细节；`RecycleFrameDriverTests` 当前未执行。公开 `Create`/`Recycle` 拒绝 `FactoryObject` 及隔离路径已由 §4.2 的 `EntityFactoryTests` 实际覆盖。
- `ExceptionService`：未覆盖 `Report(null)`、关闭后/未初始化时的静默行为在多种宿主顺序下的组合，以及 `Trace.TraceError` 的精确内容；现有 4 个测试覆盖默认出口、释放后重开、重入、出口抛错。

## 5. 已知限制、未验证项与下一步

- **当前限制**：模块为 `legacy`，`MODULES.json` 的 `testPaths` 仅列 2 个文件且覆盖有限；Core 服务无锁、无后台线程调度，`ServiceModule<T>` 的实例在 `Release` 后保留，`CheckSingleton` 不具编译期约束且当前未使用；`RecycleFactory.Init()` 不绑定帧驱动，生产使用必须是 `Init(host)`；关闭期间帧回调新提交的对象不会在关闭批次内完成 `OnRecycle`；`Quarantine` 不执行 `OnRecycle` 且只在下一次处理/关闭清引用；`PoolManager.Release` 遇到单池异常会中止剩余池清理；`IIncrementalPool` 与 `PoolManager` 过期/取消接口虽为当前公共实现，但生产未接入，资源清理仍由 `ResourceManager` 自行负责。
- **分类说明**：§2–§3 所述 Core API 为当前源码真实实现；§4 的历史结果仅作历史证据；`IIncrementalPool` 接入示例和“下一步”均为建议，不是已批准实现；Stars 文档只作参考；Loading/热更新等工程规划尚未实现，不属于本模块。
- **待确认的工程决策**（影响范围/需要负责人确认，未擅自修改）：是否保留并接入未使用的 `PoolManager` 增量调度 API；是否补充 `framework-core` 专属测试并调整 `MODULES.json` 的 `testPaths`；`CheckSingleton` 的预期调用方式及首次构造行为是否应修正；`RecycleFactory.Release` 对关闭期间新提交对象的处理是否需要调整；`docsPaths` 是否加入本文件（本轮按要求只写本文件，`MODULES.json` 尚未包含它）。
- **下一步最小可验收任务**：在获授权的 Unity 环境中按基线记录两份模块测试与 §4.2 跨模块用例的当前运行结果；为上述缺口补最小真实调用链测试；检查 Mermaid 在目标渲染器的语法；同步更新模块索引/文档链接。以上均待确认后执行。

## 维护检查

- [x] 已逐文件静态核对 `Assets/LGameFramework/Runtime/Core/**`、asmdef、`AssemblyInfo.cs` 与所引文档标题；未声明的类型/签名未写入图或表。
- [ ] Mermaid 已在渲染器预览（本轮仅人工静态检查）。
- [ ] Unity EditMode/PlayMode、Player 与 `08d90f7` 当前测试结果（本轮未运行）。
- [ ] `MODULES.json` 的 `docsPaths`/`testPaths` 与 `MODULES.md` 链接同步（本轮未改其他文件）。
