# game-bootstrap：Game 启动与程序集入口

> 状态：`legacy` 模块补充文档。基线为当前 Mac checkout `08d90f7`（只读核对源码与既有文档；本轮未运行 Unity、未执行测试、未提交）。与全局/项目规则冲突时以 [AGENTS.md](../../../AGENTS.md) 与 [ProjectConventions](../../Standards/ProjectConventions.md) 为准；本文件只记录当前实现导航与缺口，不复制历史报告。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-bootstrap` |
| 状态 | `legacy`（尚无模块专属测试入口与完整验收） |
| 负责人 | 待指定 |
| 基线 | `08d90f7`，Mac checkout，工作区只读；测试未运行 |
| 职责 | 将首场景 Unity 生命周期转成跨场景的 `AppMain` 启停与逐帧驱动，并拥有 `LGame.Game` 程序集入口；不实现具体玩法、会话逻辑、资源后端或对象池策略 |
| 源码目录 | `Assets/Game/Runtime/Bootstrap/`（`AppMain.cs`、`UnityAppEntry.cs`）；`Assets/Game/Runtime/LGame.Game.asmdef`；`Assets/Game/Runtime/AssemblyInfo.cs` |
| 程序集 | `LGame.Game`（`rootNamespace: LGameFramework`，引用 `LGameFramework.Runtime`、`AddressableResources.Runtime`）；`AssemblyInfo.cs` 用 `InternalsVisibleTo` 向 `LGame.Game.Tests.EditMode`/`PlayMode` 开放 internal 成员 |
| 配置/资源 | 无专属配置或 Prefab。唯一场景引用：`Assets/Scenes/SampleScene.unity` 根对象 `UnityAppEntry`（唯一启用首场景）挂载 `UnityAppEntry`（脚本 GUID `7b4e3e7e7d124f7fbd73da5714341f38`）；`AppMain.cs.meta` 的 GUID `3912e86cd46e9404b91172ec2b369dc2` 被 `Tools/validate_framework.py` 固定检查 |
| 直接依赖 | `game-settings`、`game-entities`、`game-views`、`framework-core`、`framework-resource`（见 [MODULES.json](../MODULES.json)）；外部依赖 `UnityEngine` |
| 现有文档 | 复用：[工程规范 §3](../../Standards/ProjectConventions.md)（启动与唯一服务）、[实体会话架构 §3/§6.1](../../Entities/session-architecture.md)、[资源系统当前设计](../../ResourceSystem/current-design.md)、[资源系统交接](../../ResourceSystem/next-round.md)、[资源配置](../../ResourceSystem/resource-config.md)、[FX 设计](../../Entities/fx-player-design.md)、[实体交接](../../Entities/README.md)、[资源模块评审](../../ResourceSystem/review-89d1c81/module-review.md)；本模块此前无独立交接文档 |
| 测试入口 | 缺口：`MODULES.json` 中 `testPaths` 为空。间接涉及 `AppMain` 的测试位于其他模块（见 §4），本轮均未运行 |

## 1. 设计（先图后文）

### 1.1 总体依赖与边界

```mermaid
flowchart LR
    Scene["Assets/Scenes/SampleScene.unity<br/>根对象 UnityAppEntry"] --> Entry["UnityAppEntry : MonoBehaviour"]
    Entry -->|"Awake: TryInit<br/>Update: Tick<br/>Quit: Release"| App["AppMain : ServiceModule~AppMain~"]
    Entry -.->|"LateUpdate: Sessions?.Fx.UpdateActivePose()"| App
    App --> Settings["game-settings<br/>GameQualitySettings / ResConfig"]
    App --> Core["framework-core<br/>ExceptionService / RecycleFactory / PoolManager"]
    App --> Res["framework-resource<br/>ResourceManager"]
    App --> Entities["game-entities<br/>SessionManager"]
    Entities --> Views["game-views<br/>FxPlayer"]
    App --> StagingRoot["独立根对象 FX Pending Model (Hidden)<br/>无父节点；isPlaying 时 DontDestroyOnLoad"]
```

- 输入：启动场景里的 `UnityAppEntry`；全局品质档位 `GameQualitySettings.GetQualityLevel()`；`ResConfig.Get(level)` 给出的 `ResourceConfiguration`。
- 输出/所有权：`AppMain.Instance.Resources` 与 `AppMain.Instance.Sessions` 供业务读取；`AppMain` 创建并关闭异常服务、回收工厂（宿主根上的 `RecycleFrameDriver`）、池服务、资源服务、会话管理器和隐藏 FX 暂存根。暂存根是无父节点的独立根对象（`Application.isPlaying` 时 `DontDestroyOnLoad`），不挂在宿主下；宿主根下的资源服务子节点由 `ResourceManager` 自行创建，与本模块无关。
- 明确不做：不实现 Loading/热更新流程（仅 [ProjectConventions §3](../../Standards/ProjectConventions.md) 已确认设计，尚未实现）、不创建实体玩法会话、不配置 Addressables 分组、不处理切场景清池（由业务调用资源服务完成）。

### 1.2 实际类关系

```mermaid
classDiagram
    class UnityAppEntry {
        -UnityAppEntry currentEntry$
        -bool DrivesApplication
        -void Awake()
        -void Update()
        -void LateUpdate()
        -void OnApplicationQuit()
        -void OnDestroy()
    }
    class AppMain {
        -ExceptionService exceptions
        -PoolManager pools
        -RecycleFactory recycleFactory
        -GameObject fxStagingRoot
        +ResourceManager Resources
        +SessionManager Sessions
        -void Initialize(Transform host)
        ~bool TryInit(Transform host, out AppMain app)$
        +void Release()
        -void ReleaseServices(Exception startupError)
        ~void Tick()
    }
    class ServiceModule~T~ {
        +T Instance$
        +void Release()
    }
    class ExceptionService {
        +ExceptionService Init(Action~Exception~ destination = null)$
        +void Report(Exception exception)
        +void Release()
    }
    class RecycleFactory {
        +RecycleFactory Init()$
        +RecycleFactory Init(Transform host)$
        +void Release()
        +void Recycle(Recyclable item)
    }
    class RecycleFrameDriver {
        <<internal>>
        ~void Bind(RecycleFactory owner)
        -void LateUpdate()
    }
    class PoolManager {
        +PoolManager Init(int cleanupBudget)$
        +void Tick()
        +void Release()
    }
    class ResourceManager {
        +ResourceManager Init(Transform host, ResourceConfiguration configuration)$
        +void Tick()
        +void Release()
    }
    class SessionManager {
        +SessionManager(ResourceManager resources, RecycleFactory recycleFactory, EntityViewAddressResolver addressResolver = null, bool pauseParticlesOutsideAoi = true)
        ~SessionManager(ResourceManager resources, RecycleFactory recycleFactory, EntityViewAddressResolver addressResolver, Func~double~ readFxTime, Transform stagingRoot = null, bool pauseParticlesOutsideAoi = true)
        +PlayerSession Player
        +FxPlayer Fx
        +void Close()
    }
    class FxPlayer {
        <<partial>>
        ~void Tick(float deltaTime)
        ~void UpdateActivePose()
        ~void Close()
    }
    class ResConfig {
        +ResourceConfiguration Get(GameQualityLevel level)$
    }
    class GameQualitySettings {
        +GameQualityLevel GetQualityLevel()$
    }
    MonoBehaviour <|-- UnityAppEntry
    MonoBehaviour <|-- RecycleFrameDriver
    ServiceModule~T~ <|-- AppMain
    ServiceModule~T~ <|-- ExceptionService
    ServiceModule~T~ <|-- RecycleFactory
    ServiceModule~T~ <|-- PoolManager
    ServiceModule~T~ <|-- ResourceManager
    UnityAppEntry ..> AppMain : 静态访问 TryInit / Instance
    AppMain o--> ExceptionService : exceptions
    AppMain o--> RecycleFactory : recycleFactory
    AppMain o--> PoolManager : pools
    AppMain o--> ResourceManager : Resources
    AppMain o--> SessionManager : Sessions
    AppMain ..> ResConfig : 启动选档
    AppMain ..> GameQualitySettings : 读取档位
    AppMain ..> FxPlayer : Tick（经 Sessions.Fx）
    AppMain ..> RecycleFactory : Init(host)
    UnityAppEntry ..> FxPlayer : UpdateActivePose（经 Sessions.Fx）
    RecycleFactory --> RecycleFrameDriver : 宿主上的帧末驱动
    SessionManager --> FxPlayer : 创建并共享 Fx
```

实现补充：`AppMain` 位于全局命名空间（无 namespace），`UnityAppEntry` 位于 `LGame.Game.Bootstrap`；`UnityAppEntry.DrivesApplication` 是私有只读计算属性（`=> ReferenceEquals(currentEntry, this) && AppMain.Instance.Resources != null`），不是字段。`FxPlayer.Tick`/`UpdateActivePose`/`Close` 为 `internal`，同属 `LGame.Game` 的 `AppMain` 可调用；`UnityAppEntry.LateUpdate` 实际调用链是 `AppMain.Instance.Sessions?.Fx.UpdateActivePose()`，`AppMain` 本身没有 `UpdateActivePose` 方法。`RecycleFrameDriver` 是 `LGameFramework.Core` 的 internal 组件，由 `RecycleFactory.Init(host)` 在宿主根对象上添加或复用。

### 1.3 启动、每帧与关闭流程

```mermaid
flowchart TD
    A["UnityAppEntry.Awake"] --> B["AppMain.TryInit(transform, out app)"]
    B --> C{"Instance.Resources != null?"}
    C -->|"是"| C1["返回 false<br/>UnityAppEntry: Destroy(this)"]
    C -->|"否"| D{"host == null 或 host.parent != null?"}
    D -->|"是"| D1["抛 ArgumentException"]
    D -->|"否"| E["Initialize(host)"]
    E --> F["ExceptionService.Init()<br/>若此处抛异常不进入回滚"]
    F --> G["ResConfig.Get(GameQualitySettings.GetQualityLevel())"]
    G --> H["RecycleFactory.Init(host)<br/>PoolManager.Init(configuration.DestroyBudget)"]
    H --> I["ResourceManager.Init(host, configuration)"]
    I --> J["创建并停用根对象 FX Pending Model (Hidden)<br/>isPlaying 时 DontDestroyOnLoad"]
    J --> K["new SessionManager(Resources, recycleFactory, null, null, fxStagingRoot.transform)"]
    K --> L["返回 true，app 输出；UnityAppEntry 记录 currentEntry 并 DontDestroyOnLoad(gameObject)"]
    G -->|"任一步在 try 内抛异常"| R["ReleaseServices(startupError)：逆序清理已创建部分<br/>因 startupError 非空，清理异常一律立即 ExceptionService.Report"]
    H --> R
    I --> R
    J --> R
    K --> R
    R --> R0["最后执行 reports?.Release()（异常服务此时已初始化）"]
    R0 --> R1["Initialize 重新抛出原始异常"]
```

```mermaid
flowchart TD
    U["UnityAppEntry.Update"] --> G{"DrivesApplication<br/>currentEntry == this 且 Resources != null"}
    G -->|"否"| X["跳过"]
    G -->|"是"| T["AppMain.Tick()"]
    T --> T1["pools.Tick()"] --> T2["Resources.Tick()"] --> T3["Sessions?.Fx.Tick(Time.deltaTime)"]
    L["UnityAppEntry.LateUpdate"] --> L0{"DrivesApplication"}
    L0 -->|"是"| L1["Sessions?.Fx.UpdateActivePose()"]
    D["RecycleFrameDriver.LateUpdate"] --> D1["ProcessPendingRecycles()"]
    L0 -->|"否"| X2["跳过"]
```

```mermaid
sequenceDiagram
    participant E as UnityAppEntry
    participant A as AppMain
    participant S as SessionManager
    participant R as ResourceManager
    participant P as PoolManager
    participant F as RecycleFactory
    participant X as ExceptionService
    E->>A: OnApplicationQuit → Release()（仅 DrivesApplication）
    A->>A: ReleaseServices(null)：先置空字段，重复调用成为空操作
    loop 依次尝试关闭（每步由 Close 包装捕获异常）
        A->>S: SessionManager.Close()
        A->>A: 隐藏根 Destroy(isPlaying) / DestroyImmediate(EditMode)
        A->>R: ResourceManager.Release()
        A->>P: PoolManager.Release()
        A->>F: RecycleFactory.Release()
        alt 该步骤抛异常且尚未记录首异常
            A->>A: 记录为首个异常，继续后续步骤
        else 该步骤抛异常但已有首异常
            A->>X: 立即 ExceptionService.Report(exception)
        end
    end
    A->>X: 全部关闭尝试后执行 Release()（最后关闭异常上报）
    A-->>E: 运行期 Release 且存在首个异常时，通过 ExceptionDispatchInfo 重抛
```

### 1.4 结构说明

- `AppMain.Initialize` 顺序固定：异常服务 → 读取品质配置 → 回收工厂（宿主根上挂 `RecycleFrameDriver`）→ 池 → 资源服务 → 隐藏 FX 暂存根 → `SessionManager`。`ResConfig` 生成的 `ResourceConfiguration` 未带任何 pool 项，启动期不预热具体资源。
- `SessionManager` 使用 internal 构造函数重载：`addressResolver = null`、`readFxTime = null`（`FxPlayer` 回退 `Time.timeAsDouble`）、`stagingRoot = fxStagingRoot.transform`、`pauseParticlesOutsideAoi` 取默认 `true`。
- 失败与清理：`Initialize` 的 `try` 从 `ExceptionService.Init()` 之后开始；启动失败时 `ReleaseServices(startupError)` 逆序关闭已创建部分，因 `startupError` 非空，每一步清理异常在捕获时立即 `Report`，随后执行 `reports?.Release()`，最后由 `Initialize` 重抛原始异常。运行期 `Release()` 先完整尝试各关闭步骤，首个清理异常被记录后继续后续步骤，后续异常立即报告到 `ExceptionService`，全部步骤后关闭 `ExceptionService`，再重抛首个异常。
- `ReleaseServices` 进入时先把所有字段置空，因此重复 `Release()` 是空操作；各底层服务保留单例实例供下次 `Init` 复用（[工程规范 §3](../../Standards/ProjectConventions.md)、[Stars 参考](../../Stars/README.md)）。
- 场景退出路径：`UnityAppEntry` 只有在 `currentEntry` 是自身且 `Resources != null` 时才响应 `Update`/`LateUpdate`/`OnApplicationQuit`；`OnDestroy` 仅清除 `currentEntry`，不触发 `AppMain.Release()`。

## 2. 接口契约（当前真实实现）

| 入口 | 签名/可见性 | 调用时机与线程 | 行为、所有权与失败路径 |
| --- | --- | --- | --- |
| `AppMain.TryInit` | `internal static bool TryInit(Transform host, out AppMain app)` | Unity 主线程；`UnityAppEntry.Awake` 或测试直接调用（测试程序集经 `InternalsVisibleTo` 可访问） | 已初始化（`Resources != null`）时返回 `false` 且不检查 host；未初始化时 host 为空或非根对象抛 `ArgumentException`；成功返回 `true`，调用方取得关闭责任。重复调用不会重建服务 |
| `AppMain.Release` | `public override void Release()` | Unity 主线程；`UnityAppEntry.OnApplicationQuit` 或宿主显式调用 | 逆序关闭并置空 `Resources`/`Sessions`；可重复调用；运行期首个清理异常在其余步骤和 `ExceptionService.Release()` 之后重抛 |
| `AppMain.Resources` | `public ResourceManager Resources { get; private set; }` | 启动成功后读取 | 业务通过 `AppMain.Instance.Resources` 使用资源服务；启动前或释放后为 `null` |
| `AppMain.Sessions` | `public SessionManager Sessions { get; private set; }` | 启动成功后读取 | 由 `AppMain` 创建并在资源服务前关闭；会话只引用共享资源与回收工厂，不关闭它们（[会话架构](../../Entities/session-architecture.md)） |
| `AppMain.Tick` | `internal void Tick()` | 仅由 `UnityAppEntry.Update` 驱动 | 顺序：`pools.Tick()` → `Resources.Tick()` → `Sessions?.Fx.Tick(Time.deltaTime)`；未初始化时外部不应调用（字段为空会抛空引用） |
| `UnityAppEntry` 生命周期 | `MonoBehaviour`，无公开成员 | 由首场景对象驱动 | `Awake` 成功后才设置 `currentEntry` 并 `DontDestroyOnLoad(gameObject)`；失败仅 `Destroy(this)`；`DrivesApplication` 同时校验入口归属和 `AppMain` 已初始化 |
| 服务装配约定 | 见 [ProjectConventions §3](../../Standards/ProjectConventions.md) | — | 已纳入 `AppMain` 的全局服务不得另设自动启动器或独立帧驱动；运行中修改 `GameQualitySettings` 只在下次启动生效（[资源配置](../../ResourceSystem/resource-config.md)） |

状态区分：以上均为当前源码行为；Loading 与更新检查顺序属于已确认设计但尚未实现；`AppMain` 接入 `EntityViewAddressResolver` 开关、AppMain 释放顺序的更细调整属于待确认事项（见 §5）。

## 3. 扩展方式（示例：在启动链加入一个全局服务或配置注入）

1. 在 `Assets/Game/Runtime/Bootstrap/AppMain.cs` 的字段区声明持有项，并在 `Initialize(Transform host)` 中按依赖顺序创建；紧接 `try` 内任何一步失败都由现有 `ReleaseServices` 回滚。
2. 在 `ReleaseServices` 中按与创建相反的顺序加入关闭步骤（放在 `ExceptionService.Release()` 之前），并沿用 `Close(...)` 包装以获得首异常保留与后续异常上报。
3. 若需要逐帧驱动，只在 `AppMain.Tick()` 中追加调用，`UnityAppEntry` 不需要改动；不要新增独立 MonoBehaviour 自动启动器（[工程规范 §3](../../Standards/ProjectConventions.md)）。
4. 若引入新程序集依赖，先评估对 `Assets/Game/Runtime/LGame.Game.asmdef` 引用方向和 `Assets/Game/Runtime/AssemblyInfo.cs` 的影响；不得让 `LGameFramework.Runtime` 反向引用 `LGame.Game`。
5. 涉及 Unity 资源或场景引用时，移动/修改 `SampleScene.unity` 中的入口对象必须保留脚本 GUID `7b4e3e7e7d124f7fbd73da5714341f38`，不手改 GUID。
6. 验收：在测试程序集补充最小真实调用链（`TryInit(host, out app)` → 断言新服务可用 → `Release()` → 断言字段置空与底层服务状态），覆盖正常启动、重复 `TryInit` 返回 `false`、非根 host 抛 `ArgumentException`、启动中途失败回滚、关闭阶段首个异常重抛且 `ExceptionService` 最后关闭。具体断言入口可参考 §4 既有用例；新增专用测试前需先明确归属模块并在索引中登记。

## 4. 测试与证据

本轮未运行任何测试或 Unity；以下为源码中存在的相关用例与静态检查，只作为入口定位，**不表示当前通过**。

| 场景 | 入口/断言 | 所属与源版本 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| AppMain 正常启动与配置冻结、Release 置空字段 | `QualityResourceConfigTests.ApplicationUsesTheSelectedStartupConfigurationAndStopsWhenEmpty`（经反射调用 internal `TryInit`，断言资源服务同实例、启动档位不被后续改档影响、`Release` 后 `Resources`/`Sessions` 为 null） | `Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs`，归 `game-settings`；基线 `08d90f7` | 源码静态阅读 | 未运行 |
| AppMain 装配下回收异常上报与关闭顺序 | `QualityResourceConfigTests.ApplicationReportsFrameAndShutdownErrorsBeforeClosingExceptionService`（`TryInit` 后验证宿主上的 `RecycleFrameDriver`、失败回收经 `ExceptionService` 上报，`Release` 后异常服务不再接收） | 同上 | 源码静态阅读 | 未运行 |
| 释放后复用单例重新初始化并清理旧池 | `QualityResourceConfigTests.ApplicationReusesServiceInstancesWhenInitializedAgain` | 同上 | 源码静态阅读 | 未运行 |
| 资源初始化失败不创建池节点 | `QualityResourceConfigTests.RejectsDuplicatePoolAddressesBeforeCreatingRoots`（直接调 `ResourceManager.Init`，不经 `AppMain`） | 同上 | 源码静态阅读 | 未运行 |
| FX 暂存根唯一、跨场景卸载保留、Release 后销毁；重复 `TryInit` 返回 false | `FxStagingStartupTests.AppOwnsOneInactiveFxStagingRootAcrossSceneUnloadAndClosesIt`（PlayMode） | `Assets/Game/Tests/PlayMode/FxStagingStartupTests.cs`，归 `game-views` | 源码静态阅读 | 未运行 |
| 帧末回收驱动仅在宿主 LateUpdate 生效 | `RecycleFrameDriverTests.PendingObjectIsNotBorrowableUntilUnityDrivesLateUpdate`（PlayMode） | `Assets/Game/Tests/PlayMode/RecycleFrameDriverTests.cs` | 源码静态阅读 | 未运行 |
| 静态契约：meta/GUID、程序集引用方向、`AppMain.cs.meta` GUID | `python3 Tools/validate_framework.py` | 仓库脚本；仅静态检查，不等于 Unity 编译或运行 | 源码静态阅读 | 未运行（本轮无 shell） |

精确缺口（`MODULES.json` 中本模块 `testPaths` 为空）：
- 没有本模块专属测试：`UnityAppEntry` 本身无任何测试覆盖（`Awake` 启动/失败销毁组件、`DontDestroyOnLoad`、`Update`/`LateUpdate`/`OnApplicationQuit` 的 `DrivesApplication` 门控、重复入口行为、`OnDestroy` 仅清 `currentEntry` 不释放）。
- 未覆盖 `TryInit` 对 `null`/非根 `Transform` 抛 `ArgumentException`、以及已初始化时带非法 host 仍返回 `false` 的分支。
- 未覆盖 `Initialize` 中途失败触发 `ReleaseServices(startupError)` 的回滚与异常保留路径。
- 未覆盖运行期 `Release()` 中某服务关闭抛异常时“继续关闭其余服务、首异常最后重抛、后续异常先报告再关闭异常服务”的聚合路径（既有异常用例只覆盖回收失败上报，不覆盖关闭异常聚合）。
- 未在真实 Player、真实 Addressables/Bundle 或完整场景启动流程中验证 `AppMain`（现有用例均为 EditMode 或 PlayMode 测试宿主）。

## 5. 已知限制、未验证项与下一步

- 命名空间：`AppMain` 仍在全局命名空间，与 [CSharpStyle](../../Standards/CSharpStyle.md) 的新代码命名空间约定不同；该状态已被记录为暂不迁移，本次不调整。
- `SessionManager` 由 `AppMain` 以 `addressResolver = null` 构造，表现地址校验开关尚未接入启动配置；纯逻辑会话可用，`RequestView` 需要解析器时会在实体模块侧失败（见 [实体地址交接](../../Entities/entity-view-address-and-swap-handoff.md)）。是否以及如何在 `AppMain` 注入解析器仍是待确认决策。
- 启动配置无预热池、未加载任何游戏资源；Loading 与更新检查顺序仅在 [工程规范 §3](../../Standards/ProjectConventions.md) 中描述，未实现。
- `UnityAppEntry.OnDestroy` 不清空或释放 `AppMain`：若入口对象在运行中被销毁而未经 `OnApplicationQuit`，`AppMain` 会保留已初始化服务但失去帧驱动（`currentEntry` 为 null，`DrivesApplication` 恒为 false）。这是当前代码事实，是否需要补关闭路径需项目确认。
- `ExceptionService.Init()` 位于 `Initialize` 的 `try` 之外，若该调用失败不进入回滚；实际是否可能失败取决于异常服务实现。
- 索引缺口（由协调者更新，不在本任务修改）：`MODULES.json` 中本模块 `docsPaths`、`testPaths` 仍为空，`MODULES.md` 对应行仍标“无独立模块文档”；需要将 `Docs/Engineering/Modules/Bootstrap.md` 纳入 `docsPaths`，并单独决定是否为 `UnityAppEntry`/启动回滚建立模块专属测试。
- 下一步最小可验收任务：先补 `UnityAppEntry` 生命周期与 `AppMain` 失败回滚/关闭异常聚合的测试（PlayMode 覆盖 `OnApplicationQuit` 与场景入口），再在授权下评估地址解析器注入与 Loading/更新链衔接。以上均为建议，未获批准实施。

## 维护检查

- [x] 实际目录、类型、方法签名与源码一致（基线 `08d90f7`）；图中无虚构类型。
- [x] `MODULES.json` 的 `sourcePaths` 与现有文件一致；`docsPaths`/`testPaths` 缺口已在正文标明（索引由协调者更新）。
- [x] 文档、测试路径与未验证项已标明；未声称完整验收。
- [x] Mermaid 语法按源码名称人工核对；未在支持渲染的环境中实际预览（本轮无渲染/Unity 运行）。
