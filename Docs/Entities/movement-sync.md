# 移动同步（Movement Sync）设计与实现交接

> 状态：这是从 MiniMax M4 原型迁入并修订的独立实现，不是已接入玩法的版本。2026-12-12 Unity EditMode 定向测试 9/9 通过；尚未接入 `EntitySession`/`AppMain`，未做 PlayMode、真实网络/AOI、Addressables 或性能/GC 验收。

**第一次看代码：** 先读 `MovementController` 的输入仲裁和逻辑位置单写者，再读 `PathFollower` 的路径/index 推进与 `ViewSync` 的表现纠偏。子弹逻辑和迟到消息隔离在 `BulletRuntime` / `BulletRegistry`。当前由 EditMode 测试装配，不会改变现有游戏启动或实体行为。

## 1. 定位与范围

移动在本项目里属于**同步逻辑**：把服务器下发的坐标、路点数组、index、强同步和技能原点，收敛成客户端唯一的逻辑位置 `ClientPosition`，再由表现层 `ViewSync` 算出 `VisualPosition`。它不是独立玩法，也不拥有技能/锁/导航/地形的完整规则；这些是移动的输入条件或边界。

本文件负责：

- 位置分层、单一写者、路径与 index、服务器校正/pending、锁/技能/位移对移动的门控、视觉同步和子弹边界。
- 当前实现、测试证据、未完成项和接手顺序。

本文件不展开（后续独立文档）：

- **技能**：技能时间轴、动画、命中、打断与移动的完整交互。
- **锁**：原子锁的产品规则、来源和完整状态机。
- **导航**：NavMesh/寻路请求、路径生成与碰撞。
- **地形**：地形/高度采样 provider、缺失降级、Y 的最终归属。
- **子弹**：完整子弹生命周期、服务器创建/销毁协议和性能。

## 2. 先读结论

| 结论 | 内容 |
| --- | --- |
| 位置分层 | `ServerPosition` / `SkillOrigin` / `ClientPosition` / `VisualPosition`；只有 `MovementController` 写 `ClientPosition`，只有 `ViewSync` 写 `VisualPosition` |
| index 语义 | `CurrPathIndex` 是服务器**当前目标点**（正在前往 `points[index]`），不是已到达点；`points[index + 1]` 是下一点 |
| 首次进入 | 客户端落在服务器坐标，目标 `points[index]`；不是吸附到 index 点再走向 index + 1 |
| 消息顺序 | 坐标 → PathPoses → CurrPathIndex；路点先到只缓存，index 到达再应用；`index = -1` 停止 |
| 同路径 | index 只裁剪已消费点，保留当前段；不 kill tween、不瞬移 |
| 重规划 | 以服务器坐标 → points[index] → points[index + 1] 为方向，用客户端位置投影选前方顶点；不倒退、不切弯；整体在身后时延后到段末安全点 |
| 后缀 | 服务器只发剩余后缀时按同路径合并，index 按偏移映射 |
| 锁/技能 | 锁期间不移动，坐标/路径/index/位移进 pending；技能 `SkillOrigin` 先校正 `ClientPosition`；详细规则待独立文档 |
| Y | 只信 XZ；Y 由地形 provider 采样，客户端不手写 |
| 子弹 | destroy 权威且不带最终位置；逻辑立即停止，视觉收尾 |

## 3. 代码地图

### 3.1 运行时

| 位置 | 类型 | 职责 |
| --- | --- | --- |
| `Features/Entities/Motion/EntityMotion.cs` | `EntityMotion` | 持有 `ServerPosition`、`ClientPosition`、`SkillOrigin`、`MoveMode`；用私有写者令牌约束 `ClientPosition` 单写者 |
| `.../MovementController.cs` | `MovementController` | 唯一写 `ClientPosition`；仲裁服务器坐标、强同步、路点/index、技能、锁、位移和摇杆；约 789 行 |
| `.../PathFollower.cs` | `PathFollower` | 路点数组、当前段、index/后缀偏移、重规划入口、延后安全点接入；约 732 行 |
| `.../ServerCorrectionBuffer.cs` | `ServerCorrectionBuffer`、`DisplacementRequest` | 锁期间保存最新坐标/强同步/技能原点/路径/位移队列 |
| `.../Vec3.cs` | `Vec3` | XZ + Y 的最小位置类型；路径移动只用 XZ |
| `.../ITerrainHeightProvider.cs` | `ITerrainHeightProvider` | 地形高度采样接口；逻辑/视觉 Y 都从这里取 |
| `.../IVisualCorrectionSink.cs` | `IVisualCorrectionSink` | MovementController 向表现层发出校正/技能/锁意图的窄接口 |
| `.../MotionSnapshot.cs` | `MotionSnapshot`、`IMotionSnapshotSource` | 表现层读取逻辑位置的快照 |
| `.../MovementState.cs` | `MovementState` | `Normal / SkillActivation / Locked / Forced` |
| `.../MoveMode.cs` | `MoveMode` | `Idle / Joystick / Path / Skill / Forced` |
| `.../SkillCastMessage.cs` | `SkillCastMessage` | 技能释放的移动输入（原点、时长、释放时间） |
| `.../MovementEvent.cs` | `MovementEvent`、`MovementEventKind`、`IMovementObserver` | 仲裁过程 trace；测试与诊断用 |
| `Tests/EditMode/MovementArbitration/MovementTraceRecorder.cs` | `MovementTraceRecorder` | 测试场景订阅并保存仲裁事件 |
| `Features/Views/Motion/ViewSync.cs` | `ViewSync` | 持有 `VisualPosition`/`VisualOffset`；按 `CorrectionPolicy` 平滑、追赶、对齐或冻结 |
| `.../ViewMotionState.cs` | `ViewMotionState` | 一帧的表现位置快照 |
| `.../CorrectionPolicy.cs` | `CorrectionPolicy` | `None / Smooth / CatchUp / Snap / Freeze` |
| `.../VisualAlignmentRecord.cs` | `VisualAlignmentRecord` | 技能/锁前视觉对齐记录 |
| `Features/Bullets/BulletRuntime.cs` | `BulletRuntime` | 子弹逻辑/视觉/销毁收尾；最后权威位置、提前 destroy 距离 |
| `.../BulletRegistry.cs` | `BulletRegistry` | 按 RuntimeId 路由、拒绝迟到/重复 destroy；墓碑目前无上限 |

### 3.2 测试与工具

- `Assets/Game/Tests/EditMode/MovementArbitration/`：S01–S19、`ScenarioRunner`/`ScenarioLoop`、`TestMotionRig`/`TestMotionRigPool`、`AnalyticTerrain`、`CheckList`、`SimulatedEntityView`。
- `Assets/Game/Editor/MovementTestRunner/`：`EditorTestRequestListener`，在已打开 Editor 内调用 Test Runner API。
- `Tools/run_unity_tests.sh`：写入 `Temp/unity-test-request.json`，读取 `Temp/unity-test-result.json`；不启动第二个 Editor。
- 程序集：`LGame.Game` / `LGame.Game.Editor` / `LGame.Game.Tests.EditMode`；`Assets/Game/Runtime/AssemblyInfo.cs` 向测试程序集开放 internal。

### 3.3 当前未引用 M4 的现有模块

`Entity`、`EntitySession`、`EntityView`、`ViewMonoComponent`、`PrefabView`、`ViewFactory`、`ViewObject` 均未引用上述 M4 类型（代码检索无外部引用）。M4 属于**已迁入、未集成**；接入点见 §8。

### 3.4 关键入口与调用链

- **MovementController 外部入口**
  - `Initialize(xz)`：首次放置；`OnServerPosition(position)`：状态坐标；`OnStrongSync(position)`：权威纠错。
  - `OnPathPoints(points)`：先 `Preview`；FirstEntry/Different 且 index 未到 → 存入 `stagedPathPoints`；Same/Suffix/Stale 直接合并。
  - `OnPathIndex(index)`：有 staged 路径 → `ApplyPath(points, index, ClientPosition, HasServerPosition, ServerPosition, isFreshEntry)`；否则缓存/裁剪；`-1` → `Clear` + `PathCleared`。
  - `OnSkillCast(SkillCastMessage)`：`SkillOrigin` 先写 `ClientPosition`，再按锁状态激活或延后。
  - `SetLocked(bool)`：锁开始清路径/位移/摇杆；锁结束 `ApplyPendingAndResume`。
  - `RequestDisplacement(DisplacementRequest)`：锁期 deferred，解锁/空闲后执行。
  - `SetJoystickInput(direction)`：显式移动源，打断路径。
  - `Tick(dt)`：Locked/Forced/SkillActivation 提前返回；否则推进路径或摇杆。
  - `Reset()`：池化清理。
- **PathFollower**：`Preview`（只读分类）、`ApplyPath`（合并/重规划/首次）、`ApplyServerIndex`（裁剪/缓存）、`Advance`（推进）、`BeginAt(targetIndex, origin)`（首次落位后走向目标）、`Clear`/`Reset`。
- **ViewSync**：`Render(dt)` 产出当前 `VisualPosition`；`NotifyCorrection`/`NotifySkillActivation`/`NotifyLockStarting`/`SetFrozen` 处理校正、技能、锁；`Reset` 池化清理。
- **ServerCorrectionBuffer**：分别保存最新 `ServerPosition`、`StrongSync`、`SkillOrigin`、`PathPoints` 和 `Displacements`；`ApplyPendingAndResume` 按到达顺序/优先级应用。
- **BulletRuntime / BulletRegistry**：`TrySpawn`/`TryRoutePosition`/`TryRouteDestroy`；`TickLogic`/`Render`；destroy 后拒绝迟到样本。
- **事件**：`MovementEventKind` 记录 `PathApplied`/`PathAwaitingIndex`/`PathReplanned`/`PathReplanDeferred`/`PathCleared`/`ServerPosition*`/`Lock*`/`Skill*`/`Displacement*` 等，供 trace 和测试断言。

### 3.5 M4 结构图

以下图示按 2026-12-12 工作区源码核对。当前 M4 由 [EditMode 测试装配](../../Assets/Game/Tests/EditMode/MovementArbitration/TestMotionRig.cs)，尚未接入 [实体与表现运行时主链](README.md#运行时架构图)。

#### M4 架构图

```mermaid
flowchart TD
    subgraph Character["角色移动与表现同步"]
        Input["输入入口<br/>服务器坐标、路点、index、强同步<br/>技能、锁、位移、摇杆"]
        MC["MovementController<br/>仲裁输入，Tick 推进逻辑"]
        PF["PathFollower<br/>合并路径、推进当前段"]
        Buffer["ServerCorrectionBuffer<br/>缓存待处理校正、路径和位移"]
        Motion["EntityMotion<br/>ServerPosition / LastSkillOrigin<br/>ClientPosition / MoveMode"]
        Terrain["ITerrainHeightProvider<br/>按 XZ 采样 Y"]
        VS["ViewSync<br/>平滑、追赶、对齐、冻结"]
        Output["ViewMotionState<br/>VisualPosition / MoveMode / IsFrozen"]
        TestView["SimulatedEntityView<br/>当前的测试表现端"]

        Input --> MC
        MC -->|"推进并读取段位置"| PF
        MC -->|"挂起时缓存，恢复时消费"| Buffer
        MC -->|"唯一写入 ClientPosition"| Motion
        Terrain -->|"逻辑 Y"| MC
        Motion -->|"由控制器提供 MotionSnapshot"| VS
        MC -->|"IVisualCorrectionSink：校正、技能、锁"| VS
        Terrain -->|"视觉 Y"| VS
        VS -->|"Render 输出"| Output
        Output --> TestView
    end

    subgraph Bullet["独立子弹链路"]
        Msg["Spawn / Position / Destroy"]
        BR["BulletRegistry<br/>按 RuntimeId 路由，拦截迟到消息"]
        B["BulletRuntime"]
        Hit["TickLogic<br/>推进预测轨迹，输出命中结果"]
        Render["Render<br/>按位置样本插值，销毁后短暂收尾"]

        Msg --> BR
        BR --> B
        B --> Hit
        B --> Render
    end
```

#### M4 类图

`ViewSync` 通过 `IMotionSnapshotSource` 拉取逻辑快照，`MovementController` 通过 `IVisualCorrectionSink` 推送校正、技能或锁定通知。

```mermaid
classDiagram
    direction TB

    class MovementController {
        +Tick(float dt)
        +GetSnapshot() MotionSnapshot
        +AttachVisualSink(IVisualCorrectionSink sink)
        +Reset()
    }
    class EntityMotion {
        +Vec3 ServerPosition
        +Vec3 LastSkillOrigin
        +Vec3 ClientPosition
        +MoveMode MoveMode
    }
    class ViewSync {
        +Vec3 VisualPosition
        +Vec3 VisualOffset
        +Render(float dt) ViewMotionState
    }
    class IMotionSnapshotSource {
        <<interface>>
        +GetSnapshot() MotionSnapshot
    }
    class IVisualCorrectionSink {
        <<interface>>
    }
    class IClientPositionWriter {
        <<interface>>
    }
    class ITerrainHeightProvider {
        <<interface>>
        +SampleHeight(float x, float z) float
    }
    class IMovementObserver {
        <<interface>>
    }

    MovementController *-- PathFollower
    MovementController *-- ServerCorrectionBuffer
    MovementController *-- ClientPositionToken : 私有写入令牌
    MovementController --> EntityMotion : 读写运动状态
    ClientPositionToken ..|> IClientPositionWriter
    EntityMotion --> IClientPositionWriter : 校验写入令牌

    MovementController ..|> IMotionSnapshotSource
    ViewSync --> IMotionSnapshotSource : 拉取
    IMotionSnapshotSource ..> MotionSnapshot : 返回
    ViewSync ..|> IVisualCorrectionSink
    MovementController --> IVisualCorrectionSink : 推送通知
    ViewSync ..> ViewMotionState : 输出

    MovementController --> ITerrainHeightProvider
    ViewSync --> ITerrainHeightProvider
    MovementController --> IMovementObserver : 发布事件

    BulletRegistry --> "0..*" BulletRuntime : 活动索引
    BulletRuntime *-- "0..*" BulletSample : 位置样本
    BulletRuntime ..> BulletVisualState : 渲染输出
```

## 4. 设计要点

### 4.1 位置分层与单一写者

- `ServerPosition`：服务器状态同步的权威位置，通常只有 XZ 可信。
- `SkillOrigin`：技能消息携带的施法坐标，是事件值，不混进连续快照。
- `ClientPosition`：客户端模拟结果，XZ 来自移动，Y 来自地形。
- `VisualPosition`：当前渲染位置，不是终点；`VisualOffset = VisualPosition - ClientPosition`。
- `MovementController` 通过私有 `IClientPositionWriter` 令牌写 `ClientPosition`；`ViewSync` 只写 `VisualPosition`；`ViewMonoComponent`/View 不写逻辑位置。

### 4.2 协议顺序与 index 语义

协议依据（Stars 客户端）：

- `AOIAttrDefine.cs:675` / `Battle.json:1030` / `EnumDefine.xml:665`：`CurrPathIndex:3905:int32:寻路的坐标点下标，无效时为-1`。
- `AOIEntityObject.cs:612`：`FindPathPoints` 注释为“根据服务器通知的路点下标裁剪的客户端用到的路点[b,c,d]”；`serverV3WayPointsCache` 是“服务器每次下发的路点[a,b,c,d]”。
- `ContinuousEnterWaypointDataByIndex(value)`（`:1193`）从 `value` 开始入队，包含 `value`；`InvokeNextPointTarget`（`:1019`）取队首作为 `nextMovePoint`，方向为 `nextMovePoint - Position()`。
- `OnAOICurrPathIndexChange`（`:1453`）在 index 变化时清队列、从 index 重新入队；`-1` 或空数组表示停止。
- `EntityBaseData.cs:452`：属性到达顺序为坐标(1050) → PathPoses(3904) → CurrPathIndex(3905)。

因此：

- `index` 是服务器**当前目标点**，`index + 1` 是到达后的下一点。
- 首次进入/AOI：客户端落在服务器坐标，目标 `points[index]`。
- 路点先到只缓存；index 到达再应用（控制器 `OnPathPoints` 暂存、`OnPathIndex` 触发）。
- 同路径 index 前进只作裁剪提示：当前段走完后再跳过已消费点；不瞬移、不 kill 当前段。
- `index = -1`：停止并清理当前路径、等待 index 的路点和挂起期间缓存的路径。

### 4.3 路径合并与重规划

`PathFollower.Preview` 只读分类：`FirstEntry / Same / Suffix / Stale / Different / Cleared`。

- **同路径**：尾部追加保留进行中的段，已走到原终点时从追加路点继续；剩余后缀按偏移映射 index。
- **旧副本**：新数组是当前路径的前缀且已消费时丢弃，保留当前段、等待 index 的新路径和已延后的重规划。
- **重规划**：以服务器坐标 → `points[index]` → `points[index + 1]` 为权威折线，把客户端当前位置投影到折线上，选前方最近顶点；入口相对移动方向只许向前，不切弯。
- **整体在身后**：没有前方入口时保持当前段，到段末安全点后使用最新的 index 选择新路径入口。
- **重复点/回环**：零长度段在同一 tick 内消费；候选始终取路径顶点，不直接跳到最近的返回段。
- **安全约束**：任何 tick 的位移不超过速度 × dt；不瞬移；不倒退（安全点切换除外）。

### 4.4 锁、技能、位移（与移动的边界）

- 锁开始：停止普通移动，取消路径和位移补间；锁期间坐标/路径/index/位移只进 pending；`ViewSync` 冻结。
- 锁结束：按到达顺序/优先级应用最新 pending；尚未与 index 配对的路点继续等待。强同步优先于普通坐标；技能原点按到达顺序处理。
- 强制位移期间即时强同步会丢弃此前挂起的普通坐标、路径和位移请求。
- 技能：`SkillOrigin` 先校正 `ClientPosition`；XZ 误差 ≤0.5m 不强制视觉修正，>0.5m 锁前把 `VisualPosition` 对齐；技能逻辑立即开始，不等走路；锁已生效时不移动、不追赶。
- 位移：击退/技能位移/闪现走 `DisplacementRequest`；锁期间 deferred，解锁后执行；详细规则待“锁”“技能”独立文档。

### 4.5 地形 Y

- `MovementController` 只接收 XZ；`WriteClientPositionXZ` 通过 `ITerrainHeightProvider` 采样 Y。
- 服务器坐标/路点/技能原点的 Y 不作为移动 Y；`ViewSync` 按当前视觉 XZ 重新采样地形 Y。
- 生产地形/导航 provider 尚未接入；测试用 `AnalyticTerrain`。详细规则待“地形”“导航”独立文档。

### 4.6 视觉同步

- `ViewSync.Render(dt)` 每帧计算 `VisualPosition = ClientPosition + VisualOffset`，写入当前值；Transform 不自己 lerp 到终点。
- 普通移动 `VisualOffset = 0`；服务器校正/技能激活把旧视觉与新逻辑位置的差记入 offset，再按 `CorrectionPolicy` 衰减/追赶/对齐。
- 锁期间策略为 `Freeze`：不追赶、不平滑；解锁后再按 pending 校正。
- 技能 ≤0.5m 保留 offset；>0.5m 在锁前对齐；锁后才到达的技能不移动、不追赶。

### 4.7 子弹边界

- 子弹是独立运行时，不参与角色移动仲裁。
- `BulletRuntime.OnDestroy` 立即停止逻辑/伤害，视觉停留在收到销毁消息时的视觉位置并短暂收尾。
- `BulletRegistry` 按 RuntimeId 拒绝迟到/重复路由；墓碑目前无上限/清理，长局需补策略。
- 完整子弹生命周期与服务器创建/销毁协议待“子弹”独立文档。

## 5. 当前实现状态

- 运行时代码：`Features/Entities/Motion`、`Features/Views/Motion`、`Features/Bullets` 已迁入，编译通过。
- 测试：19 个 EditMode 场景通过；最近一次 2026-12-09 18:24:23，`success=true`、pass=1、fail=0、skip=0。
- 证据：`Temp/unity-test-result.json`；`LGame.Game.dll` 18:20、`LGame.Game.Tests.EditMode.dll` 18:22 重新编译；记录见 [Unity EditMode 测试报告](unity-test-report.md)。
- 未集成：`EntitySession`/`AppMain`、真实网络/AOI、Addressables、PlayMode、多 View、性能/GC。
- 本范围独立归档移动仲裁、表现同步、子弹原型与专属 EditMode 测试，不包含原始多模型对照或尚未接入的会话、资源和网络改动。

## 6. 关键不变量（Code Review 门禁）

- 只有 `MovementController` 写 `ClientPosition`；`ViewSync` 只写 `VisualPosition`；View/ViewMonoComponent 没有位置写回。
- `index` 是当前目标点；首次进入落服务器坐标、目标 `points[index]`；路径先到只缓存，index 到达再应用；`index = -1` 停止。
- 同路径 index 前进只裁剪已消费点；不 kill 当前段、不瞬移。
- 重规划入口只许向前；无前方入口时保持当前段，安全点再接入；不切弯、不倒退。
- 剩余后缀按同路径合并，index 按偏移映射。
- 锁期间任何位移（击退/技能位移/闪现）都不执行；坐标/路径/index 进 pending；`ViewSync` 冻结。
- 技能先校正 `ClientPosition`；≤0.5m 不强制视觉修正，>0.5m 锁前对齐；锁后到达不追。
- Y 由地形采样；服务器/路点/技能只信 XZ。
- 子弹 destroy 权威且不带最终位置；逻辑立即停止，视觉收尾，不复活。
- 池化重置清理路径、锁、pending、`VisualOffset`、订阅、延后重规划和 staged 路径。

## 7. 测试矩阵（S01–S19）

| 场景 | 覆盖 |
| --- | --- |
| S01 | 位置所有权：单一写者、View 不回写 |
| S02 | 同路径 index 合并：只裁剪已消费点，不 kill 当前段 |
| S03 | 路径重规划：服务器坐标 + index 选前方顶点，不瞬移/不切弯 |
| S04 | index 先于路径；首次进入落服务器坐标；越过 index 取 index+1；index=-1 停止 |
| S05 | 原子锁 pending：坐标/路径/位移进 pending，锁期间不动 |
| S06 | 技能 ≤0.5m：不强制视觉修正，技能后锁 |
| S07 | 技能 >0.5m：锁前视觉对齐，锁期间不追 |
| S08 | 锁已生效 + 技能 >0.5m：不移动、不追赶 |
| S09 | VisualPosition 是当前值，Transform 不自己 lerp |
| S10 | 子弹 destroy：逻辑停止、视觉收尾、不继续伤害 |
| S11 | Y 由地形决定，协议 Y 被忽略 |
| S12 | 池化重置：路径/锁/pending/offset/订阅清空 |
| S13 | 强同步：取消路径/位移，权威校正 |
| S14 | 旧副本/尾部追加：丢弃旧前缀，延长数组保留当前段 |
| S15 | 无 View：逻辑正常推进，不产生空引用 |
| S16 | 新路径整体在身后：移动中不倒退，延后到安全点再接入 |
| S17 | 弯点保留 + 重复点：入口取弯点，零长度段不切弯 |
| S18 | 剩余后缀：同路径合并，index 偏移映射，不切弯 |
| S19 | 回环：前方弯点接入，按数组顺序走完，不被返回段抢走 |

## 8. 未完成与后续文档

| 主题 | 当前状态 | 后续文档应覆盖 |
| --- | --- | --- |
| 技能 | 仅有 `SkillCastMessage`、技能激活/锁前对齐、pending | 技能时间轴、动画、命中、打断、技能与移动的完整状态机 |
| 锁 | 仅有 `MovementState.Locked`、pending、ViewSync 冻结 | 锁来源、优先级、解锁顺序、产品规则 |
| 导航 | 未接入；路径由服务器下发 | NavMesh/寻路请求、路径生成、碰撞、与服务器路径的关系 |
| 地形 | 仅 `ITerrainHeightProvider` 接口 | 地形 provider、采样频率、缺失降级、Y 的最终归属 |
| 子弹 | `BulletRuntime`/`BulletRegistry` 原型；墓碑无上限 | 完整生命周期、服务器创建/销毁协议、性能 |
| 集成 | 未接入 EntitySession/AppMain | 装配、消息分发、View 绑定、资源释放、PlayMode |
| 性能 | 未测量 | GC、trace 开销、路径/多实体规模 |

其他待办：`MovementController` 约 789 行，先补不变量测试再收敛；BulletRegistry 墓碑上限/清理；测试粒度按场景/规则拆细；PlayMode/真实网络/AOI/Addressables/Player 验收。

## 9. 接手顺序

1. 先读本文件 §2、§4、§6，再读 [设计文档](entity-view-driving-design.md) §5.5、§8.6、§8.7.1 和 [实现计划](entity-view-driving-implementation-plan.md) Phase 0–6。
2. 检查 `git status`：M4 迁入代码可能未跟踪；参考实现已移到工程外备份，不参与编译。保留工作区，不 reset/clean。
3. 跑基线：`./Tools/run_unity_tests.sh`，确认 `success=true`、pass=1、fail=0；单用例内部运行 S01–S19 共 19 个场景。
4. 从 §8 选一项；先补对应反例/不变量场景，再改实现；保持 §6 的契约。
5. 每次修改后定向复跑 EditMode；未接入 EntitySession 前不把 PlayMode 当成已覆盖。
6. 交付列出实际通过/失败/未验证和证据路径；NUnit pass=1 不代表 19 个独立测试，也不代表 Unity 全量验收。

## 10. 关联文档

- [实体与表现驱动设计](entity-view-driving-design.md)
- [实体与表现驱动实现计划](entity-view-driving-implementation-plan.md)
- [实体与表现驱动交接](entity-view-driving-handoff.md)
- [Unity EditMode 测试报告](unity-test-report.md)
- [实体模块交接](README.md)
- [Stars 实体与 View 设计分析](../Stars/entity-and-view-analysis.md)
- 工程外参考备份（不在仓库）：`/Users/dl/unity/Project3D-backups/entity-view-driving-v1-20261209/ANALYSIS.md`
