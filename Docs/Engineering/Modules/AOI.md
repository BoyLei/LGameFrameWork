# AOI 与 C2 空间会话（game-aoi）

> 状态：`legacy`（按 [MODULES.json](../MODULES.json)）。本页只记录基线 `08d90f7`（Mac checkout）下源码的当前实现、契约与缺口；历史方案与历史验证保留在原文档，不当作当前结论。本轮只读代码与文档，未运行 Unity、测试或网络。

## 1. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-aoi` |
| 状态 / 负责人 | `legacy` / 待指定 |
| 基线 | 任务给定 HEAD `08d90f7`（非运行证据） |
| 职责 | 提供独立 AOI 分类器 `AoiManager`，以及把业务实体/场景/位置写入 WorldSpatial 逻辑世界的 C2 业务桥（`C2SpatialSession` 与 `SessionManager` partial）。不负责业务实体或表现创建、网络/AOI 协议、静态烘焙生产、资源预取或视图显隐。 |
| 源码目录 | `Assets/Game/Runtime/Features/AOI/`：`AoiManager.cs`、`C2SpatialSession.cs`、`C2SpatialSession.Static.cs`、`C2SpatialSessionManager.cs`、`C2SpatialSettings.cs`、`C2SpatialTickReceipt.cs`、`C2StaticScenePackage.cs`；无局部 asmdef |
| 程序集 | 编入 `LGame.Game`（[LGame.Game.asmdef](../../../Assets/Game/Runtime/LGame.Game.asmdef)）；外部预编译 DLL 位于 `Assets/Plugins/WorldSpatialC2/WorldSpatial.*.dll`（仓库无源码，未写入 asmdef 引用列表） |
| 配置 / 资源 | 无配置资产、Prefab、Scene、Addressables；`C2SpatialSettings` 由调用方构造传值，无生产配置来源 |
| 直接依赖 | `MODULES.json`：`game-entities`（partial `SessionManager`、`AoiSession`/`Entity`）；外部：`WorldSpatial.V1.*` 预编译程序集 |
| 现有文档 | [client-aoi-v1 交接](../../Entities/client-aoi-v1/next-round.md)、[module-plan](../../Entities/client-aoi-v1/module-plan.md#goal-and-scope)、[module-changes](../../Entities/client-aoi-v1/module-changes.md#changes)、[module-review](../../Entities/client-aoi-v1/module-review.md#review)、[module-tests](../../Entities/client-aoi-v1/module-tests.md#mac-原工程真实-unity)；业务会话上下文见[会话分层](../../Entities/session-architecture.md#2-类型与职责)与[关闭顺序](../../Entities/session-architecture.md#33-关闭顺序)。v1 文档仅覆盖早期 `AoiManager`/`ClientAoiTests`，不包含当前 `C2SpatialSession*` 与场景桥契约。 |
| 测试入口 | [ClientAoiTests.cs](../../../Assets/Game/Tests/EditMode/ClientAoiTests.cs)（11 个 `[Test]`）；[C2SpatialSessionTests.cs](../../../Assets/Game/Tests/EditMode/C2SpatialSessionTests.cs)（3 个 `[Test]`） |

## 2. 总体架构与边界

```mermaid
flowchart LR
    subgraph Entities["game-entities（LGame.Game）"]
        SM["SessionManager"]
        AS["AoiSession / Entity<br/>RequestView / ReleaseView / SetViewAoiVisible"]
        SCS["SceneContentSession"]
    end
    subgraph AOI["game-aoi（LGame.Game）"]
        Partial["SessionManager partial<br/>C2SpatialSessionManager.cs"]
        Bridge["C2SpatialSession<br/>（含 Static partial）"]
        Pkg["C2StaticScenePackage"]
        Mgr["AoiManager"]
    end
    subgraph Core["WorldSpatial.V1.*（预编译 DLL）"]
        Ctx["StaticHostContext / PublicAoiWorld<br/>WorldSession / Importer"]
    end
    Tests["EditMode 测试"]
    C["C 消费层 / 生产调用方<br/>（仓库未发现实现）"]

    SM --> Partial
    Partial -->|"CreateSpatialAoiSession / CreateSpatialSceneContentSession"| Bridge
    Partial --> SCS
    Bridge -->|"Create / Remove / SetPosition / SetShape / SetOrientation / InvalidateMotion / Tick / AbortPending / Dispose"| Ctx
    Pkg -->|"IStaticSceneData + StaticBakeManifest"| Bridge
    Bridge -->|"读取 Entity.Position；暴露 BusinessSession"| AS
    C -.->|"公开写入口；内部 Advance / FinishDelivery / 通知解析"| Bridge
    Tests --> Mgr
    Tests --> Bridge
    Tests --> Partial
```

- 同目录存在两条互不连接的事实路径：`AoiManager` 是独立分类器，仓库检索只命中自身与 `ClientAoiTests`；`C2SpatialSession` 通过 `SessionManager` partial 接入 `WorldSpatial` 核心，除 `SessionManager` 自身生命周期路径外，仓库内只有 `C2SpatialSessionTests` 驱动该桥。
- 桥只维护世界句柄与业务 ID/场景身份账本；不创建或释放业务实体、不调用 `AoiSession.RequestView/ReleaseView/SetViewAoiVisible`、不调用 FxPlayer/资源服务。业务关闭、表现显隐与预取由调用方负责。
- `WorldSpatial.V1.*` 只有 DLL，没有库内源码；其线程、校验、内部异常语义只能从调用点与测试反推，不能由本页证明。

## 3. 实际类关系

### 3.1 C2 空间桥与 SessionManager 扩展

```mermaid
classDiagram
    class C2SpatialSession {
        +long InstanceId
        +AoiSession BusinessSession
        +WorldSession Owner
        +long PublishedVersion
        +long NowTick
        +long TicksPerSecond
        +bool TryRegisterEntity(long entityId, ShapeConfig shape, out EntityHandle handle)
        +WriteStatus UnregisterEntity(EntityHandle handle)
        +WriteStatus SetPosition(EntityHandle handle, Vector3 position)
        +WriteStatus SetShape(EntityHandle handle, ShapeConfig shape)
        +WriteStatus SetOrientation(EntityHandle handle, Quaternion rotation)
        +WriteStatus InvalidateMotion(EntityHandle handle)
        +bool TryFindEntity(long entityId, out EntityHandle handle)
        ~WriteStatus ImportScene(string sceneKey, IStaticSceneData package, StaticBakeManifest manifest)
        +WriteStatus UnloadScene(string sceneKey)
        +bool TryFindStatic(string sceneKey, long localId, out StaticKey key)
        +AbortPending() void
        ~IAoiWorld DynamicWorld
        ~IAoiStaticQueries StaticWorld
        ~C2SpatialTickReceipt LastAdvance
        ~event Action~C2SpatialSession~ Closing
        ~int PendingStagedCount
        ~bool IsClosed
        ~bool CanClose
        ~Advance(long nowTick) C2SpatialTickReceipt
        ~FinishDelivery() void
        ~StageSceneClose(string sceneKey) bool
        ~HasSceneMapping(string sceneKey) bool
        ~TryGetNotificationEntityId(EntityHandle handle, out long entityId) bool
        ~TryGetNotificationSceneKey(StaticKey key, out string sceneKey) bool
        ~Close() void
    }
    class C2SpatialSettings {
        <<readonly struct>>
        +C2SpatialSettings(double cellWidth, double safetyMargin, IndexLayer layer, long ticksPerSecond, long predictionLimitTicks, int capacity, int fishSpokes, int fineCellLimit, int coarseCellLimit, int coarseRatio, long startTick, long visibleTicks, long preloadTicks, long externalTicks)
    }
    class C2SpatialTickReceipt {
        <<readonly struct>>
        ~TickStatus Status
        ~bool RetainedPending
        ~bool PublishedOrAdvanced
        ~long NowTick
        ~long PublishedVersion
        ~int PendingCount
    }
    class C2StaticScenePackage {
        +long SceneId
        +int Count
        +StaticBakeManifest Manifest
        +C2StaticScenePackage(long sceneId, StaticEntity[] entities, BakedCell[][] occupiedCells, Position[][] originalVertices, int[][] originalTriangles, StaticBakeManifest manifest)
        +StaticEntity At(int index)
        +ReadOnlySpan~BakedCell~ OccupiedCells(int index)
        +ReadOnlySpan~Position~ OriginalVertices(int index)
        +ReadOnlySpan~int~ OriginalTriangles(int index)
    }
    class SessionManager {
        +CreateSpatialAoiSession(long instanceId, C2SpatialSettings settings) C2SpatialSession
        +TryGetSpatialAoiSession(long instanceId, out C2SpatialSession session) bool
        +CreateSpatialSceneContentSession(long instanceId, string sceneKey) SceneContentSession
        +ImportSpatialScene(SceneContentSession scene, IStaticSceneData package, StaticBakeManifest manifest) WriteStatus
        +ImportSpatialScene(SceneContentSession scene, C2StaticScenePackage package) WriteStatus
        ~CollectSpatialSessions(List~C2SpatialSession~ destination) void
    }
    class StaticHostContext {
        <<external DLL>>
    }
    class PublicAoiWorld {
        <<external DLL>>
    }
    class WorldSession {
        <<external DLL>>
    }
    class IStaticSceneData {
        <<external DLL interface>>
    }
    class AoiSession {
        <<game-entities>>
    }

    SessionManager ..> C2SpatialSession : 创建 / 查找 / 关闭
    SessionManager ..> C2SpatialSettings : 传入
    SessionManager ..> StaticHostContext : CreateWithoutPrediction
    SessionManager ..> WorldSession : new WorldSession(token, token)
    SessionManager ..> C2StaticScenePackage : ImportSpatialScene
    C2SpatialSession --> PublicAoiWorld : world
    C2SpatialSession --> StaticHostContext : context
    C2SpatialSession --> AoiSession : BusinessSession
    C2SpatialSession ..> C2SpatialTickReceipt : Advance 返回
    C2SpatialSession ..> IStaticSceneData : ImportScene 入参
    C2SpatialSession ..> C2StaticScenePackage : 运行时类型检查
    C2StaticScenePackage ..|> IStaticSceneData : 实现
```

说明：`C2SpatialSession` 与 `C2SpatialSession.Static.cs` 同属 `LGame.Game.C2SpatialSession`；`SessionManager` 位于 `LGame.Game.Entities` partial，另两个文件分散在 Entities 与 `C2SpatialSessionManager.cs`。`C2SpatialSettings` 的 14 个属性为对应构造参数的 get-only 属性（PascalCase）。外部 `StaticHostContext`、`PublicAoiWorld`、`WorldSession` 等来自 DLL，图中仅标实际使用到的类型，不展开未知成员；本图为关键成员节选，省略私有字段与构造细节。

### 3.2 独立分类器 AoiManager

```mermaid
classDiagram
    class AoiManager {
        -List~Entry~ entries
        -Stack~int~ free
        -List~int~ active
        -List~AoiHandle~ dirty
        -List~AoiChange~ entityChanges
        -List~AoiChange~ worldFxChanges
        -AoiDistance metric
        -Vector3 center
        -AoiRanges ranges
        -bool hasEvaluated
        -ulong batch
        +AoiManager(Vector3 center, AoiRanges ranges, AoiDistance metric, int capacity = 0)
        +Register(AoiChannel channel, Vector3 position) AoiRegistration
        +UpdatePosition(AoiHandle handle, Vector3 position) bool
        +Unregister(AoiHandle handle) bool
        +IsAlive(AoiHandle handle) bool
        +TryGetState(AoiHandle handle, out AoiState state) bool
        +IsCurrent(AoiChange change) bool
        +Evaluate(Vector3 observer, AoiRanges configuration, bool invalidateAll = false) void
        +CollectChanges(AoiChannel channel, List~AoiChange~ destination) void
        -Reclassify(int slot) void
        -Classify(Vector3 position, AoiState previous) AoiState
        -ChangesFor(AoiChannel channel) List~AoiChange~
        -NextGeneration() uint$
    }
    class AoiRanges {
        <<readonly struct>>
        +float InsideEnter
        +float InsideExit
        +float PreviewEnter
        +float PreviewExit
        +AoiRanges(float insideEnter, float insideExit, float previewEnter, float previewExit)
        +Equals(AoiRanges other) bool
        +Equals(object obj) bool
        +GetHashCode() int
        ~Validate() void
    }
    class IEquatable~AoiRanges~ {
        <<interface>>
    }
    class AoiHandle {
        <<readonly struct>>
        ~int Slot
        ~uint Generation
    }
    class AoiRegistration {
        <<readonly struct>>
        +AoiHandle Handle
        +AoiState InitialState
    }
    class AoiChange {
        <<readonly struct>>
        +AoiHandle Handle
        +AoiState Previous
        +AoiState Current
        ~ulong Batch
    }
    class AoiState {
        <<enumeration>>
        Outside
        Preview
        Inside
    }
    class AoiChannel {
        <<enumeration>>
        Entity
        WorldFx
    }
    class AoiDistance {
        <<enumeration>>
        HorizontalXZ
        SpatialXYZ
    }

    AoiManager "1" *-- "0..*" Entry : active / entries
    AoiManager ..> AoiRanges : 分类与校验
    AoiManager ..> AoiHandle : 返回 / 查询
    AoiManager ..> AoiChange : 产出
    AoiManager ..> AoiChannel : 通道
    AoiManager ..> AoiDistance : 度量
    AoiRegistration --> AoiHandle
    AoiRegistration ..> AoiState : InitialState
    AoiChange --> AoiHandle
    AoiChange ..> AoiState : Previous / Current
    AoiRanges ..|> IEquatable~AoiRanges~ : 实现
```

`Entry` 为 `AoiManager` 私有嵌套结构（`Position`、`State`、`Channel`、`Generation`、`Active`、`Dirty`、`Committed`、`ActiveIndex`）。图为关键成员节选，省略构造细节。

## 4. 关键流程

### 4.1 AoiManager 评估与批次

```mermaid
flowchart TD
    R["Register(channel, position)"] --> R1["Classify(position, Outside) 得 provisional InitialState<br/>加入 active 与 dirty；不入变更列表"]
    U["UpdatePosition / Unregister(handle)"] --> U1{"IsAlive(handle)?"}
    U1 -->|"否"| U2["return false"]
    U1 -->|"是"| U3["更新位置并去重 dirty / 换尾移除并释放槽位待复用<br/>旧句柄靠 Generation 失效"]
    R1 --> E["Evaluate(observer, configuration, invalidateAll)"]
    U3 --> E
    E --> E1{"full = invalidateAll || !hasEvaluated ||<br/>center 或 ranges 变化?"}
    E1 -->|"是"| E2["遍历 active 全部 Reclassify"]
    E1 -->|"否"| E3["只处理 dirty 中仍存活的句柄"]
    E2 --> E4["batch++；清空上批变更；按 Enter/Exit 双磁滞分类<br/>首次评估前态按 Outside（provisional 状态不参与磁滞）<br/>State 有变才写入 Entity/WorldFx 通道"]
    E3 --> E4
    E4 --> C["CollectChanges(channel, destination) 复制当前批<br/>IsCurrent 校验批次、句柄存活与当前状态"]
```

### 4.2 C2 动态写入、推进与撤批

```mermaid
flowchart TD
    W["公开写入口：TryRegisterEntity / SetPosition / SetShape /<br/>SetOrientation / InvalidateMotion / UnregisterEntity"] --> W1{"已关闭 / readingStaticPackage / 参数与句柄校验"}
    W1 -->|"已关闭"| X0["ObjectDisposedException"]
    W1 -->|"读静态包中"| X1["WriteStatus.Conflict<br/>（TryRegisterEntity 返回 false）"]
    W1 -->|"无效"| X2["false / WriteStatus.InvalidHandle / 不改业务实体"]
    W1 -->|"有效"| W2["world.Create / Remove / SetPosition 等；登记写候选与预留，<br/>注销 Queued 写墓碑；提交前 TryFindEntity 不可见"]
    W2 --> A["Advance(nowTick)"]
    A --> A1{"isAdvancing 或 readingStaticPackage?"}
    A1 -->|"是"| R1["返回 TickStatus.Reentrant，RetainedPending=true"]
    A1 -->|"否"| A2["isAdvancing=true；world.Tick(nowTick)<br/>回调中的写入进入 next 账本"]
    A2 --> A3{"finally 判定 retained：Backwards / Reentrant /<br/>未推进且 PendingStagedCount 未变?"}
    A3 -->|"是：保留待提交"| R2{"nextCandidates 非空或有下一批场景变更?"}
    R2 -->|"是"| E1["抛 InvalidOperationException<br/>未消费批次不得收到下一批提交写入"]
    R2 -->|"否"| R3["保持 committed；返回 receipt"]
    A3 -->|"否：消费本批"| C1["ConfirmBatch(advanced)：按 world.TryFindById<br/>与场景发布结果核对账本"]
    C1 --> C2{"出现账本外身份 / 场景数量或不变量不符?"}
    C2 -->|"是"| E2["抛 InvalidOperationException"]
    C2 -->|"否"| C3["更新 committed/retired；TryFindEntity 生效<br/>轮换 next 账本；返回 receipt"]
    C3 --> P["AbortPending / FinishDelivery / Close"]
    P --> P1["AbortPending：world.AbortPending，清当前/下一批候选、预留与场景候选，保留 committed"]
    P --> P2["FinishDelivery：清 retiredIds 与 retiredScenes"]
    P --> P3["Close：进行中/读包中拒绝；触发 Closing 后 world.Dispose 并清全部账本"]
```

### 4.3 场景包导入、卸载与关闭

```mermaid
flowchart TD
    S1["SessionManager.CreateSpatialSceneContentSession(instanceId, sceneKey)"] --> S1a{"空间世界存在、key 非空且未占用、<br/>其它世界无同 key 未卸载包?"}
    S1a -->|"否"| S1b["抛 ArgumentException / InvalidOperationException"]
    S1a -->|"是"| S1c["CreateSceneContentSession；登记 spatialSceneOwners 与 activeSpatialScenes"]
    S2["SessionManager.ImportSpatialScene(scene, package[, manifest])"] --> S2a{"scene 为当前 SceneContentSession 且已绑定空间世界?"}
    S2a -->|"否"| S2b["WriteStatus.InvalidInput"]
    S2a -->|"是"| S2c["C2SpatialSession.ImportScene：key/包/清单校验<br/>同 key 已有效 → Conflict"]
    S2c --> S2d{"manifest 有效且格宽 == context.CellWidth?"}
    S2d -->|"否"| S2e["交 context.Importer.Import 拒绝；若返回 Queued 则抛异常"]
    S2d -->|"是"| S2f["SceneId 不得绑定其它 key；LocalId 唯一<br/>失败返回 Conflict/InvalidInput"]
    S2f --> S2g["context.Importer.Import；Queued 才记场景候选<br/>提交前 TryFindStatic 不可见"]
    S2g --> A["下一次成功 Advance"]
    A --> S3["ConfirmSceneChanges(advanced)：核对每个 localId 的<br/>Owner/SceneId/LocalId/SceneEpoch；旧 epoch 入 retiredScenes；<br/>卸载后不得残留静态身份；核对 world.StaticSceneCount"]
    S5["CloseSceneContentSession(sceneKey)"] --> S5a["StageSpatialSceneClose → StageSceneClose<br/>EffectiveScene 存在时要求 UnloadScene == Queued"]
    S5a -->|"未受理"| S5b["抛 InvalidOperationException，保留业务场景供重试"]
    S5a -->|"已安排/无映射"| S5c["移除 active 映射并关闭业务场景；卸载等成功 Advance 生效"]
```

## 5. 职责、契约与生命周期

### 5.1 AoiManager（`AoiManager.cs`）

- 三态 `Outside → Preview → Inside`，双磁滞阈值：进入用 `InsideEnter`/`PreviewEnter`，离开用 `InsideExit`/`PreviewExit`（`Classify`，`AoiManager.cs:264-276`）；`AoiRanges.Validate` 强制 `0 < insideEnter <= insideExit < previewEnter <= previewExit` 且有限（`:68-73`），默认值不可构造。
- 注册返回 provisional `InitialState` 但**不产生变更**；首次 `Evaluate` 用 `Outside` 作为前态做磁滞，若最终状态不同则以 provisional 状态作 `Previous` 发一条变更（`Reclassify` `:249-262`）。这是有意契约，不是丢通知。
- `UpdatePosition` 对无效句柄返回 `false`，位置相同返回 `true` 不标脏；非有限/溢出位置由 `CheckPosition` 抛 `ArgumentOutOfRangeException`（`:156-174, :303-308`）。`Register` 同样校验位置与通道。
- 句柄身份：`Generation` 来自全局静态计数（`Interlocked`，`:288-301`），耗尽抛 `InvalidOperationException` 且不回绕；槽位只在管理器本地复用；`IsAlive` 同时检查 Generation、活跃与边界（`:197-199`）。跨管理器句柄被拒绝。
- 丢失路径：每次 `Evaluate` 开头清空上一批 `entityChanges/worldFxChanges` 并 `batch++`（`:220-222`）；上一批未 `CollectChanges` 即丢失。`CollectChanges` 用当前源覆盖调用方 destination（`:239-247`）；旧 `AoiChange` 以 `IsCurrent`（批次、存活、当前状态一致）判定（`:208-209`）。
- 全量重扫条件：`invalidateAll`、首次、观察者 center 改变或 ranges 改变；否则只处理脏句柄（`:216-235`）。`capacity` 只影响部分集合初始容量，无容量上限。
- 线程：类注释声明主线程使用（`:82`）；只有 `NextGeneration` 使用 `Interlocked`，其余无锁；没有内部帧驱动或调度器。

### 5.2 C2 动态实体桥（`C2SpatialSession.cs`）

- 入口 `SessionManager.CreateSpatialAoiSession(instanceId, settings)`（`C2SpatialSessionManager.cs:21-62`）：要求管理器打开、`instanceId != 0`、`aoiSessions` 无同 ID；构造 `WorldSession(NextSpatialToken(), NextSpatialToken())` 与 `StaticHostContext.CreateWithoutPrediction(...)`（注释声明预测关闭 `:19-20`），再 `CreateAoiSession` 并包装。失败时先 `context.World.Dispose()`，再 `CloseAoiSession` 并重抛。`TryGetSpatialAoiSession` 只查表，不检查关闭（`:65-68`）。
- 登记：`TryRegisterEntity` 要求 `entityId != 0`、无有效句柄、业务 `AoiSession` 已有实体；用 `Entity.Position` + `ShapeConfig` 调 `world.Create`，默认句柄或任一校验失败返回 `false`（`:57-77`）。失败不释放业务实体/不影响同批其它写；登记只入 `candidates/reservations`，成功 `Advance` 后才对 `TryFindEntity` 可见（`:148-152, :292-326`）。不校验 `ShapeConfig` 合法性，交由核心。
- 写入口 `UnregisterEntity`/`SetPosition`/`SetShape`/`SetOrientation`/`InvalidateMotion`：读静态包时返回 `Conflict`；句柄须在 `nextReservations`、`reservations`、`committedIds` 中且等于 `EffectiveHandle(entityId)`，否则 `InvalidHandle`（`:80-145, :269-290`）。注销 `Queued` 写 `default` 墓碑，不触碰业务死亡/回收/表现（`:79`）。`AbortPending` 后旧预留失效。
- 推进：`Advance`（`:164-203`）在 `isAdvancing || readingStaticPackage` 时返回 `Reentrant`（`RetainedPending=true`）；`finally` 中 `advanced` 由 `NowTick` 前进或 `PublishedVersion`/`StaticVersion` 变化判定，`retained` 为 `Backwards`/`Reentrant` 或“未推进且 `PendingStagedCount` 未变”。`Unchanged` 不等于未消费（静态净取消且有推进仍消费，测试 `:126-139`）。保留待提交时若下一批候选/场景变更非空则抛 `InvalidOperationException`。`ConfirmBatch` 以 `world.TryFindById` 对账，账本外身份抛异常，旧身份入 `retiredIds`、新身份入 `committed/committedIds`（`:292-326`）。
- 回调与交付：`Advance` 中 `isAdvancing=true`，写入口改入 `next*`（`:266-267`）；测试验证核心通知回调内可受理下一批登记，本批不生效（`C2SpatialSessionTests.cs:153-207`）。通知身份解析有两个方法：`TryGetNotificationEntityId`（`C2SpatialSession.cs:155-160`）依次查 `committedIds` 与 `retiredIds`；`TryGetNotificationSceneKey`（`C2SpatialSession.Static.cs:163-179`）核对 `key.Owner == Owner` 与 `LocalIds`，再查当前 `committedScenesById`（epoch 一致）或 `retiredScenes`。`FinishDelivery`（`C2SpatialSession.cs:220-225`）清 `retiredIds` 并调用 `FinishStaticDelivery`（`C2SpatialSession.Static.cs:284`）清 `retiredScenes`；下一次 `ConfirmBatch`/`ConfirmSceneChanges` 开头也会清退休表。`AbortPending`（`:206-217`）在 `readingStaticPackage` 时抛异常；否则 `world.AbortPending` 并清当前（回调中为下一批）候选/预留/场景候选，保留 `committed`。仅测试调用。

### 5.3 场景身份与 Manager 生命周期（`C2SpatialSession.Static.cs`、`C2SpatialSessionManager.cs`）

- `CreateSpatialSceneContentSession`（`C2SpatialSessionManager.cs:74-100`）：要求空间世界存在、key 非空且未被占用；若另一世界的同 key 仍 `HasSceneMapping`（含待卸载候选）则抛异常；创建 `SceneContentSession` 并登记两个映射。
- 导入：`ImportSpatialScene` 要求 `scene` 是当前 `sceneContentSessions[sceneKey]` 且属于 `activeSpatialScenes`，否则 `InvalidInput`（`:103-122`）；带 `C2StaticScenePackage` 重载用 `package.Manifest`，null 返回 `InvalidInput`。`ImportScene`（`C2SpatialSession.Static.cs:38-100`）：key/包/C2 包清单须一致；同 key 已有效或 `readingStaticPackage` 返回 `Conflict`。清单无效或 `CellWidth != context.CellWidth` 时交 `context.Importer.Import` 拒绝（返回 `Queued` 则抛 `InvalidOperationException`）；否则检查 `SceneId` 未绑定其它 key（`Conflict`）、`Count >= 0`、`LocalId` 唯一（`InvalidInput`），由 `Importer.Import` 受理，`Queued` 才记场景候选。
- `C2StaticScenePackage`（`C2StaticScenePackage.cs:11-109`）：构造校验有效 manifest、行数=实体数、`LocalId` 唯一、每实体占格非空、顶点与三角索引同时为空或同时提供，并深拷贝数组。`SceneId` 可 0/负，`Count` 可 0；不推断几何/占格，合法性交核心 importer。
- 卸载：`UnloadScene` 要求当前有效场景，按 `binding.SceneId` 调 `world.UnloadStatic`，`Queued` 时写 `null` 墓碑（`:104-127`）。`StageSceneClose` 在已安排卸载或 `EffectiveScene == null` 时返回 `true`，否则要求 `UnloadScene == Queued`；失败时 `CloseSceneContentSession` 抛异常并保留业务场景供重试（`C2SpatialSessionManager.cs:149-163`、`Entities/Sessions/SessionManager.cs:182-194`）。
- 提交/查询：`ConfirmSceneChanges`（`C2SpatialSession.Static.cs:216-263`）在 `advanced` 时对账候选：移除旧场景入 `retiredScenes`；新包逐 `localId` 校验 `Owner`/`SceneId`/`LocalId`/`SceneEpoch > 0`/包内 epoch 一致且异于旧 epoch 后回填 `binding.Epoch`；局部卸载后原静态身份不得残留；`world.StaticSceneCount` 必须等于账本场景数；否则抛 `InvalidOperationException`。未推进时已提交场景不动，清空当前候选并将回调中收集的下一批候选轮换为当前候选。空包无 `localId`，`TryFindStatic` 永不命中（测试 `:283-296`）。`TryFindStatic` 只读 `committedScenes` 并核对 `Owner` 与 epoch（`:146-160`）；`TryGetNotificationSceneKey`（`:163-179`）可解析当前或刚退休场景。
- 关闭：`CloseAoiSession`（`Entities/Sessions/SessionManager.cs:97-115`）先 `EnsureSpatialContextCanClose`（进行中/读包中抛异常），随后 `CloseSpatialContext` + `finally` 关业务 `AoiSession`；`CloseSpatialContext` 移除登记、清理其场景归属并调用桥 `Close()`（`C2SpatialSessionManager.cs:184-217`、`C2SpatialSession.cs:228-264`）。`C2SpatialSession.Close` 幂等，先触发 `Closing`（供 C 退订），`finally` 始终 `world.Dispose()` 并清空实体/场景账本；`Closing` 抛异常会传播但不跳过释放。
- `SessionManager.Close`（`SessionManager.cs:229-300`）先检查全部空间世界 `CanClose`，直接关闭业务场景会话（不经 `StageSpatialSceneClose`），再关 AOI 会话并释放空间世界；不关闭共享资源/回收工厂。

## 6. 扩展方式（建议示例，未实现）

给 `AoiManager` 增加第三个变更通道（例如 `Projectile`）：

1. 修改 [AoiManager.cs](../../../Assets/Game/Runtime/Features/AOI/AoiManager.cs)：在 `AoiChannel` 增加枚举值；在 `AoiManager` 增加对应 `List<AoiChange>` 字段并在构造器中初始化；在 `ChangesFor` 的 `switch` 增加分支，保留 `default: throw new ArgumentOutOfRangeException`。不改 asmdef、不新增 Unity 资产/GUID/配置，依赖不变。
2. 在 [ClientAoiTests.cs](../../../Assets/Game/Tests/EditMode/ClientAoiTests.cs) 增加用例：第三通道与 `Entity`/`WorldFx` 相互独立、每轮 `Evaluate` 后只产出本通道变化、`CollectChanges` 清空目的列表、`int` 强转非法通道抛 `ArgumentOutOfRangeException`；保留现有 11 个用例。
3. 验收：在获授权的 Unity EditMode 中运行 `LGame.Game.Tests.ClientAoiTests`；仅在确认编译并使用当前基线后记录结果。接入生产前仍需另行设计该通道到 `AoiSession`/FxPlayer 的消费契约（当前无消费者，不包含在本示例）。

## 7. 测试与历史证据

| 场景 | 入口 / 断言依据 | 源版本 / 环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| `AoiManager` 正常/边界/负控（11 用例） | `ClientAoiTests.cs`：三态初始、双边界磁滞与包含阈值、写合并与通道隔离、退休后旧批/复用槽失效、观察者/范围变更重扫、默认值与非法输入拒绝、度量轴、全量扫描换尾后存活、跨管理器句柄、provisional 首次评估 | 历史：云端 .NET SDK 8.0.428（最小 Vector3/NUnit 替身）+ Mac Unity 2022.3.62f3c1 EditMode，基线 `16a4246`，2026-12-18 | [module-tests.md](../../Entities/client-aoi-v1/module-tests.md#cloud-c-result) 与 [Mac EditMode 11/11](../../Entities/client-aoi-v1/module-tests.md#mac-原工程真实-unity) | 历史通过；`08d90f7` 本轮未运行 |
| C2 动态桥（3 用例） | `C2SpatialSessionTests.cs`：真实 `SessionManager` + `ResourceManager` + `RecycleFactory` + WorldSpatial 核心；登记/提交/注销映射、重复刻保留、通知期间下一批登记与撤批、退役映射清理、世界关闭后句柄失效；两场景共享世界、局部卸载/重载 Epoch 与旧 key 隔离；空场景不伪造身份 | 无历史运行记录 | 源码静态可读；`MODULES.json` 列为测试路径 | 未运行；无已验证记录 |
| 失败/负控缺口 | `Tick` 内核心异常、`Closing` 异常、非法 `C2SpatialSettings`、回调内 `ImportScene`/写入口竞态、`AoiManager` 线程安全/容量压力 | `08d90f7` | 源码检索无对应断言 | 未覆盖 |

- 本轮只按源码与已有文档做静态核对；未运行 Unity、EditMode、PlayMode、Player、Addressables、网络或性能测试。Mermaid 图仅静态编写，未在渲染器实际预览。

## 8. 已知限制、缺失契约与下一步

- **生产接线缺失**：基线 `08d90f7` 代码检索结果：`AoiManager` 只在自身源码 `AoiManager.cs` 与 `ClientAoiTests` 命中；`CreateSpatialAoiSession`、`C2SpatialSession.Advance`、`FinishDelivery`、`TryGetNotificationEntityId`、`TryGetNotificationSceneKey`、`DynamicWorld` 只在模块源码声明处与 `C2SpatialSessionTests` 命中；`StaticWorld` 仅在模块内部（`C2SpatialSession.Static.cs:153,247,269`）与测试使用；`CollectSpatialSessions` 只在 `C2SpatialSessionManager.cs:125` 声明，仓库内无任何调用（测试也没有）。没有生产调用方、启动装配、Entity pose 生产者或“C 层”实现。
- **两套 AOI 规则未统一**：`AoiManager`（三态 + 双通道分类器）与 `C2SpatialSession`（WorldSpatial 观察者/区域）无共享类型或适配层；保留哪条、如何迁移或共存未决定。
- **缺失业务/表现契约**：AOI 变更/通知到 `AoiSession.RequestView/ReleaseView/SetViewAoiVisible`、FxPlayer 预取/借用/显示、预览态资源清理均未接线；v1 文档中的 Preview/FX 方案是历史提议，不代表当前实现。`AoiVisibilityGroup` 是 game-entities 的表现显隐组，与本模块无关。
- **缺失 C 消费层契约**：`DynamicWorld`/`StaticWorld` 的通知订阅与退订（`Closing`）、批次投递与 `FinishDelivery`/`Advance` 调用顺序、异常隔离、撤批与保留待提交时的重试规则均无实现或文档；测试只直接调用桥方法，不证明通知端到端契约。
- **错误与生命周期边界未定**：`world.Tick` 抛异常时确认路径仍会在 `finally` 执行（可能二次抛出或部分对账）；`Closing` 处理器异常传播策略未见约定；`readingStaticPackage` 窗口与回调重入期间的 `ImportScene`/`UnloadScene` 行为未测试；`C2SpatialSettings` 无项目侧校验、默认值或配置来源（仅测试字面量）。
- **外部核心不可读**：`WorldSpatial.V1.*` 仅以预编译 DLL 存在于 `Assets/Plugins/WorldSpatialC2/`（含 `WorldSpatial.Contracts.dll`、`WorldSpatial.StaticIngress.dll` 等），仓库无源码；其线程要求、校验范围与错误语义无法在本仓库核实。
- **下一步最小可验收任务（建议，未授权实施）**：先确定由谁持有并驱动 `C2SpatialSession`、C 层如何订阅/投递/退订与失败隔离、AOI 状态如何映射到业务实体生命周期与表现/FX；再为这些真实入口补失败与边界测试，并在获授权后运行现有两个 EditMode 测试类。当前不把任一 AOI 路径视为已接入玩法。
