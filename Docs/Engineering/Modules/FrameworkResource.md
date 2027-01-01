# framework-resource：资源服务与 Addressables 运行时

> 状态：`legacy`（未达完整模块门禁，不代表完整验收）。基线为任务给定的 Mac checkout `08d90f7`；2027-01-01 只读核对源码与既有文档，未运行 Unity、测试、shell、网络或 git。现有资源文档已完整覆盖主链的类图、生命周期与架构，本文只补模块导航、两套并存实现的边界、当前源码与文档差异、测试证据与缺口；不重复复制既有正文和历史报告。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `framework-resource`（[MODULES.json](../MODULES.json)） |
| 状态 | `legacy` |
| 负责人 | 待指定 |
| 基线 | 任务给定 Mac checkout `08d90f7`；本文未用 git 重新核验 HEAD |
| 职责 | 提供游戏主链的 Addressables 资源服务 `ResourceManager`（按地址和类型共享加载、Prefab 实例池、普通资源交付计数、关闭与重开隔离），并保留供旧示例/测试使用的 `LGameFramework.Resource` 异步句柄封装。不负责 Addressables 分组/内容构建/远程下载调度、场景 API、热更、业务会话切换策略或具体玩法资源 |
| 源码目录 | 主链：[AddressableResources-Source/Runtime](../../../Assets/LGameFramework/AddressableResources-Source/Runtime)；旧栈：[Runtime/Resource](../../../Assets/LGameFramework/Runtime/Resource)（及相关 Core 类型） |
| 程序集 | 主链 `AddressableResources.Runtime`（[asmdef](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/AddressableResources.Runtime.asmdef)，引用 `LGameFramework.Runtime`、`Unity.Addressables`、`Unity.ResourceManager`）；旧栈编入 `LGameFramework.Runtime`（[asmdef](../../../Assets/LGameFramework/Runtime/LGameFramework.Runtime.asmdef)） |
| 配置/资源 | 本模块无自有 Prefab、场景、GUID 或 Addressables 资产。启动配置由 `game-settings` 提供：`Assets/Game/Config/ResourceQuality.json` → [ResConfig.cs](../../../Assets/Game/Runtime/Settings/ResConfig.cs)，当前 `pools` 为空；未在 `Assets` 下发现 `AddressableAssetsData` 目录，实际地址内容与构建配置不在本模块源码内 |
| 直接依赖 | `MODULES.json`：`framework-core`。主链实际使用 Core 的 `ServiceModule<T>`、`PoolManager`、`RecycleFactory`/`Recyclable`、`IObjectPool`、`ObjectPool<T>`、`ExceptionService`；外部依赖 `Unity.Addressables` 1.21.21、`Unity.ResourceManager`、`UnityEngine`（版本见 [manifest.json](../../../Packages/manifest.json)） |
| 上游调用方（非依赖） | 主链：`game-bootstrap` 的 [AppMain](../../../Assets/Game/Runtime/Bootstrap/AppMain.cs) 负责 `Init`/`Tick`/`Release`；`game-views` 的 [PrefabView](../../../Assets/Game/Runtime/Features/Views/PrefabView.cs) 与 [AddressableFxResourceLoader](../../../Assets/Game/Runtime/Features/Views/AddressableFxResourceLoader.cs)；旧栈仅见 [ResourceDemo](../../../Assets/LGameFramework/Samples/ResourceDemo/ResourceDemo.cs) 与该栈测试引用 |
| 现有文档 | [current-design.md](../../ResourceSystem/current-design.md)、[next-round.md](../../ResourceSystem/next-round.md)、[DESIGN.md](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)、[HANDOFF.md](../../../Assets/LGameFramework/AddressableResources-Source/HANDOFF.md)、[resource-config.md](../../ResourceSystem/resource-config.md)；旧历史见 §5 |
| 测试入口 | `MODULES.json` 登记：[ResourceServiceTests.cs](../../../Assets/LGameFramework/Tests/EditMode/ResourceServiceTests.cs)、[test_resource_lifecycle.py](../../../Tools/test_resource_lifecycle.py)。两者只覆盖旧 `LGameFramework.Resource` 栈；主链专用自动化测试为缺口，见 §4 |
| 实际工程版本 | Unity `2022.3.62f3c1`（[ProjectVersion.txt](../../../ProjectSettings/ProjectVersion.txt)）、Addressables `1.21.21`、Unity Test Framework `1.1.33` |

## 1. 设计

### 1.1 两套实现与模块边界

```mermaid
flowchart LR
    subgraph Host["LGame.Game（宿主/业务，非本模块）"]
        Entry["UnityAppEntry"]
        App["AppMain"]
        Config["ResConfig（由 ResourceQuality.json 生成）"]
        PV["PrefabView.PrefabResourceUsage"]
        FX["AddressableFxResourceLoader"]
    end

    subgraph FW["LGameFramework"]
        subgraph Main["AddressableResources.Runtime · namespace AddressableResources"]
            RM["ResourceManager : ServiceModule~ResourceManager~"]
            RR["ResourceRuntime（internal 账本）"]
            Rec["PrefabRecord / AssetEntry"]
            Pool["GameObjectPool（internal）"]
            Token["Request / RequestHandle / SpawnedInstance / Result~T~"]
            Conf["ResourceConfiguration"]
        end
        subgraph Legacy["LGameFramework.Runtime · namespace LGameFramework.Resource（旧栈）"]
            RS["ResourceService : IResourceService"]
            Scope["ResourceScope / ResourceHandle~T~"]
            Backend["IResourceBackend / AddressablesResourceBackend"]
        end
        subgraph CoreId["LGameFramework.Runtime · namespace LGameFramework.Core"]
            CoreTypes["ServiceModule / PoolManager / RecycleFactory / ExceptionService / ObjectPool"]
        end
    end

    subgraph Ext["外部依赖"]
        AD["Unity.Addressables / Unity.ResourceManager"]
        UnityNode["Unity GameObject / Transform / SceneManager"]
    end

    subgraph Support["测试与示例（非生产）"]
        Tests["ResourceServiceTests / test_resource_lifecycle.py（旧栈替身测试）"]
        Demo["ResourceDemo"]
        CrossTests["QualityResourceConfigTests / EntitySessionTests（跨模块，非本模块 testPaths）"]
    end

    Entry --> App
    Config -->|ResourceConfiguration| App
    App -->|init / tick / release| CoreTypes
    App -->|Init / Tick / Release| RM
    PV -->|Spawn / SpawnInactive / Recycle| RM
    FX -->|SpawnInactive / Recycle| RM
    RM --> RR
    RM --> Pool
    RM --> Token
    RM --> Conf
    RR --> Rec
    RS --> Backend
    RR -->|借还 PrefabRecord| CoreTypes
    RM -->|注册池 / 服务基类| CoreTypes
    RM -->|LoadAssetAsync / Release| AD
    RM -->|Instantiate / Destroy| UnityNode
    Backend -->|InitializeAsync / LoadAssetAsync / InstantiateAsync / Release| AD
    Backend --> UnityNode
    Tests -.-> RS
    Tests -.-> Scope
    Demo -.-> RS
    Demo -.-> Scope
    CrossTests -.-> RM
```

边界事实：

- **当前游戏主链只有 `AddressableResources.ResourceManager`**。由 `AppMain` 通过 `AppMain.Instance.Resources` 暴露；`ResourceRuntime`、`PrefabRecord`、`AssetEntry`、`GameObjectPool`、`Request` 均为 `internal`，业务不能绕过管理器直接操作账本或池。
- **`LGameFramework.Resource` 是并存的第二套旧接口**，位于 `LGameFramework.Runtime` 程序集，与主链不共享句柄账本或缓存。当前仅检索到 `ResourceDemo` 和 `ResourceServiceTests` 引用，未发现 Game 运行时调用方。
- **`ResourceService` 与 `ResourceScope` 互不引用**：`ResourceService` 的字段只有 `backend`、`handles`、`threadId`、`initialization`、`disposed`；`ResourceScope` 自行维护 `handles` 列表。`ResourceDemo` 与旧测试是同时创建并分别释放两者的调用方，不存在 `ResourceService --> ResourceScope` 关联（[ResourceService.cs](../../../Assets/LGameFramework/Runtime/Resource/ResourceService.cs)、[ResourceScope.cs](../../../Assets/LGameFramework/Runtime/Resource/ResourceScope.cs)、[ResourceDemo.cs](../../../Assets/LGameFramework/Samples/ResourceDemo/ResourceDemo.cs)）。
- 主链与旧栈都只在 Unity 主线程调用；两者都不实现 Addressables 内容构建、远程 catalog 热更、场景加载封装或自动业务批量回收。

### 1.2 主链设计与既有图复用

现有设计文档图示与源码一致的部分直接复用，不在本文重复绘制：

- 类关系与状态持有：[current-design.md「1. 类图：谁持有状态」](../../ResourceSystem/current-design.md#1-类图谁持有状态)。
- 引用、库存与销毁生命周期（含取消、失败、池淘汰、确认销毁）：[current-design.md「2. 生命周期设计：引用、库存与销毁」](../../ResourceSystem/current-design.md#2-生命周期设计引用库存与销毁)。
- 启动、业务调用与帧末回收架构：[current-design.md「3. 架构图：启动、业务与驱动」](../../ResourceSystem/current-design.md#3-架构图启动业务与驱动)；当前边界见 [「当前边界」](../../ResourceSystem/current-design.md#当前边界)。
- 请求合并、实例状态、缓存预算、关闭重开与数据不变量：[DESIGN.md「3. 请求、合并与交付」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#3-请求合并与交付)、[「4. 实例状态与销毁」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#4-实例状态与销毁)、[「5. 缓存、池与预算」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#5-缓存池与预算)、[「6. 关闭与不支持项」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#6-关闭与不支持项)、[「关闭后重开与共享句柄」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#关闭后重开与共享句柄)。
- 失败、重入与清理时序：[DESIGN.md「10. 时序示例与边界处置」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#10-时序示例与边界处置) 下的 [「加载失败与释放」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#加载失败与释放) 与 [「重入与异常」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#重入与异常)。

当前源码核对补充（均为**当前真实实现**）：

- `ResourceManager.Initialize` 在 `Init` 中先校验 `host`、`configuration` 非空，再校验重复池地址与 `PrewarmCount <= Capacity`；任意异常都会先释放已拥有的池、销毁自己创建的根并清空 `runtime`/`poolManager`/`startupPrewarms` 后重抛（[ResourceManager.cs](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs)）。
- `Tick` 的实际顺序：清理/推进 `retiringLoads` → 处理本轮前已入队的 `deferredRetries` → 首次 `Tick` 提交配置中的启动预热 → 逐帧推进预热 → 池清理 → `ScanInstances` → `EvictIdleEntries`；各阶段使用配置的 `DestroyBudget`/`ScanBudget`/`EntryBudget`（[ResourceManager.Operations.cs](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs)）。
- `Release()` 在逐项归还剩余 Addressables 句柄时捕获异常并上报 `ExceptionService`，继续归还其他句柄；关闭后同一单例可再次 `Init`，旧键隔离细节见 DESIGN 与 HANDOFF 对应章节（[ResourceManager.cs](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs)、[HANDOFF.md「改动时应保持的契约」](../../../Assets/LGameFramework/AddressableResources-Source/HANDOFF.md#改动时应保持的契约)）。

### 1.3 旧 `LGameFramework.Resource` 实际类图

图中为真实存在的类型与关系；为避免 Mermaid 嵌套泛型歧义，方法返回类型中的 `ResourceHandle<T>` 泛型参数按 `Task` 简写，精确签名为下方代码块。

```mermaid
classDiagram
    class IDisposable {
        <<interface>>
        +Dispose() void
    }

    class IResourceService {
        <<interface>>
        +InitializeAsync() Task
        +LoadAsync~T~(string address) Task
        +InstantiateAsync(string address, Transform parent = null) Task
        +GetDownloadSizeAsync(string addressOrLabel) Task~long~
        +DownloadDependenciesAsync(string addressOrLabel) Task
    }

    class ResourceService {
        -IResourceBackend backend
        -HashSet~IDisposable~ handles
        -int threadId
        -Task initialization
        -bool disposed
        +ResourceService()
        ~ResourceService(IResourceBackend backend)
        +InitializeAsync() Task
        +LoadAsync~T~(string address) Task
        +InstantiateAsync(string address, Transform parent = null) Task
        +GetDownloadSizeAsync(string addressOrLabel) Task~long~
        +DownloadDependenciesAsync(string addressOrLabel) Task
        +Dispose() void
    }

    class IResourceBackend {
        <<interface>>
        +InitializeAsync() Task
        +Load~T~(string address) IResourceOperation~T~
        +Instantiate(string address, Transform parent) IResourceOperation~GameObject~
        +GetDownloadSize(string key) IResourceOperation~long~
        +DownloadDependencies(string key) IResourceOperation~object~
    }

    class IResourceOperation~T~ {
        <<interface>>
        +Completion Task~T~
        +Dispose() void
    }

    class AddressablesResourceBackend {
        -static Task initialization
        -InitializeCoreAsync() Task
        +InitializeAsync() Task
        +Load~T~(string address) IResourceOperation~T~
        +Instantiate(string address, Transform parent) IResourceOperation~GameObject~
        +GetDownloadSize(string key) IResourceOperation~long~
        +DownloadDependencies(string key) IResourceOperation~object~
    }

    class ResourceHandle~T~ {
        -T value
        -int threadId
        -Action release
        +bool IsReleased
        +T Asset
        ~ResourceHandle(T value, Action release)
        +Dispose() void
    }

    class ResourceScope {
        -List~IDisposable~ handles
        -int threadId
        -bool disposed
        +Own~T~(T handle) T
        +Dispose() void
    }

    IDisposable <|-- IResourceService
    IDisposable <|-- IResourceOperation
    IDisposable <|.. ResourceHandle
    IDisposable <|.. ResourceScope
    IResourceService <|.. ResourceService
    IResourceBackend <|.. AddressablesResourceBackend
    ResourceService --> IResourceBackend : backend
    ResourceService ..> ResourceHandle : OwnAsync 创建
    ResourceService ..> IResourceOperation : 调用并释放
    AddressablesResourceBackend ..> IResourceOperation : Operation~T~ 包装
    ResourceScope o-- "0..*" IDisposable : handles
```

### 1.4 旧栈生命周期与失败路径

```mermaid
flowchart TD
    A["LoadAsync / InstantiateAsync / 查询或下载"] --> B{"CheckKey 非空且当前线程 / 未 Dispose?"}
    B -->|"否"| E1["ArgumentException / ObjectDisposedException / InvalidOperationException"]
    B -->|"是"| C["await InitializeAsync()（共享 initialization；失败或取消后允许重试）"]
    C -->|"初始化失败"| E2["异常上抛；LoadAsync 不调用 backend.Load"]
    C -->|"成功"| D["backend.Load / Instantiate / Download / GetDownloadSize 返回 IResourceOperation"]
    D --> F["OwnAsync（Load/Instantiate）或 using（查询/下载）：await Completion"]
    F -->|"异常"| E3["OwnAsync catch 或 using 释放 operation 后重抛"]
    F -->|"成功"| G{"CheckAvailable：当前线程正确?"}
    G -->|"否：线程不匹配"| E4["operation.Dispose()；抛 InvalidOperationException"]
    G -->|"是"| G2{"服务已 Dispose?"}
    G2 -->|"是"| E5["operation.Dispose()；抛 ObjectDisposedException"]
    G2 -->|"否"| H["Load/Instantiate：创建 ResourceHandle 并加入 handles，release 回调移除句柄并 operation.Dispose；查询/下载：using 在退出时 operation.Dispose"]
    H --> I["ResourceHandle.Dispose 恰好释放一次 operation；Asset 在释放后访问抛 ObjectDisposedException；后台线程 Dispose 抛 InvalidOperationException 且保留所有权"]
    J["ResourceService.Dispose()"] --> K["幂等；逐项 Dispose handles（触发各自 release 回调释放 operation），收集异常后抛 AggregateException"]
    L["ResourceScope.Own(handle)（已 Dispose 的作用域）"] --> M["handle.Dispose() 后抛 ObjectDisposedException"]
    N["ResourceScope.Dispose()"] --> O["逆序释放 handles；单项异常不阻断其余释放，最终 AggregateException"]
```

## 2. 接口契约

### 2.1 主链真实公开入口与文档差异

`AddressableResources.ResourceManager` 的 API 完整轮廓、参数约束和失败语义见 [DESIGN.md「9. API 完整轮廓与参数」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#9-api-完整轮廓与参数) 与 [「2. API 契约」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#2-api-契约)；以下只列当前源码与 DESIGN 轮廓的差异和补充：

| 实际成员（当前源码） | 文档状态与行为 |
| --- | --- |
| `public static ResourceManager Init(Transform host, ResourceConfiguration configuration)` | [HANDOFF.md「迁入目标工程」](../../../Assets/LGameFramework/AddressableResources-Source/HANDOFF.md#迁入目标工程) 与源码有，DESIGN §9 的代码块未列出；由宿主调用，成功后 `Instance` 为同一服务单例 |
| `public RequestHandle SpawnInactive(string address, Action<Result<SpawnedInstance>> callback, UnityEngine.Object owner = null)` | **DESIGN §9 轮廓未列出，但源码已存在并被业务使用**。与 `Spawn` 共用 `BeginSpawn`，仅将 `activateOnDelivery` 设为 `false`：创建/借出后保持 inactive，不调用 `SetActive(true)`，仍取消父级、移入活动场景；借出后还会把实例根节点的 `localPosition`/`localRotation`/`localScale` 从已加载 Prefab 恢复，避免池根或上次使用留下的姿态。成功仍需业务 `Recycle`；失败返回空 `SpawnedInstance` 和 `Result.Error`；取消/owner 销毁不回调 |
| `public bool TrySpawn(string address, out SpawnedInstance instance)` | 只查库存并立即激活，不加载、不创建；无可用实例返回 `false` |
| 只读属性 `PrefabIdleSeconds`、`AssetIdleSeconds`、`DefaultPoolInstanceIdleSeconds`、`DefaultPoolCapacity`、`ScanBudget`、`DestroyBudget`、`EntryBudget` | 来自 [ResourceManager.Members.cs](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Members.cs)，`private set`，值由 `Init` 时的 `ResourceConfiguration` 固化；`GameQualitySettings.SetQualityLevel` 不改变已启动服务 |

`SpawnInactive` 的当前业务调用方：[PrefabView.cs](../../../Assets/Game/Runtime/Features/Views/PrefabView.cs) 的 `PrefabResourceUsage.Start`（`hideOnArrival` 时改用 `SpawnInactive`），以及 [AddressableFxResourceLoader.cs](../../../Assets/Game/Runtime/Features/Views/AddressableFxResourceLoader.cs) 的 `Borrow`（将 `SpawnedInstance` 包装为 FX 归还凭据）。跨模块 PlayMode 用例 `InactiveFxBorrowDoesNotEnableColdOrPooledInstance` 位于 [EntitySessionTests.FxResourceDelivery.cs](../../../Assets/Game/Tests/PlayMode/EntitySessionTests.FxResourceDelivery.cs)，不属于本模块 `testPaths`。

补充错误/重入边界（当前实现，细节以源码为准）：

- `Init` 配置非法（重复地址、预热数大于容量、空参数）在创建根节点前或回滚路径中失败；`ConfigurePool`/`Prewarm` 对非法容量、TTL、负计数或零容量预热抛 `ArgumentOutOfRangeException`/`InvalidOperationException`。
- `Spawn`/`SpawnInactive` 交付时若激活前请求被取消或服务已 `Release`，不解业务回调，清理本次实例；激活后实例不可用且请求仍有效时销毁实例并交付失败 `Result`。
- 普通资源 `Load<T>` 禁止 `GameObject`、`UnityEngine.Object` 和 `Component` 及其子类，避免把 Prefab 原始对象暴露到普通资源通道；`Release(asset)` 用托管引用身份账本按后进先出扣减，无法识别错误调用方重复归还他人的引用。

### 2.2 旧 `LGameFramework.Resource` 实际公开签名

```csharp
public interface IResourceService : IDisposable
{
    Task InitializeAsync();
    Task<ResourceHandle<T>> LoadAsync<T>(string address) where T : UnityEngine.Object;
    Task<ResourceHandle<GameObject>> InstantiateAsync(string address, Transform parent = null);
    Task<long> GetDownloadSizeAsync(string addressOrLabel);
    Task DownloadDependenciesAsync(string addressOrLabel);
}

public sealed class ResourceHandle<T> : IDisposable
{
    public bool IsReleased { get; }
    public T Asset { get; } // 释放后抛 ObjectDisposedException
    public void Dispose();
}

public sealed class ResourceScope : IDisposable
{
    public T Own<T>(T handle) where T : class, IDisposable;
    public void Dispose();
}
```

- `ResourceService` 有公开无参构造（使用真实 `AddressablesResourceBackend`）和 `internal ResourceService(IResourceBackend backend)`（仅测试程序集通过 [AssemblyInfo.cs](../../../Assets/LGameFramework/Runtime/Core/AssemblyInfo.cs) 的 `InternalsVisibleTo` 访问）。
- 所有方法有创建线程校验；`ResourceScope` 在已 Dispose 后 `Own` 会先释放迟到句柄再抛 `ObjectDisposedException`；`Dispose` 收集单项释放异常后汇总为 `AggregateException`。
- `AddressablesResourceBackend` 的底层操作释放分三类：`LoadAsync`/`InstantiateAsync` 成功时，`OwnAsync` 把 `operation.Dispose()` 绑定到返回的 `ResourceHandle` 的 release 回调（同时从 `handles` 移除），只有调用方 `ResourceHandle.Dispose()`（或 `ResourceService.Dispose()` 释放已登记句柄）才释放底层 operation；`LoadAsync`/`InstantiateAsync` 失败（含等待期间服务关闭或线程错误）由 `OwnAsync` 的 `catch` 释放 operation 后重抛；`GetDownloadSizeAsync`/`DownloadDependenciesAsync` 用 `using` 在完成或异常退出时释放 operation（[ResourceService.cs](../../../Assets/LGameFramework/Runtime/Resource/ResourceService.cs)、[ResourceHandle.cs](../../../Assets/LGameFramework/Runtime/Resource/ResourceHandle.cs)）。
- `AddressablesResourceBackend` 的初始化任务为静态共享并在 `RuntimeInitializeOnLoadMethod(SubsystemRegistration)` 重置；`Instantiate` 成功时用 `Addressables.ReleaseInstance(handle)`、否则 `Addressables.Release(handle)`。
- `ResourceScope` 不依赖或持有 `ResourceService`；调用方分别创建、使用和释放两者。旧栈没有 `SpawnInactive`、对象池或共享交付账本；其缓存/销毁语义与主链不同，不能把旧栈测试结果当作主链验收。

### 2.3 实际 / 已确认 / 历史 / 计划区分

| 类别 | 内容 |
| --- | --- |
| 当前真实实现 | 上述两套代码与 API；主链由 `AppMain` 初始化并逐帧驱动；旧栈仅示例/旧测试使用；`SpawnInactive`、`ConfigurePool`、池清理预算等均已存在于源码 |
| 已确认设计/契约 | [next-round.md「已确认的资源职责」](../../ResourceSystem/next-round.md#已确认的资源职责) 与 [「业务边界」](../../ResourceSystem/next-round.md#业务边界)；[current-design.md](../../ResourceSystem/current-design.md) 的现行主链设计；[DESIGN.md](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md) 的请求、缓存、关闭与重开契约；[resource-config.md](../../ResourceSystem/resource-config.md) 的 JSON/生成/启动读取约定 |
| 历史/旧快照 | [module-plan.md](../../ResourceSystem/module-plan.md)、[module-changes.md](../../ResourceSystem/module-changes.md)、[module-review.md](../../ResourceSystem/module-review.md)、[module-tests.md](../../ResourceSystem/module-tests.md) 对应旧 `ResourceService`；`review-89d1c81/`、`chat-diagrams/` 根目录图与旧版本设计目录为历史归档。HANDOFF 记录的独立工程原验证版本为 Addressables 1.22.3，而当前工程 manifest 为 1.21.21，不能把原验证结论当作当前环境证据 |
| 计划/建议（未实现、未批准） | DESIGN §11 中的帧时间预算、池对象重置钩子、自动业务批量回收、普通资源逐次交付凭证/Lease；next-round 中待定的业务切回登录时识别/保留/清理预热与公共资源规则；主链专属自动化测试与真实 Bundle/Player 验证。以上均不视为已批准实现 |

## 3. 扩展方式（可操作示例）

示例：为一个真实 Addressables Prefab 地址增加逐地址池并启动预热 2 个实例（不改运行时代码，也不新增程序集依赖）。

1. 在 [ResourceQuality.json](../../../Assets/Game/Config/ResourceQuality.json) 的 `pools` 增加该地址键（当前仓库该表为空），例如 `default` 填 `capacity: 4`、`prewarmCount: 2`、`idleSeconds: null`，必要时按档位写 `overrides`；约束见 [resource-config.md「逐地址池」](../../ResourceSystem/resource-config.md#逐地址池)。该地址必须已在真实 Addressables 分组/构建中配置；当前 checkout 未发现 `AddressableAssetsData` 目录，需在资源工程侧确认地址与 Prefab 存在，不要手写 GUID。
2. 运行 `python3 Tools/generate_resource_config.py` 后再运行 `--check`，只更新生成文件 [ResConfig.cs](../../../Assets/Game/Runtime/Settings/ResConfig.cs)，不手改生成内容。启动时 `AppMain.Initialize` 把选中档位的 `ResourceConfiguration` 传给 `ResourceManager.Init`；首次资源 `Tick` 调用内部 `ScheduleStartupPrewarm` → `Prewarm`，随后每帧在 `Inactive staging` 创建、停用并放入 `Idle instances` 池根。
3. 验收：先在 [QualityResourceConfigTests.cs](../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs)（属于 `game-settings`）增加生成配置断言；若需验证真实预热/借还，应在已授权的 Unity PlayMode 下使用真实 Addressables Prefab 验证 `Prewarm` 后 `TrySpawn`/`SpawnInactive`/`Recycle` 以及容量与 TTL 行为，并补充主链专属测试。现有 [ResourceServiceTests.cs](../../../Assets/LGameFramework/Tests/EditMode/ResourceServiceTests.cs) 仅覆盖旧栈替身后端，不能证明该扩展在 Unity/Addressables 中生效。

若扩展的是主链运行时行为，修改范围应在 `AddressableResources-Source/Runtime` 下对应文件（如 `ResourceManager.cs`/`ResourceManager.Operations.cs`/`ResourceRuntime.cs`/`GameObjectPool.cs`），保持 [DESIGN.md「8. 数据与引用不变量」](../../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#8-数据与引用不变量) 的计数与所有权契约，并为新增公开入口补齐参数校验、取消/失败路径与主链测试；不要改变 `MODULES.json` 的路径归属或引入未确认的第三方依赖。

## 4. 测试与证据

实际测试文件与覆盖现状如下；**本次未运行任何测试或 Unity 命令**：

| 范围 | 入口与断言概要 | 源版本/环境 | 证据与状态 |
| --- | --- | --- | --- |
| 旧栈：正常/边界/失败 | [ResourceServiceTests.cs](../../../Assets/LGameFramework/Tests/EditMode/ResourceServiceTests.cs) 16 个 NUnit 用例：句柄只释放一次且释放后拒绝访问、两次加载独立所有权、失败加载释放、加载中关闭、共享初始化、初始化失败重试、Scope 迟到回收及异常续清、下载成功/失败、空地址、后台线程释放保留所有权、Instance 关闭释放等 | 当前文件、任务基线 `08d90f7`；FakeBackend 替身 | **未运行** |
| 旧栈：无 Unity 替身运行 | [test_resource_lifecycle.py](../../../Tools/test_resource_lifecycle.py) 临时生成 net8.0 测试工程，编译 `Runtime/Resource/*.cs`（排除 `AddressablesResourceBackend.cs`）与测试，使用 Unity 类型桩和 `IResourceBackend` 替身运行同一批 16 个用例 | 当前文件；历史记录 2026-12-08 本机以 `DOTNET_ROLL_FORWARD=Major python3 Tools/test_resource_lifecycle.py` 通过 16/16（本机无 .NET 8 运行时）；[module-tests.md「已运行（云端）」](../../ResourceSystem/module-tests.md#已运行云端) 另记录 .NET SDK 8.0.428 的 16/16 | **历史，本次未复跑**；只证明旧栈所有权策略，不证明主链或真实 Addressables |
| 主链：跨模块 EditMode 间接覆盖 | [QualityResourceConfigTests.cs](../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs)（归属 `game-settings`）：启动档位配置固化、重复池地址拒绝、ResourceManager 只释放自有池、服务重复初始化复用实例、`ResourceManager` 与 `PoolManager`/`RecycleFactory` 借出状态及帧末回收等 | 当前文件；文件内混有配置、回收工厂与资源管理器用例 | **未运行**；不属于本模块 `testPaths`；[session-change-log.md](../../Entities/session-change-log.md) 的 2026-12-09 9/9 为旧基线历史记录 |
| 主链：PlayMode 跨模块覆盖（FX） | [EntitySessionTests.FxResourceDelivery.cs](../../../Assets/Game/Tests/PlayMode/EntitySessionTests.FxResourceDelivery.cs) 的 `InactiveFxBorrowDoesNotEnableColdOrPooledInstance`：冷/池内 `SpawnInactive` 不激活、跨 `Spawn`/`SpawnInactive` 复用同一实例、恢复 Prefab 根姿态 | 当前文件；归属 `game-entities`/views 相关测试集 | **未运行**；不属于本模块 `testPaths` |
| 主链：PlayMode 跨模块直接覆盖（请求/重试/重开） | [EntitySessionTests.cs](../../../Assets/Game/Tests/PlayMode/EntitySessionTests.cs)：`CancelledSharedSpawnDoesNotInvokeItsCallback`（342-369，同键双 `Spawn` 共享一次加载、取消一方不回调、另一方正常交付）；`FailedWaitersShareOneFreshRetryAndCanCancelSeparately`（450-503）与 `ProviderReentryJoinsTheRetryAlreadyStarting`（530-570）覆盖失败后同键重试共享新加载、分别取消与 provider 重入；`CloseBeforeRetryTickSuppressesQueuedReload`（506-527）；`ProviderRestartDoesNotRegisterThePreviousHandle`（573-591）、`RestartInsideProviderCompletesBeforeFirstSdkUpdate`（594-611）、`RestartWhilePendingOnlyDelaysTheSameKey`（614-637）、`RestartInsideSuccessDoesNotReplayTheDeliveredAsset`（640-657）、`RestartInsideFailureReportReleasesTheOldOperation`（660-687）、`RestartDuringProviderReleaseProtectsLaterKeys`（690-716）、`RestartDoesNotWaitForAnIndependentAssetOwnerToRelease`（719-754）及辅助方法 `RestartTextLoad`（785-790）覆盖关闭重开、旧操作/旧回调隔离、同键等待与独立外部持有者；`CloseDetachesOnlyTheResourceCompletionListener`（757-783）验证只移除资源服务注册的完成监听；`CloseSuppressesInFlightRequestsAndAllowsReinitialization`（899-937）覆盖在途请求关闭后重新 `ResourceManager.Init`。断言包含旧操作 `IsValid()==false`（686）及 provider `ReleaseCount`（445-446、610、636、656、709、715、746、911 及 753 的条件等待）；另有 `CloseAfterSkippingDestroyedPoolNodeReleasesBothHandles`（420-447）、`FailedSpawnAndAssetLoadReportOnce`（372-417）、`CancellingDuringFailureLogSuppressesFinalDelivery`（809-841）、`ReusesBorrowedRequestOnlyAfterOldHandleEnds`（844-897）、`DeliveryCallbackCanReleaseServiceWithoutDoubleDelivery`（940-963）等 | 当前文件；PlayMode 源码使用临时 Addressables 设置/定位器与可控 provider，断言真实句柄释放计数与实例行为 | **未运行**；不属于本模块 `testPaths`；这些是已存在的源码覆盖，不是本轮通过证据 |

明确缺口：

- **主链专用自动化测试缺口（收窄后）**：`MODULES.json` 的 `testPaths` 只有旧栈两套测试；`ResourceManager`/`ResourceRuntime`/`PrefabRecord`/`GameObjectPool` 没有本模块独立登记的 EditMode/PlayMode 测试文件。跨模块 `EntitySessionTests.cs` 已有上表列出的源码覆盖（同键合并/取消、失败重试、关闭重开与旧操作/监听隔离、句柄释放计数等），但均未登记在本模块 `testPaths` 且本轮未运行，不能当作已通过证据。当前仍未见到覆盖：owner 销毁导致未交付请求失效、跨键同一对象 `Load<T>`/`Release` 后进先出账本、预热逐帧创建与取消后保留已完成实例、`ReleaseExpiredPools*` 预算/TTL/容量筛选、外部销毁/never-active 轮转确认，以及真实 Bundle/远程 catalog/Player 集成（见下条）。
- **真实集成缺口**：未在本次或当前版本验证真实 Addressables Group/Catalog、Bundle 构建、远程内容下载、目标平台 Player 或原生内存释放；`HANDOFF.md` 与 `module-tests.md` 的本地 Unity 集成清单仍是缺口说明，不等于当前通过。
- **文档缺口/偏差**：DESIGN §9 API 轮廓未同步 `Init` 与 `SpawnInactive`；`HANDOFF.md` 的 0.3.0 迁移说明与原验证版本（Addressables 1.22.3）是来源记录，当前项目实际以 `1.21.21` 为准；旧 `module-*.md` 叙述不覆盖当前主链。

## 5. 已知限制、未验证项与下一步

- **当前限制（源码与现行文档一致）**：所有运行时 API 仅主线程；不支持线程安全、帧时间限额（使用条目/扫描/销毁预算）、远程下载调度、场景资源 API、catalog 热更、池对象组件状态自动复位；普通资源 `Release` 无法识别同一对象多调用方的错误重复归还；`Owner` 只在未交付请求检查存活，禁用/换数据和销毁不完全等价；被踢下线/切场景不由资源服务自动按业务清池，应用退出使用全量 `Release()`；无帧末之外的销毁确认，依赖轮转 Unity 假 null 扫描。
- **未验证项**：主链现有源码用例（含 `EntitySessionTests.cs` 的请求合并/重试/重开/句柄释放覆盖）本轮均未运行；主链独立登记测试仍缺失（见 §4）；真实 Addressables/Bundle/远程内容/Player、跨场景对象驻留、原生内存与性能未验收；旧栈仅替身/托管测试，未作 Unity 集成验收（`module-tests.md` 的本地 Unity 清单保持未运行）；`SpawnInactive` 及姿态恢复仅有跨模块 PlayMode 源码用例，未运行；`Tools/test_resource_lifecycle.py` 需 .NET 8 或 `DOTNET_ROLL_FORWARD=Major`，本次未运行。
- **工程决策待确认**：业务切回登录时如何识别/保留/清理启动预热与公共资源（next-round 已标待定）；普通资源是否引入逐次交付凭证/Lease；是否为请求/池/扫描增加帧时间预算或池重置钩子；主链测试与真实 Addressables 资源/CI 验收范围；以及是否最终移除或冻结旧 `LGameFramework.Resource` 栈。上述均非本次批准实现。
- **建议的下一步（需另行授权）**：先为主链新增独立的模块级测试入口（覆盖上节缺口的最小真实调用链与负控），在具备真实 Addressables 资源的隔离或指定 Unity 环境中验证 `Spawn`/`SpawnInactive`/`Recycle`/`Prewarm`/缓存淘汰/关闭重开，再决定是否需要更新 DESIGN §9 轮廓与旧栈去留。本文 Mermaid 图仅做静态语法核对，未在本会话渲染预览；历史记录不等同于当前 HEAD 通过。
