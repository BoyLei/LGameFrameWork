# Entities 模块（game-entities）

状态：legacy（[MODULES.json](../MODULES.json)）· 负责人：待指定 · 基线：Mac HEAD `08d90f7`（用户给定）。本页是当前状态交接与补充导航；仅静态核对源码与现有文档，未运行 shell、Unity、测试或构建，未核对工作区差异，未在渲染器实际预览 Mermaid。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-entities` |
| 状态 | `legacy`；未达到完整模块验收门禁，不将历史或设计描述为当前通过 |
| 职责 | 逻辑实体生命周期、按 ID 管理实体与可选表现协调对象、玩家/AOI/场景内容会话作用域、实例地址解析、表现挂载/显隐/挂件与随身影视绑定；另含未接入的移动仲裁原型和空调度器 |
| 源码目录 | `Assets/Game/Runtime/Features/Entities/`：根级 `Entity*`、`EntityPresentation`、`ClientEntityIdAllocator`、`AoiVisibilityGroup`、`Fx*`；子目录 `Sessions/`、`Addressing/`、`Motion/`、`ViewScheduling/` |
| 程序集 | 无独立 asmdef；编入 `LGame.Game`（[LGame.Game.asmdef](../../../Assets/Game/Runtime/LGame.Game.asmdef)，归属 `game-bootstrap`），引用 `LGameFramework.Runtime`（`framework-core`）与 `AddressableResources.Runtime`（`framework-resource`） |
| 配置/资源 | 模块无专属场景或 Prefab；[EntityViewAddresses.Generated.cs](../../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddresses.Generated.cs) 为生成的空数组。`AppMain` 当前以 `addressResolver = null` 构造 `SessionManager`；正式 Addressables/Prefab 装配未核实 |
| 直接依赖 | `framework-core`、`framework-resource`、`game-views`（MODULES.json 声明）；`game-views` 在同一 `LGame.Game` 程序集内与本模块双向引用 |
| 现有文档 | 见下表；长历史不复制，仅在对应主题内链接 |
| 测试入口 | 见 §4；当前基线未运行 |

### 0.1 现有文档复用与边界

| 文档与精确入口 | 可复用内容 | 状态/注意 |
| --- | --- | --- |
| [factory-lifecycle.md](../../Entities/factory-lifecycle.md#创建和释放接口) · [释放链](../../Entities/factory-lifecycle.md#释放链) · [错误边界](../../Entities/factory-lifecycle.md#错误边界) | 工厂借还、释放顺序、回调重入、异常隔离契约 | 与当前工厂源码一致；本页不重复展开 |
| [factory-diagrams.md](../../Entities/factory-diagrams/factory-diagrams.md#实体类图) · [工厂类图](../../Entities/factory-diagrams/factory-diagrams.md#工厂类图) · [生命周期流程图](../../Entities/factory-diagrams/factory-diagrams.md#生命周期流程图) | 实体/表现类关系与创建、退役、帧末回收流程 | 类图与生命周期图可复用；[装备与特效类图](../../Entities/factory-diagrams/factory-diagrams.md#装备与特效类图)仅反映兼容入口/概念关系，未覆盖当前 `FxPlayer.Play(FxRequest)`、`FxHandle`、`Playback` 与 `EntityPresentation` 全签名，以本页 §1.2、§2.2 与源码为准 |
| [session-architecture.md](../../Entities/session-architecture.md#42-三类会话) · [关闭顺序](../../Entities/session-architecture.md#33-关闭顺序) · [接入点](../../Entities/session-architecture.md#6-接入点) | 三类会话作用域、关闭顺序、宿主接入边界 | 基础骨架准确；未覆盖当前共享 `FxPlayer`、`TryGetPresentation`、`GetSceneWorldFx` 的细节，由本页补充 |
| [entity-view-address-and-swap-handoff.md](../../Entities/entity-view-address-and-swap-handoff.md#3-关键契约) | `RequestView`、`ReleaseView`、地址/保底、`TryGetView` 与 `PrefabView` 回调契约 | 当前实现契约可复用；其验证数字与工作区记录属于历史 |
| [movement-sync.md](../../Entities/movement-sync.md#2-先读结论) · [代码地图](../../Entities/movement-sync.md#3-代码地图) · [M4 架构图](../../Entities/movement-sync.md#m4-架构图) · [M4 类图](../../Entities/movement-sync.md#m4-类图) | 移动同步原型规则、代码地图、结构图、S01–S19 场景 | 已迁入但未接入 `EntitySession`/`AppMain`；当前由 EditMode 测试独立装配 |
| [README.md](../../Entities/README.md#当前实现) · [验证记录](../../Entities/README.md#验证记录) | 持续交接入口与历史证据索引 | 包含多轮历史叙述、旧类型名和旧计数，不把历史通过当当前结果 |
| [entity-view-driving-handoff.md](../../Entities/entity-view-driving-handoff.md#2-当前状态) · [entity-view-driving-design.md](../../Entities/entity-view-driving-design.md) · [entity-view-driving-implementation-plan.md](../../Entities/entity-view-driving-implementation-plan.md) | 表现驱动/移动集成的设计与计划 | 设计/计划状态，未接入；不是已验收实现 |
| [session-change-log.md](../../Entities/session-change-log.md) · [unity-test-report.md](../../Entities/unity-test-report.md#实际执行结果) | 会话分层变更历史、移动场景历史测试报告 | 历史记录，不能证明当前基线已运行 |

## 1. 设计与边界

### 1.1 当前架构与边界

```mermaid
flowchart TB
    subgraph Host["宿主与业务（非本模块）"]
        AppMain["AppMain"]
        Business["业务玩法"]
    end

    subgraph Entities["game-entities"]
        Alloc["ClientEntityIdAllocator<br/>由业务宿主持有并共享"]
        SM["SessionManager<br/>Player / AOI / SceneContent + 共享 FxPlayer"]
        PS["PlayerSession"]
        AS["AoiSession"]
        SCS["SceneContentSession"]
        ES["EntitySession<br/>Create / Query / RequestView / Release"]
        EF["EntityFactory<br/>entitiesById + viewsById"]
        E["Entity"]
        EV["EntityView（internal）<br/>current / standby"]
        EP["EntityPresentation"]
        AR["EntityViewAddressResolver<br/>Catalog / FallbackTable"]
        Motion["Motion 原型（独立）<br/>MovementController / PathFollower / EntityMotion"]
        Scheduler["EntityViewScheduler<br/>空骨架（计划）"]
    end

    subgraph Deps["直接依赖"]
        Core["framework-core<br/>RecycleFactory / ExceptionService / FactoryBase"]
        Res["framework-resource<br/>ResourceManager"]
        Views["game-views<br/>ViewFactory / PrefabView / FxPlayer / ViewMonoComponent / ViewSocketMap"]
    end

    AppMain --> SM
    Business --> SM
    Business --> Alloc
    SM --> PS
    SM --> AS
    SM --> SCS
    SM --> Views
    PS --> ES
    AS --> ES
    SCS --> ES
    ES --> EF
    EF --> E
    EF --> EV
    EV --> AR
    EV --> EP
    EP --> Views
    ES --> Views
    EF --> Core
    ES --> Res
    Views --> Res
    Motion -.->|"未接入 EntitySession / AppMain"| ES
    Scheduler -.->|"未接入"| ES
```

- `EntityFactory` 持有两张私有表：`entitiesById` 每 ID 一个 `Entity`，`viewsById` 每 ID 0 或 1 个 `EntityView`；`EntitySession` 自己不保存表现索引。
- 每个 `EntitySession` 创建自己的 `EntityFactory` 与 `ViewFactory`，共用宿主传入的 `ResourceManager` 和 `RecycleFactory`；`SessionManager` 只持有一个共享 `FxPlayer`，不关闭资源服务或回收工厂。
- `AppMain`（非本模块）实际用 `new SessionManager(Resources, recycleFactory, null, null, fxStagingRoot.transform)` 装配：有共享 `FxPlayer` 与隐藏暂存根，但**没有地址解析器**。因此正式启动直接调用 `RequestView` 会因缺少 resolver 失败；业务/测试需在构造会话时注入 `EntityViewAddressResolver`。
- `Motion/*` 已迁入且自洽，但当前 `Entity`、`EntitySession`、`AppMain` 未引用；`EntityViewScheduler` 只有空类声明，属于计划，不是可调用实现。`game-aoi` 可通过 `SessionManager` 的 partial 扩展 C2 空间方法，该部分不属于本模块目录，见对应模块文档。

### 1.2 当前补充类图（现有工厂/移动类图之外）

详细实体/工厂 UML 复用 [工厂类图](../../Entities/factory-diagrams/factory-diagrams.md#工厂类图) 与 [M4 类图](../../Entities/movement-sync.md#m4-类图)。下图只补当前会话、表现与共享 FX 关系；`EntitySession.Create` 的图示省略泛型写法，完整签名见 §2。

```mermaid
classDiagram
    class SessionManager {
        +PlayerSession Player
        +FxPlayer Fx
        +SessionManager(ResourceManager resources, RecycleFactory recycleFactory, EntityViewAddressResolver addressResolver, bool pauseParticlesOutsideAoi)
        +AoiSession CreateAoiSession(long instanceId)
        +bool CloseAoiSession(long instanceId)
        +SceneContentSession CreateSceneContentSession(string sceneKey)
        +bool CloseSceneContentSession(string sceneKey)
        +bool TryGetEntity(long entityId, out Entity entity)
        +WorldSceneScope GetSceneWorldFx(SceneContentSession session, Scene unityScene)
        +void Close()
    }
    class EntitySession {
        +EntitySession(ResourceManager resources, RecycleFactory recycleFactory, EntityViewAddressResolver addressResolver, FxPlayer fx)
        +Create(long entityId, Vector3 position) TEntity
        +bool TryGet(long entityId, out Entity entity)
        +void RequestView(long entityId)
        +bool TryGetView(long entityId, out PrefabView view)
        +bool TryGetPresentation(long entityId, out EntityPresentation presentation)
        +bool ReleaseView(long entityId)
        +bool TryRelease(long entityId)
        +void Close()
    }
    class PlayerSession
    class AoiSession {
        +long InstanceId
        +bool SetViewAoiVisible(long entityId, bool visible)
    }
    class SceneContentSession {
        +string SceneKey
    }
    class EntityPresentation {
        +void SetVisibilityState(bool hidden, bool dead)
        +void SetWeapon(PrefabView preparedWeapon, string socketId)
        +FxHandle PlayFollowing(string address, double triggerTimeSeconds, FxPlaybackSettings playback, string socketId, bool stopWithPresentation, bool followVisibility, bool revealWhenHiddenSourceDies)
    }
    class EntityViewAddressResolver {
        +string Resolve(long entityId, Type entityType)
    }

    SessionManager *-- "1" PlayerSession
    SessionManager *-- "0..*" AoiSession
    SessionManager *-- "0..*" SceneContentSession
    SessionManager *-- "1" FxPlayer : 共享播放器
    PlayerSession --|> EntitySession
    AoiSession --|> EntitySession
    SceneContentSession --|> EntitySession
    EntitySession *-- "1" EntityFactory
    EntitySession *-- "1" ViewFactory
    EntitySession --> EntityViewAddressResolver : RequestView 选址
    EntitySession ..> EntityPresentation : TryGetPresentation 创建
    AoiSession ..> EntityPresentation : SetViewAoiVisible
    EntityFactory --> "0..*" Entity : entitiesById
    EntityFactory --> "0..*" EntityView : viewsById（每 ID 至多 1 个）
    EntityView --> "0..1" EntityPresentation : 两槽切换同步通知
    EntityPresentation --> "0..1" PrefabView : 借还武器
    EntityPresentation --> FxPlayer : Play / Stop
    EntityPresentation ..> ViewSocketMap : 槽点查找
```

### 1.3 表现请求、失败与退出流程

完整工厂创建/回收状态机复用 [生命周期流程图](../../Entities/factory-diagrams/factory-diagrams.md#生命周期流程图)；下面只展开当前 `RequestView` 到表现及失败分支。地址/换装的文字契约见 [地址交接 §3](../../Entities/entity-view-address-and-swap-handoff.md#3-关键契约)。

```mermaid
sequenceDiagram
    participant B as 业务
    participant S as EntitySession
    participant F as EntityFactory
    participant V as EntityView
    participant R as EntityViewAddressResolver
    participant VF as ViewFactory
    participant P as PrefabView

    B->>S: RequestView(entityId)
    S->>S: EnsureOpen()
    S->>F: GetOrCreateView(entityId, ...)
    alt 实体不活动
        F-->>S: InvalidOperationException
    else 首次请求表现
        F->>V: Borrow + Initialize + 登记 viewsById
    else 已有协调对象
        F-->>S: 返回现有 EntityView
    end
    S->>V: HasView 为 true 时拒绝重复请求
    S->>V: RequestModel(entity.Position)
    V->>R: Resolve(entityId, entity.GetType())
    R-->>V: 当前地址，或抛异常
    V->>VF: standby 为空时 Create PrefabView
    V->>P: LoadHidden(address, position, ready, failed)
    alt 同步抛出
        V->>V: HandleStandbyFailed / ReleaseAndReport
        S->>F: 仅 !HasView 时 ReleaseView(id, expected)
        S-->>B: 重抛原异常，清理错误上报
    else 异步成功且仍匹配最新目标
        P-->>V: ready
        V->>V: SwitchToStandby，迁移挂件并交换两槽
        Note over V: TryGetView 仅在绑定成功后返回 true
    else 异步失败
        P-->>V: failed
        V->>V: 释放失败模型；无 current 时标记 initialModelFailed
        Note over V: 逻辑实体保留；仅两槽均空时标记 initialModelFailed，可再次 RequestView
    end
    B->>S: ReleaseView(entityId)
    S->>F: ReleaseView(entityId)
    F->>F: 从 viewsById 摘下旧协调对象
    F->>V: ReleaseObject → ReleaseInFactory
    V->>V: 关闭 Presentation，归还 standby 与 current
    Note over B,F: Entity 保留，同一 ID 可再次 RequestView
    B->>S: TryRelease(entityId)
    S->>F: Release(entity)
    F->>F: 摘 entitiesById 与 viewsById，再调用 Entity.OnRelease
    F->>V: 按已摘下的旧引用关闭旧表现
    Note over B,V: 实体清理失败仍尝试关闭旧 View；首错重抛
```

### 1.4 状态边界：实际、未集成与计划

| 状态 | 内容 | 证据/边界 |
| --- | --- | --- |
| 当前实际实现 | `Entity`/`EntityFactory`/`EntitySession`、三类会话与 `SessionManager`、`ClientEntityIdAllocator`、地址解析、`EntityView` 双槽、`EntityPresentation`、Aoi/FX 显隐与槽点绑定 | 见 §2 源码；`AppMain` 已装配会话但 resolver 为 null |
| 已迁入、未集成 | `Motion/*`：`EntityMotion`、`MovementController`、`PathFollower`、`ServerCorrectionBuffer`、`Vec3`、地形/视觉接口与快照 | 当前由 `Assets/Game/Tests/EditMode/MovementArbitration/` 独立装配；生产实体/会话/启动未引用 |
| 空骨架/未实现 | `EntityViewScheduler` 空类；无公开换模/技能触发入口；无正式外观配置源、JSON/二进制地址清单与 `AppMain` 地址校验开关 | 不把设计文档中的调度器、技能变身、场景根策略当作现成 API |
| 历史/设计材料 | `README.md` 旧轮次数字、`session-change-log.md`、`entity-view-driving-*`、历史 PlayMode 记录 | 仅作背景与证据索引，不代表当前基线通过 |

## 2. 接口契约（当前真实实现）

### 2.1 实体、ID 与会话

| 类型/入口 | 实际签名与行为 |
| --- | --- |
| [Entity](../../../Assets/Game/Runtime/Features/Entities/Entity.cs) | 抽象基类，继承 `FactoryObject`。`long EntityId { get; }`、`Vector3 Position { get; }`；`protected virtual void OnCreate()`、`protected abstract void OnRelease()`。`Initialize(id, position)` 写入 ID/位置后调用 `OnCreate`，由工厂在成功后登记。`ReleaseInFactory` 执行一次 `OnRelease`，期间仍可读原 ID/位置，`finally` 清零字段；清理失败由基类隔离，不回到可复用库存。业务不得在 `OnCreate`/`OnRelease` 内创建实体（[P3D003](../../Entities/recycle-lint.md#实体钩子创建限制)）。 |
| [EntityFactory](../../../Assets/Game/Runtime/Features/Entities/EntityFactory.cs) | `EntityFactory(RecycleFactory)`；`TEntity Create<TEntity>(long entityId, Vector3 position) where TEntity : Entity, new()`；`bool TryGet<TEntity>(long entityId, out TEntity entity)`；`bool Release(Entity entity)`；`int ActiveCount`。`Create` 在借出前拒绝 `0` 和重复活动 ID，正负 ID 原样保留；`OnCreate` 抛错时回滚并保留原异常，回滚清理错误上报。`Release` 对空值、已退役、非本工厂/非同一实例返回 false；成功时先摘两张表的旧记录，再 `OnRelease`，之后仍关闭已摘下的旧 `EntityView`；实体清理失败也继续关旧表现。内部方法负责借出/查找/摘除 `EntityView`，其中 `ReleaseView(id, expected)` 只在仍匹配期望对象时归还空协调对象。 |
| [EntitySession](../../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) | `EntitySession(ResourceManager resources, RecycleFactory recycleFactory, EntityViewAddressResolver addressResolver = null, FxPlayer fx = null)`；`Create<TEntity>(long, Vector3)`；`TryGet(long, out Entity)` / `TryGet<TEntity>(long, out TEntity)`；`void RequestView(long entityId)`；`bool TryGetView(long entityId, out PrefabView view)`；`bool TryGetPresentation(long entityId, out EntityPresentation presentation)`；`bool ReleaseView(long entityId)`；`bool TryRelease(long entityId)`；`void Close()`。只在 Unity 主线程使用；不生成 ID。`RequestView` 只创建唯一主表现，成功返回前不保证模型已绑定；`TryGetView` 仅返回已绑定 `current`，初始加载或待替换时可能为 false。`TryGetPresentation` 在存在未结束 `EntityView` 且实体仍活动时惰性创建或返回当前 `EntityPresentation`；没有表现协调对象时返回 false。`ReleaseView` 保留实体，`TryRelease` 同时退役逻辑实体并关闭旧表现。`Close` 幂等：先拒绝新请求，使用 `ArrayPool<long>` 生成 ID 快照逐个 `TryRelease`，会话级异常逐个上报，`finally` 归还数组并 `views.Close()`。 |
| [ClientEntityIdAllocator](../../../Assets/Game/Runtime/Features/Entities/ClientEntityIdAllocator.cs) | `long Allocate()`。从 `-1` 连续递减；`long.MinValue` 返回后把内部状态置 `0`，下一次调用抛 `InvalidOperationException`，不回绕到 0 或正数。无重置/回收接口，也不是全局静态；由业务宿主创建并在同一实体索引的本地创建中共享，会话与工厂不持有它。 |
| [SessionManager](../../../Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs) | 公开构造 `SessionManager(ResourceManager resources, RecycleFactory recycleFactory, EntityViewAddressResolver addressResolver = null, bool pauseParticlesOutsideAoi = true)`；属性 `PlayerSession Player`、`FxPlayer Fx`；`CreateAoiSession(long instanceId)`、`TryGetAoiSession`、`CloseAoiSession`；`CreateSceneContentSession(string sceneKey)`、`TryGetSceneContentSession`、`CloseSceneContentSession`；`TryGetEntity(long, out Entity)`；`FxPlayer.WorldSceneScope GetSceneWorldFx(SceneContentSession session, Scene unityScene)`；`void Close()`。`CreateAoiSession` 拒绝重复实例/0；`CreateSceneContentSession` 拒绝空或空白 key/重复 key。`TryGetEntity` 依次查玩家、全部 AOI、全部场景内容，依赖调用方保证全局 ID 唯一。`GetSceneWorldFx` 只接受当前场景内容会话并返回绑定该 Scene 的 world FX scope；同一会话再次绑定不同 Scene 抛 `InvalidOperationException`。`Close` 幂等，顺序为场景内容会话（含各自 world FX scope）→ AOI 会话（含空间上下文清理）→ 玩家会话，最后 `finally` 关闭共享 `FxPlayer`；不关闭宿主的 `ResourceManager`、`RecycleFactory`。 |
| 三类会话 | [PlayerSession](../../../Assets/Game/Runtime/Features/Entities/Sessions/PlayerSession.cs) 常驻玩家，无 scope key；[AoiSession](../../../Assets/Game/Runtime/Features/Entities/Sessions/AoiSession.cs) 持有 `long InstanceId`，提供 `bool SetViewAoiVisible(long entityId, bool visible)`；[SceneContentSession](../../../Assets/Game/Runtime/Features/Entities/Sessions/SceneContentSession.cs) 持有 `string SceneKey`。`SetViewAoiVisible` 复用 `TryGetPresentation`：存在可用表现协调对象时会创建/取得 `EntityPresentation` 并设置其 AOI 可见性，成功返回 true；没有表现协调对象或实体不活动时返回 false，且不因此创建 `EntityView`。 |

### 2.2 地址、表现、挂件与 FX

| 入口 | 实际签名与行为 |
| --- | --- |
| [EntityViewAddressResolver](../../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressResolver.cs) | `EntityViewAddressResolver(Func<long, string> getCurrentAddress, EntityViewAddressCatalog catalog = null, EntityViewFallbackTable fallbacks = null)`；`string Resolve(long entityId, Type entityType)`。`getCurrentAddress` 必须按实例 ID 同步只读返回当前模型地址；空/空白抛 `InvalidOperationException`。`catalog` 为空或 `IsEnabled == false` 时直接返回当前地址；启用时要求命中，否则按 `entityType` 精确查保底且保底也必须在 catalog 内，再失败抛 `InvalidOperationException`（含类型名与请求地址）。不预取或缓存地址。 |
| [EntityViewAddressCatalog](../../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressCatalog.cs) / [EntityViewFallbackTable](../../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewFallbackTable.cs) | `EntityViewAddressCatalog(bool isEnabled, IEnumerable<string> addresses)`：`IsEnabled`、`bool Contains(string address)`；大小写敏感（`StringComparer.Ordinal`），关闭时恒 true，启用时空地址不命中。`EntityViewFallbackTable`：`Register<TEntity>(string address) where TEntity : Entity`、`Register(Type entityType, string address)`、`TryGet(Type entityType, out string address)`；重复登记覆盖，仅精确具体类型，不向基类回溯。 |
| [EntityViewAddresses.Generated.cs](../../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddresses.Generated.cs) | `public static readonly string[] All`，当前为空数组。编辑器生成器位于 [EntityViewAddressCatalogBuilder.cs](../../../Assets/Game/Editor/Addressing/EntityViewAddressCatalogBuilder.cs)，菜单 `Tools/Entities/Rebuild View Address Catalog` 写入该文件；当前 `AppMain` 未据此开启校验。 |
| [EntityPresentation](../../../Assets/Game/Runtime/Features/Entities/EntityPresentation.cs) | 仅通过 `EntitySession.TryGetPresentation` 取得；随所属 `EntityView` 释放，不能独立长期持有。公开方法：`void SetVisibilityState(bool hidden, bool dead)`（闭环 no-op；更新模型 Renderer 与 FX 显隐状态）；`void SetWeapon(PrefabView preparedWeapon, string socketId)`（接收独占借用的已准备武器；传 null 归还旧武器；关闭或非法参数抛异常；替换时通过原 `Owner.ReleaseAndReport` 归还旧武器）；`FxHandle PlayFollowing(string, double, FxPlaybackSettings, string socketId, bool stopWithPresentation = false, bool followVisibility = false, bool revealWhenHiddenSourceDies = false)`；`FxHandle PlayFollowing(string, double, FxPlaybackSettings, FxFollowingPlacement placement, EntityPresentation caster = null, string casterSocketId = null, Transform camera = null, bool stopWithPresentation = false, bool followVisibility = false, bool revealWhenHiddenSourceDies = false)`；`FxHandle PlayFollowingWithVisibility(string, double, FxPlaybackSettings, FxFollowingPlacement placement, FxVisibilitySettings visibility, EntityPresentation caster = null, string casterSocketId = null, Transform camera = null, bool stopWithPresentation = false)`。后两者共享同一 `FxPlayer` 和宿主绑定：关闭或无 `Fx`、未初始化 placement、跨运行上下文显隐源/非法相机参数会抛异常；`stopWithPresentation && handle.IsValid` 时登记结束观察并在表现关闭时停止，否则句柄由调用方停止。`EntityPresentation.Close` 归还武器、移除显隐/槽点并清理本次拥有的 FX，再解除表现根与模型的亲缘；主模型两槽由 `EntityView` 归还。 |
| 共享 FX / 场景范围 | `SessionManager.Fx` 为 `game-views` 的 `FxPlayer`；当前实际入口为 `Play(FxRequest)`、`Stop(FxHandle, FxStopMode)`、兼容包装 `PlayAt`/`PlayFollowing`/`Stop(FxInstance)`。同一 `SessionManager` 的 Player/AOI/SceneContent 与挂件共享一个播放器；`GetSceneWorldFx` 返回的 `WorldSceneScope` 负责固定世界 FX 的场景生命周期，在场景卸载或 scope/session 关闭时停止其登记句柄。跨模块入口和生命周期细节见 [factory-diagrams 的跟随流程](../../Entities/factory-diagrams/factory-diagrams.md#装备跟随特效与换模流程) 及 `game-views` 模块。 |

### 2.3 运动仲裁原型（独立，未接入）

公开入口集中在 [Motion 目录](../../../Assets/Game/Runtime/Features/Entities/Motion/)：`MovementController(EntityMotion, ITerrainHeightProvider)` 提供 `Initialize(Vec3)`、`OnServerPosition`、`OnStrongSync`、`OnPathPoints`、`OnPathIndex`、`OnSkillCast`、`RequestDisplacement`、`SetLocked`、`SetJoystickInput`、`Tick(float)`、`Reset()`、`AttachVisualSink`、`Subscribe`/`Unsubscribe`、`GetSnapshot()`；`EntityMotion` 对外只读 `ServerPosition`、`ClientPosition`、`LastSkillOrigin`、`MoveMode` 等，写 `ClientPosition` 受私有写者令牌约束；`PathFollower` 提供路径合并/预览/索引/推进；`ServerCorrectionBuffer` 保存挂起期间的权威输入与位移队列。规则、状态与不变量统一复用 [movement-sync.md](../../Entities/movement-sync.md#2-先读结论)，不在本页重画。当前没有生产地形 provider（测试使用 `AnalyticTerrain`），也没有与 `EntitySession` 的消息/表现接线。

## 3. 失败路径与所有权速查

| 场景 | 实际行为 |
| --- | --- |
| 创建非法 ID、重复 ID、`OnCreate` 失败 | 借出前校验 `0`/重复；失败不登记索引，回滚本次借用并保留原创建异常；回滚清理错误只上报，清理失败对象隔离不复用。若 `OnCreate` 内关闭会话，外层 `Create` 释放已登记实体并抛 `InvalidOperationException`。 |
| 创建/退役重入 | 退役先摘 `entitiesById` 与 `viewsById`，再调用 `OnRelease`，旧表现按摘下的引用关闭；回调中同 ID 重建不会接管旧表现。钩子内禁止创建实体，静态检查见 [recycle-lint.md](../../Entities/recycle-lint.md#实体钩子创建限制)。 |
| `RequestView` 同步失败 | 无 resolver、地址为空、地址清单未命中且无可用保底、非法来源都会在创建 View 前抛错；若已借出空 `EntityView`，仅当 `!HasView` 时按期望引用归还并上报清理次错，原异常重抛；逻辑实体保留。 |
| `RequestView` 异步加载/绑定失败 | 释放失败模型；若当前没有可用的 `current` 根（`current` 与 `standby` 均空），标记首次模型加载失败并通知已有表现，此时可再次公开 `RequestView`；已有旧模型时保留旧模型，协调对象和实体保留，但 `EntityView.HasView` 仍为 true，再次 `EntitySession.RequestView` 会因重复请求抛 `InvalidOperationException`，只能走内部 `RequestModel`（当前无公开换模触发入口）。 |
| `ReleaseView` / `TryRelease` / `Close` 清理失败 | `ViewFactory` 先摘活动记录，再让对象释放并逐个尝试全部凭证；对象自身清理失败进入隔离队列，仍处理关联资源。`TryRelease` 实体清理失败时仍尝试关闭旧表现，保留首个异常并报告次错；`Close` 逐个捕获并上报，继续处理剩余实体，最后 `finally` `views.Close()`。 |
| 表现切换/关闭 | 新模型绑定成功且仍为目标后才交换两槽；旧 `current` 隐藏成 `standby`，不立即归还。旧表现关闭/退出先关闭 `EntityPresentation`（武器、拥有 FX、槽点、表现根），再尝试归还 `standby` 与 `current`；首个清理错误保留，后续错误上报。失败模型不替换现有 `current`。 |
| `SessionManager.Close` | 先关闭场景内容会话和其 world FX，再关闭 AOI 会话及空间上下文，再关闭玩家会话，`finally` 关闭共享 `FxPlayer`；不关闭资源/回收服务。C2/WorldSpatial 的额外关闭前提由 `game-aoi` partial 处理，不在本模块目录内。 |

## 4. 扩展方式：新增一种业务实体及表现

1. **新增实体类型（业务模块，不在 Entities 核心内）**：创建继承 `Entity` 的具体类，在 `OnCreate` 建立本实体业务状态/查询配置，在 `OnRelease` 立即解除订阅与业务活动；不要在钩子里创建实体。例：
   ```csharp
   public sealed class TrainingDummyEntity : Entity
   {
       protected override void OnCreate() { }
       protected override void OnRelease() { }
   }
   ```
2. **提供实例地址源**：业务宿主/配置侧实现 `Func<long, string>`，按实体 ID 同步返回当前模型地址，不加载资源、不回调会话。构造 `new EntityViewAddressResolver(getCurrentAddress, catalog, fallbacks)` 并传入 `SessionManager` 或独立 `EntitySession`。若启用 `EntityViewAddressCatalog`，地址必须在清单中；当前 `EntityViewAddresses.All` 为空，启用前需先补齐 Addressables 条目并运行菜单 `Tools/Entities/Rebuild View Address Catalog`，否则请求会按“无可用地址”同步失败。
3. **创建与显形**：宿主共享一个 `ClientEntityIdAllocator` 分配本地负数 ID，或接收服务器最终 ID；让实体由所属会话创建，再在进入视野时显式请求表现：
   ```csharp
   var resolver = new EntityViewAddressResolver(id => currentAddressById[id]);
   var sessions = new SessionManager(resources, recycleFactory, resolver);
   var aoi = sessions.CreateAoiSession(instanceId);
   long id = allocator.Allocate(); // 同一实体索引共享同一分配器；服务器 ID 则直接传入
   var entity = aoi.Create<TrainingDummyEntity>(id, position);
   aoi.RequestView(id); // 异步期间 TryGetView 可能为 false；失败不退役实体
   if (aoi.TryGetPresentation(id, out EntityPresentation presentation))
   {
       presentation.SetVisibilityState(hidden: false, dead: false);
   }
   // 退出视野只调用 aoi.ReleaseView(id)；服务器移除实体时才调用 aoi.TryRelease(id)
   ```
4. **资源与所有权**：新 Prefab 放于资源规范指定目录并录入 Addressables；`PrefabView.LoadBound` 会在实例根按需补 `ViewMonoComponent`，需要挂点的模型提供 `ViewSocketMap`（缺槽点回退到模型根并告警）。武器必须由调用方准备为存活的 `PrefabView` 并交给 `SetWeapon` 独占借用；跟随 FX 通过 `EntityPresentation.PlayFollowing*` 播放，只有显式 `stopWithPresentation` 才由表现关闭时停止。不要重复释放已交托管的模型或手改 GUID/资源引用。
5. **验收**：最小真实链路要验证 `Create` → `RequestView`（同步选址与异步加载）→ 绑定后 `TryGetView`/`TryGetPresentation` → `ReleaseView` 保留实体并允许同 ID 再请求 → `TryRelease` 关闭旧表现且清理唯一；边界覆盖重复 `RequestView`、非法 ID、缺失地址、重新进出视野取最新地址；失败路径覆盖同步选址抛错、异步加载失败保留空模型并可再次 `RequestView`、有旧模型时保留旧模型（不重复公开请求）、清理失败隔离。EditMode 参考 `EntitySessionLifecycleTests.cs`、`EntityFactoryTests.cs`、`EntityViewAddressTests.cs`；真实 Prefab/资源时序放入 `Assets/Game/Tests/PlayMode/EntitySessionTests*.cs` 执行。当前基线未运行这些用例。

## 5. 测试与证据

| 测试入口（实际路径） | 覆盖范围 | 当前状态与证据边界 |
| --- | --- | --- |
| [ClientEntityIdAllocatorTests.cs](../../../Assets/Game/Tests/EditMode/ClientEntityIdAllocatorTests.cs) | 本地负数 ID 连续分配；耗尽边界不回绕 | 源码存在；历史通过记录见 [README.md#验证记录](../../Entities/README.md#验证记录)；本轮未运行 |
| [EntityFactoryTests.cs](../../../Assets/Game/Tests/EditMode/EntityFactoryTests.cs) | 具体类型借还、正负显式 ID、重复/零 ID、初始化失败与清理隔离、OnRelease 读取原身份、关闭重入、按类型复用与帧末队列 | 源码存在；历史记录不覆盖本轮源码；本轮未运行 |
| [EntitySessionLifecycleTests.cs](../../../Assets/Game/Tests/EditMode/EntitySessionLifecycleTests.cs) | 创建/查询/退役、重复与无 View 请求、地址缺失与逻辑会话拒绝、`ReleaseView` 保留实体、`OnCreate` 关闭会话回滚、`Close` 异常/重入/幂等、`TryRelease` 首错与旧 View 清理 | 源码存在；部分历史结果见 [README.md#验证记录](../../Entities/README.md#验证记录)；本轮未运行 |
| [EntityViewAddressTests.cs](../../../Assets/Game/Tests/EditMode/EntityViewAddressTests.cs) | 按实例读取当前地址、类型保底、主/保底均缺失抛错、关闭校验、主地址命中 | 源码存在；当前基线未运行 |
| [SessionManagerTests.cs](../../../Assets/Game/Tests/EditMode/SessionManagerTests.cs) | 分作用域创建/重复 key、跨会话按全局 ID 查询、关闭场景保留玩家/AOI、幂等关闭 | 源码存在；当前基线未运行 |
| [MovementArbitrationScenarioTests.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/MovementArbitrationScenarioTests.cs) 与同目录 `S01`–`S19`、`ScenarioRunner`、`TestMotionRig`、`AnalyticTerrain` | `AllScenariosPass` 运行 S01–S19 场景（`S10BulletDestroy` 归 `game-bullets` 模块，但由该汇总入口一起运行）；另有锁定/pending、强同步、路径后缀等定向用例，源码可见 9 个 NUnit 用例 | `movement-sync.md` 顶部记录 2026-12-12 EditMode 定向 9/9；[unity-test-report.md#实际执行结果](../../Entities/unity-test-report.md#实际执行结果) 记录 2026-12-09 的 19 场景通过（当时 pass=1）；均为历史，本轮未运行 |
| [EntitySessionTests.cs](../../../Assets/Game/Tests/PlayMode/EntitySessionTests.cs) 及 `EntitySessionTests.Retirement.cs`、`.FxStagingBindings.cs`、`.FxFollowingEntry.cs`、`.FxPresentationFixes.cs`、`.FxStagingFlow.cs`、`.FxIntegration.cs`、`.FxWorldScene.cs`、`.FxResourceDelivery.cs` | 真实 Prefab 绑定/回收、迟到结果、取消与重入、双槽换模、场景世界 FX scope、表现武器与跟随 FX、AOI 显隐与暂存表现 | 源码存在，属于 MODULES.json 的 PlayMode `EntitySessionTests*.cs`；**当前基线未有通过证据，本轮未运行**；历史文字记录不能当成本基线验收 |

**验证缺口**：本轮没有运行任何测试、Unity Editor 或构建；没有当前 HEAD 的 EditMode/PlayMode/Player/Addressables/Bundle 结果；没有 `EntityViewScheduler`、正式地形 provider、真实网络/AOI 消息和性能/GC 的验证；`EntityViewAddresses.All` 为空，地址校验启用策略尚未在生产装配。历史测试证据仅可按对应版本参考。

## 6. 已知限制与下一步

- `AppMain` 的 `SessionManager` resolver 仍为 `null`，正式玩法没有怪物/玩家实体装配、外观数据源和模型地址配置；直接请求表现会失败，而不是猜测地址。
- `EntityViewScheduler` 只有空类，尚未实现优先级/预算/取消/可见性调度；`EntityView` 的两槽换模只有内部 `RequestModel`，没有面向技能、变身或实体消息的公开触发入口；相关设计见 [实体与表现驱动交接](../../Entities/entity-view-driving-handoff.md#2-当前状态)，属于待接入设计。
- `Motion/*` 未接入实体、会话或启动流程；服务器协议字段、锁/技能来源、地形 provider、与 `ViewSync`/`PrefabView` 的生产接线仍缺失。当前不宣称真实网络同步或零 GC。
- `SessionManager` 的视图根策略、`DontDestroyOnLoad`、场景根切换与跨会话实体转移仍未统一实现；`GetSceneWorldFx` 绑定一个场景，跨场景/重复 key 有明确拒绝路径。
- 当前基线缺少 Unity 侧实测与资源集成证据；接手后先核对工作区与基线变化，再按任务范围运行定向测试。不要把本页列出的计划项（调度器、变身、配置表、服务端同步）当作已授权或已实现。
