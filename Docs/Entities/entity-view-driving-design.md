# 实体与表现驱动设计

> 状态：设计提案，未实现。本文回答“实体和表现互不引用时，逻辑层如何驱动表现层”，不替代 [实体模块交接](README.md) 的源码契约、验证状态和所有权边界。配套：[实现计划](entity-view-driving-implementation-plan.md)、[交接计划](entity-view-driving-handoff.md)。最近整理：2026-12-08。
>
> 2026-12-11 类型名更新：原 `EntityViewInstance` 现为纯 C# `EntityView`；原 MonoBehaviour `EntityView` 现为通用 `ViewComponent`。
> 2026-12-12 类型调整：`EntityViewSet` 现为 `EntityView`；曾改名为 `ViewInstance` 的纯 C# 实例控制器与 `PrefabResourceView` 合并为 `PrefabView`。本文保留设计时的旧名与图示，当前实现见 [实体模块交接](README.md)。
> 2026-12-13：通用 Prefab 根组件现名 `ViewMonoComponent`，脚本 GUID 不变。

## 1. 结论

- **分离不等于不通信。** 逻辑层不引用 View、View 不引用逻辑层，二者通过一个同时知道两边的协调层按 `long` ID 接线。
- **当前代码只完成了生命周期绑定，没有驱动通道。** `Entity.Position` 只在初始化时写入，`ViewMonoComponent.Bind` 只在绑定时设置一次位置；`EntitySession` 没有逐帧同步或事件转发。
- **驱动协议不能只有一个快照。** 持久状态用快照，持续演出用“状态 + 已播放进度”，瞬时事件用短期缓冲或明确丢弃。
- **MVP 方向成立，但不建议把驱动逻辑塞进通用 View 工厂。** 推荐由玩法层 Presenter 负责订阅、翻译和转发；`EntitySession` 只提供生命周期与 View 查询。

## 2. 当前事实与边界

当前项目还没有正式装配移动、技能或 AOI 玩法；本文讨论接入这些玩法前的驱动协议，不代表现有行为。以下事实以当前工作区源码为准：

| 位置 | 现状 |
| --- | --- |
| [Entity](../../Assets/Game/Runtime/Features/Entities/Entity.cs) | 保存 `EntityId`、`Position`；只有 `Initialize` 写入位置，没有移动、状态变更或事件入口 |
| [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) | 持有 `EntityFactory`、`ViewFactory`，统一活动登记在前者；提供创建、查询、按 ID 请求/释放表现和退役，无换模及逐帧驱动入口 |
| [ViewMonoComponent](../../Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs) | `Bind(Vector3)` 时设置一次 `transform.position` 和本地绑定状态；不持有实体 ID，之后没有更新入口 |
| [PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs) | 负责 Prefab 的加载、取消和归还。`LoadBound` 在交付时绑定 `ViewMonoComponent`，实体 ID 和换模留在 `EntityView`。 |
| [ViewObject](../../Assets/Game/Runtime/Features/Views/ViewObject.cs) · [ViewFactory](../../Assets/Game/Runtime/Features/Views/ViewFactory.cs) | 通用生命周期与资源凭证管理；不引用 Entity、不选择地址、不执行加载 |

因此当前实体创建后，表现只会在绑定时定位一次。逻辑移动、技能、死亡等驱动尚未实现，不是现有代码已经解决的问题。

## 3. 模式定位

推荐关系接近 **MVP 的 Passive View**：

- **Model**：`Entity` 及其所属玩法系统，持有领域状态和规则。
- **View**：`PrefabView` 与 `ViewMonoComponent` 负责加载、绑定和表现。
- **Presenter**：玩法层协调者，同时知道实体类型和 View 类型，把状态与事件翻译成 View 调用。

当前以具体 `PrefabView` 为表现入口。Presenter 的抽象边界随实际接入需求确定。

三条依赖规则：

1. 逻辑层不引用 `GameObject`、`Transform`、`Animator`、`ViewMonoComponent` 等表现类型。
2. 通用表现层（`ViewObject`、`ViewFactory`、`PrefabView`）不引用 Entity 和玩法类型。
3. 只有具体玩法协调层同时知道两边；它按 ID 查找 View，并把逻辑状态翻译成表现命令。

## 4. 表现数据分类

快照不是录像。必须区分三类数据：

| 类型 | 例子 | 绑定时行为 |
| --- | --- | --- |
| 持久状态 | 位置、朝向、HP、Buff、存活/死亡、移动状态 | 全量快照；View 就绪后应用最新值 |
| 持续演出 | 施法动作、引导、持续 Aura、受击硬直 | 快照带“当前动作 + 已播放时长/阶段”；就绪后 seek 到当前进度 |
| 瞬时事件 | 抬手起手、命中闪光、伤害数字、音效 | 短期队列按 TTL 重放；过期丢弃，或用持续特效替代 |

### 4.1 技能应建模为状态

不要把“释放技能”只做成一个 `SkillCastStarted` 事件。技能至少需要：

```text
SkillState
├─ SkillId
├─ Phase       起手 / 施法 / 命中 / 收招
├─ StartTime
└─ Duration
```

View 就绪时按当前时间计算：

- 技能仍在起手：从 `elapsed / duration` 对应的归一化时间开始播放，看到剩余起手；
- 技能已到命中或收招：从当前阶段进入，不补播前摇；
- 技能已结束：不补演，直接应用当前状态（Idle / Move / Dead）。

这是“对齐当前时间”，不是“补播历史”。新进入视野的玩家看到技能后半段，而不是从 t0 重播导致和伤害、特效错位。

### 4.2 瞬时事件的策略

- 在 Presenter 或 View 控制器里保留一个有界队列，记录事件类型、发生时间和 TTL。
- View 就绪后只重放未过期事件；超过 TTL 的直接丢弃。
- 对玩法重要但必须可见的反馈，优先改成持久状态或独立特效，不依赖“某一次动画一定会被看到”。
- 不允许为了补演阻塞逻辑层；服务器状态同步下，迟到者拿到的是当前状态，不是完整历史。

## 5. 推荐架构

```text
逻辑层：Entity / 玩法系统
  │  持续状态：Position、Yaw、ActionState、HP…
  │  离散事件：SkillCast、Hit、Dead…
  ▼
Presenter（玩法层，按 entityId 持有）
  │  1. View 未就绪：推送最新快照，由 View 保存 pending
  │  2. View 就绪：先 ApplySnapshot，再按 TTL 重放
  │  3. View 已就绪：直接转发增量
  ▼
EntityViewInstance（托管 View 控制器）
  │  可先于 Unity 实例存在，保存 pendingSnapshot
  ▼
EntityView（MonoBehaviour）
  │  修改 Transform / Animator / 特效
  ▼
表现实例
```

### 5.1 各层职责

| 层 | 职责 | 不做什么 |
| --- | --- | --- |
| Entity / 玩法系统 | 维护逻辑状态和规则，暴露状态读取与变更通知 | 不引用 View、GameObject、Animator |
| Presenter | 按玩法订阅实体、按 ID 找 View、翻译状态和事件、处理快照与 TTL | 不把玩法规则放进通用 View 工厂 |
| EntitySession | 实体与主 View 的生命周期、ID 映射、View 查询/绑定通知 | 不逐步知道所有玩法事件 |
| EntityViewInstance | 托管 View 控制器；保存最后一次快照；实例就绪时应用；结束清理 | 不查询实体、不持有 Entity 引用 |
| EntityView | Unity 组件；应用位置、朝向、动画、特效 | 不反向修改逻辑状态 |
| ViewFactory / ViewObject | 通用借出、生命周期版本、资源凭证 | 不知道 Entity、地址语义和玩法状态 |

### 5.2 接线方式

2026-12-14 已确定：只在进视野时调用 `RequestView(id)`，由 `EntityView` 按 ID 读取此刻外观。以下持续驱动、通知和句柄均为后续讨论，不在本轮实现。

当前 `EntitySession.RequestView` 返回 `void`，活动登记由 `EntityFactory` 私有管理。`TryGetView` 已提供查询，Presenter 还需要 View 生命周期通知或句柄：

- **返回 View 句柄**：`RequestView` 返回创建出的 `EntityViewInstance`，Presenter 可在实例未就绪时先推快照；
- **保留查询，补通知**：`TryGetView(id)` 已可用，再补 `ViewBound` / `ViewReleased` 通知，Presenter 在就绪后推快照。

推荐第一种加“View 内部保存 pendingSnapshot”：

```text
Session.RequestView(id) → EntityViewInstance
Presenter.PushSnapshot(id, snapshot)  // 不要求实例已就绪
EntityViewInstance.ApplySnapshot(snapshot)  // 保存为 pending 或立即应用
EntityViewInstance.OnInstanceReady(instance) // 把 pending 应用到 EntityView
```

这会改变 `RequestView` 的公开签名，需要同步调用方和现有测试；如果不想改签名，保留 `TryGetView` 并补绑定/释放通知。

这样加载期间的连续变化不会丢，View 就绪时只需要应用最后一次状态；离散事件另外进入有界队列。pending 只保留一份，由 `EntityViewInstance` 持有；Presenter 需要时从 Entity 读取最新快照，避免两份状态不同步。

### 5.3 连续量与离散量

- **连续量**（位置、朝向、速度、动画参数）：可以每帧从逻辑取最新值后推送，或在 `LateUpdate` 采样；具体用事件推送还是轮询，等有真实移动和性能数据再定。
- **离散量**（技能起手、命中、死亡）：事件推送；View 未就绪时进入 TTL 队列或合并为状态。
- **不要**让 View 每帧直接读 Entity；那会把依赖重新带回表现层。要拉取也由 Presenter 拉取后推送。

### 5.4 权威方向

- 服务器/权威逻辑是最终权威；View 只消费状态，不直接写 `Entity.Position` 等字段。
- 客户端移动系统是客户端模拟的所有者，可以写 `ClientPosition`；必须通过显式接口写，且只允许一个写者。具体边界见 5.5。
- 如果客户端插值或 Root Motion 确实需要反写，定义显式的玩法命令，由逻辑层决定是否接受；不要让 View 持有 Entity 后任意修改。
- 服务器状态同步接入后，迟到 View 应使用当前快照，不重放历史事件。

### 5.5 服务器同步、客户端模拟与地形高度

服务器通常只同步 XZ 或逻辑坐标，不关心地形高度；客户端需要路径导航、NavMesh 或地面采样得到 Y。这不是“表现层反写逻辑”，而是**客户端移动模拟**。边界应这样划：

```text
服务器/权威逻辑
  └─ ServerPosition（XZ 权威，Y 可忽略或仅作校正）

客户端移动系统（逻辑侧）
  ├─ 消费服务器路点/目标点
  ├─ 执行导航、地面高度采样、碰撞/预测
  └─ 写 ClientPosition（客户端最终位置，含 Y）

表现层
  ├─ ViewSync 读取 ClientPosition 快照，写 VisualPosition
  └─ View 读取 VisualPosition，做渲染；不写回
```

推荐把 `ServerPosition` 和 `ClientPosition` 放在 Entity 持有的 `EntityMotion` 中；View 不持有这份状态。建议区分四类位置：

| 字段 | 含义 | 谁写 |
| --- | --- | --- |
| `ServerPosition` | 服务器状态同步下发的权威位置，通常只有 XZ 可信 | 网络同步 |
| `SkillOrigin` | 技能释放消息携带的服务器施法坐标；XZ 权威，Y 由地形决定 | 技能消息 |
| `ClientPosition` | 客户端模拟结果；XZ 来自移动，Y 由地形/导航决定 | 客户端移动系统（唯一写者） |
| `VisualPosition` | 渲染位置，可插值、平滑或短暂追赶 | ViewSync（唯一写者） |

技能消息里的释放坐标是 `SkillOrigin`，不是 `ClientPosition`。应用时用它校正 `ClientPosition`（XZ 用服务器值，Y 可按地形采样），再由 ViewSync 决定 `VisualPosition` 是平滑、追赶还是瞬移；不能把 `SkillOrigin` 直接写进 View。同一次施法，`SkillOrigin` 优先于普通 `ServerPosition` 状态；强同步是否覆盖技能由服务器语义决定。

本地玩家把预测的 `ClientPosition` 或输入发送给服务器；服务器校正后写回 `ClientPosition`；`VisualPosition` 不发送。

`VisualPosition` 不接收摇杆输入，也不是第二套移动。普通移动时它跟随 `ClientPosition`；只有服务器校正/技能激活时才用 `VisualOffset` 吸收可见误差。

两条移动线因此汇合到同一个移动系统：

```text
服务器路点/坐标/SkillOrigin ──┐
                              ├─→ 客户端移动系统 → Entity.ClientPosition → ViewSync → VisualPosition → View
摇杆/点击输入 ────────────────┘
```

约束：

- Y 由地形/导航采样决定；客户端不直接手写 Y，也不把 `ServerPosition`/`SkillOrigin` 的 Y 当成权威逻辑值。`ServerPosition`/`SkillOrigin` 只信 XZ；`ClientPosition` 的 XZ 来自移动，Y 来自地面。
- 同一时刻只能有一个移动系统写 `ClientPosition`；View、动画、Root Motion 不得直接写。
- `ReleaseView` 只结束表现，不应停止移动；移动属于客户端模拟，不能被 View 生命周期绑架。
- 多个 View 读取同一份 `ClientPosition`，不要每个 View 各自算一套位置。
- 如果客户端移动系统需要 NavMeshAgent、物理查询或地形 API，它仍是客户端模拟组件，不是 `EntityViewInstance` / `PrefabResourceView`；可以放在实体根节点或独立移动对象上，但不要放进视觉 Prefab 的 View 控制器。

Stars 把这段放在 `ViewAOI.OnDoPathMove` 里：View 移动 Transform，再用 `m_entity.SetCurrentPos(...)` 把地面高度写回。它能工作，但移动依赖 View 存在；`ReleaseView` 或 View 加载失败会连带影响移动。本文建议把这段提取成客户端移动系统，View 只读结果。

### 5.6 View 如何获取位置与插值

位置写入 Entity 的客户端运动状态后，View 不应每帧直接读 Entity 并 `Lerp` 到最新值。推荐一条独立的 ViewSync：

```text
ClientMovementSystem（fixed tick）→ EntityMotion.ClientPosition + snapshot(tick/time)
                                            │
ViewSync（render frame）────────────────────┘
  ├─ 本地玩家：使用预测位置，必要时平滑校正
  ├─ 远程实体：快照缓冲，按 now - interpolationDelay 插值
  └─ 输出 ViewMotionState → EntityViewInstance.ApplyMotion
```

原则：

- 逻辑 tick 与渲染帧率分离；ViewSync 用前后两个快照插值。有服务器时间戳时按服务器时间，没有时按接收时间加固定表现延迟，不直接读“最新值”。
- 本地玩家与远程实体分开：本地预测/回滚，远程延迟插值；不要一套 `Lerp` 走天下。
- `Lerp` 的 t 必须按时间计算（例如 `1 - exp(-k * dt)`）或用时间戳插值，不能用固定 `0.1/0.2`。
- View 可以做小幅视觉平滑，但不拥有位置，也不写回。
- 快照至少包含 `ClientPosition`、Yaw、MoveMode；能拿到服务器 Tick/Time 时一并保存，否则用接收时间和本地平滑时钟。需要动画时再加动作阶段。
- 若用拉取而不是推送，给 View 一个只读的 `MotionSnapshot` 来源，不要暴露整个 Entity。

为什么不直接每帧读 Entity：

- 逻辑 30Hz、渲染 60Hz 时会出现阶梯；
- 网络抖动需要缓冲，直接追最新值会橡皮筋；
- 本地玩家需要预测和服务器校正，不能和远程同一策略；
- View 释放/加载不应影响运动，多 View 需要共享同一状态。

## 6. 生命周期与池化

实体和 View 都由 `RecycleFactory` 复用，事件订阅和 pending 状态必须在结束路径清理，否则复借后会收到旧回调。

```text
创建实体
  Session.Create → Entity.OnCreate
  业务/Presenter 订阅实体事件

请求表现
  Session.RequestView(id) → EntityView.RequestModel → PrefabView.LoadBound（异步）
  Presenter 推送最新快照（可早于实例）

实例就绪
  EntityViewInstance.OnInstanceReady
    → EntityView.Bind
    → ApplySnapshot(pending)
    → 重放未过期事件

释放表现
  Session.ReleaseView
    → ViewFactory.Release
    → EntityViewInstance.OnRelease：清空 pending / 解绑 / 丢弃事件
    → 逻辑实体保留，可再次请求

退役实体
  Presenter 退订并清理该 ID
    → EntitySession.TryRelease 交由 EntityFactory 摘下两张表中的旧记录
    → EntityFactory.Release 摘实体索引
    → Entity.OnRelease，finally 清零自身字段
    → 实体清理成功即提交回收
    → 会话关闭已摘下的旧表现（实体释放失败也执行）
    → 帧末回收
```

约束：

- Presenter 在实体创建时订阅、在 `TryRelease` / `Close` 前退订；不能依赖 GC。
- Entity 的结束路径应清空自己暴露的事件：已有事件由所属类型在 `OnRelease` 期间清理；不能只依赖 Presenter 一定退订。
- `EntityViewInstance.OnRelease` 必须清空 `pendingSnapshot`、事件队列和 `EntityView` 引用。
- `ReleaseView` 后 Presenter 只丢弃 View 引用，不解除实体订阅；同一 ID 再次请求时重新推快照。
- 清理失败的对象按现有规则不回到库存，不能把带旧订阅的对象当成干净库存。

## 7. 与 Stars 的对比

Stars 的做法不是“事件队列”，而是“View 壳先建、事件先订阅、能立即应用的状态先落到根节点/状态机”：

| 维度 | Stars | 本文建议 |
| --- | --- | --- |
| View 创建 | `ViewAOI` 先同步创建，模型通过 `CreateModelAsync` 异步加载 | 相同：托管 View 控制器先于 Unity 实例存在 |
| 事件订阅 | `Create` 内 `OnEventListener` 在模型加载前订阅实体 action | 相同：Presenter 在实体创建后立即订阅 |
| 位置/朝向 | 直接改 View 根节点或 `m_ModelOffset`，模型加载后继承最新值 | 用快照在就绪时应用，效果相同但状态来源更明确 |
| 地形高度 | `ViewAOI.OnDoPathMove` 移动 Transform 后 `SetCurrentPos` 写回 Y | 客户端移动系统写 `ClientPosition`，View 只读 |
| 动画 | `AnimStatePlay` → 状态机；`dirtyState` 下一帧应用；`m_LastChanageTime` 丢弃过期动画加载 | 状态 + 阶段快照；就绪时按已播放进度应用 |
| 模型未就绪 | `VitalState.OnEnable` 在 `Animancer == null` 时记录日志并返回 | 先保存快照，实例就绪后再应用 |
| 模型就绪回调 | `ActionOnViewCreateFinish` 主要做模型高度、相机、声音、脚印等初始化 | 保留装配回调，另加 `ApplySnapshot` |
| 事件回放 | 没有统一队列；初始动画可能被吞掉 | 瞬时事件用 TTL 有界队列，其余用当前状态 |
| 结果 | 根状态不丢，动画可能丢；依赖后续状态变化接上 | 减少丢失，但不承诺补全已经结束的演出 |

Stars 的关键源码入口（相对于 Stars 根目录）：

- `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs`：`Create`、`OnEventListener`、模型加载回调。
- `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/ViewVitalAnim.cs`：`PlayAnim`、`OnEnterFrame`、`AsyncLoadAnimCallBack`。
- `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/ViewState/VitalState.cs`：`OnEnable` 对 `Animancer` 的空检查。
- `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewVitalNPCNormal.cs`：`OnActionOnViewCreateFinifh`。
- `Assets/Scripts/StarGame/Game/Entity/Factory/EntityLocalDynamic.cs`：本地实体用 `ActionOnViewCreateFinish` 初始化表现。
- `Assets/Scripts/StarGame/Game/Entity/Factory/EntityRemoteDynamic.cs`：`ServerPosition` 与 `CurrentPos` 的区分，以及 `SetCurrentPos` 的最终位置语义。

可借鉴：

- View 控制器与模型实例分离；
- 事件订阅早于加载；
- 过期异步结果按时间戳丢弃；
- 模型就绪回调只做装配，不承担玩法逻辑。

不要照搬：

- 具体 View 持有具体 Entity 的直接引用；
- 没有统一事件策略、依赖后续事件“接上”的隐式补偿；
- 把模型相关的一次性事件消费掉且不重试。

## 8. 移动链路：Stars 分析与目标设计

> 本节是移动专题。5.5 和 5.6 给出通用边界；这里记录 Stars 的实际移动分类、已确认问题和目标设计。后续移动细节继续补充在本节，不另建副本。

### 8.1 Stars 的移动分类

Stars 不是一套统一移动系统，而是多条链路共享同一个 `LerpMover1`、`CurrentPos` 和动画状态：

| 类别 | 入口 | 谁执行移动 | 谁写回 Entity |
| --- | --- | --- | --- |
| 服务器坐标属性 | `OnAOIPositionChange` → `ServerSetPosition` → `MoveByServerNew` | View 的 `OnThdPersionMove`、`OnForceMove` | View 调 `SetCurrentPos` |
| 服务器路点 | `PathPoses` + `CurrPathIndex` → `FindPathPoints` → `DoPathMove` | View 的 DOTween | 每段插值都写 `SetCurrentPos` |
| 本地摇杆 | `InputManager` → `PlayerCtrlGroup` → `ClientSetMoveByFixFrame` | View 的 `CharacterController.Move` | `SetCollY_FilterSSPData` |
| 点击寻路 | `HeroEntityBase.FindPath` → `SetWayPointData` | 同服务器路点 | 同服务器路点 |
| 强制位移 | `DoForceMove` | `ViewVitalNPCNormal.OnForceMove` | `SetCurrentPos` |
| 技能位移 | `DoSkillPathMove` → `OnSkillMove` | View | 每段插值都写 `SetCurrentPos` |
| 第三人称逐帧 | `DoThdPsnMove` | View 的 `OnThdPersionMove` 队列 | 每段插值都写 `SetCurrentPos` |
| 黑洞/模拟移动 | `m_EntityServerFrameMoveDir`、`IsSimulateMove` | View 的 CharacterController | 写 `SetCurrentPos` |

### 8.2 已发现的问题

1. **表现层承担移动模拟。**
   `ViewAOI.OnDoPathMove` 在 DOTween 更新中直接 `SetCurrentPos`；`ViewVitalNPCNormal.OnThdPersionMove` 同样；`ViewVitalHeroNormal` 用 `CharacterController.Move` 做本地玩家物理后调用 `SetCollY_FilterSSPData`。View 被释放、加载失败或隐藏时，移动可能停；逻辑帧率依赖 View 更新。

2. **多个写者，没有唯一仲裁。**
   服务器坐标、路点、强制、技能、摇杆都写 `CurrentPos`。`OnForceMove` 里的 `LerpMover1.Kill(false)` 被注释掉，`ViewVitalHeroNormal` 的注释也明确写着“强同步拉回目前并没有打断客户端 DoTween，这是个显式存在的逻辑bug”。旧 tween 可以继续推动位置并再次写回。

3. **世界坐标和本地坐标混用。**
   `OnForceMove` 使用 `transform.position`（世界），路径和第三人称使用 `transform.localPosition`（本地）；`KillLerpMover_StopInPlace` 里先取 `transform.position`，随后又用 `transform.localPosition` 写回逻辑。只要 View 父节点不在原点，就可能错位。

4. **Y 轴没有单一权威。**
   `InvokeNextPointTarget` 中 `nextMovePoint.y = CurrentPos.y` 丢掉路点 Y；路径完成时又用 `transform.localPosition.y` 写回。服务器不关心 Y、客户端用地面检测/物理算 Y，但“谁负责、何时覆盖”没有统一规则。

5. **网络时序假设过于理想。**
   `OnAOICurrPathIndexChange` 的注释写明“基于网络不波动”“延迟固定时间处理”。第三人称队列没有时间戳，并用 `Mathf.Pow(..., ThdPersionDataCache.Count)` 按积压数量加速。真实 MMO 的抖动、乱序、丢包下容易出现追帧、回退和速度不自然。

6. **移动状态和动画状态互相打补丁。**
   `Is_MainPlayer_FindingPath` 可能在 DOTween 结束前被置 false，代码中已有临时补丁并注明“移动代码最好重构”；`ResetToIdleState`、`BreakFindPath`、零值停止哨兵和动画状态切换互相影响。

7. **分支膨胀和性能开销。**
   `OnAOIPositionChange` 和 `MoveByServerNew` 区分主角、怪物、机器人、黑洞、禁移、禁转向、子弹等分支；`SetCurrentPos` 每次插值都会触发 `OnPosChange`、`WorldItemChecker.NeedRefUICommand` 等下游通知，实体多时成本明显。

> 以上问题均有代码或作者注释依据；具体复现条件、影响范围和修复优先级仍需结合实际场景验证。

### 8.3 目标设计

移动归属客户端模拟层，不归属 View：

```text
EntityMotion
├─ ServerPosition     // 服务器权威快照，通常只有 XZ 可信
├─ ClientPosition     // 客户端导航/地形/预测后的最终位置，XYZ
├─ Velocity
├─ Yaw
├─ MoveMode           // Idle / Path / Joystick / Force / Skill / Dead
└─ ServerTick / Time  // 可选；协议不提供时用接收时间，精度受限
```

规则：

- `ServerPosition` 由网络同步写，`ClientPosition` 只由客户端移动系统写，且只有一个写者。
- 移动系统在固定逻辑 tick（频率待定）执行路径跟随、摇杆输入、导航、地形高度采样和本地预测；写 `ClientPosition`，不操作 View。
- ViewSync 在渲染帧读取快照并插值，再调用 `EntityViewInstance.ApplyMotion`；View 不直接读 Entity。
- 本地玩家用预测 + 服务器校正；远程实体用快照缓冲 + 延迟插值。
- 强制位移、技能位移、路径移动和摇杆都进入同一个移动状态机，切换时显式取消旧路径、旧队列和旧 tween 等价状态。
- 服务器不关心 Y 时，Y 是客户端模拟结果；如果服务器玩法需要 3D 判定，必须扩展协议并明确 Y 的权威归属。

### 8.4 MMO 数据流

```text
服务器快照（XZ、速度；tick 可选） ──┐
服务器路点/路径 ───────────────┤
本地摇杆/点击输入 ─────────────┼─→ ClientMovementSystem（固定 tick）
世界查询（导航/地形/碰撞） ────┘        ├─ 路径跟随
                                        ├─ 本地预测/服务器校正
                                        └─ 写 EntityMotion.ClientPosition
                                                    │
                                              ViewSync（渲染帧）
                                                ├─ 本地：预测位置
                                                ├─ 远程：快照缓冲/延迟插值
                                                └─ ViewMotionState → View
```

### 8.5 与 Stars 的取舍

保留：

- `ServerPosition` 与客户端最终位置分开；
- View 壳早于模型建立、事件订阅早于加载；
- 动画状态 latest-wins、过期异步结果丢弃；
- 模型就绪回调只做装配。

不要照搬：

- View 执行移动并反写 Entity；
- 多套移动通道各自维护 tween/队列；
- 无时间戳的队列加速和“网络不波动”假设；
- world/local 混用；
- View 生命周期决定移动是否继续。

### 8.6 协议约束下的移动仲裁

当前协议事实：

- 服务器坐标状态、路点数组、强同步、技能位移是不同协议，可能几乎同时到达；
- 只有技能释放消息带释放时间和释放坐标；
- 其它坐标没有服务器时间，满足条件就推送；TCP 有心跳、无丢包，但会突发和延迟；
- 服务器帧率可能 15/20，客户端 tick 不同；
- 原子锁是玩家状态锁：锁期间客户端表现不移动，服务器坐标先存；
- 子弹移动和生命周期由服务器驱动。

因此不能假设所有消息都有时间戳，也不能让各协议直接写同一份位置。

#### 8.6.1 消息分类

| 消息 | 时间信息 | 客户端处理 |
| --- | --- | --- |
| 状态坐标 | 无 | 更新 `ServerPosition`；最新值覆盖旧值；不逐条播放；锁期间存 pending |
| 路点数组 | 无 | 按路径内容/index 合并；同路径保留当前段，不同路径在安全点切换；不按到达顺序逐点加速；锁期间存 pending |
| 强同步 | 无 | 权威校正；取消路径/技能位移补间；锁期间存 pending |
| 技能释放 | 有释放时间和坐标 | 按技能时间轴调度；取消旧路径；使用服务器 `SkillOrigin`；应用锁 |
| 技能位移 | 随技能 | 按技能时间轴执行；不与普通移动队列混用 |
| 子弹 spawn/destroy | 无或部分 | 服务器驱动；插值位置；destroy 不带最终位置时在最后权威位置收尾 |
| 原子锁 | 状态 | 门控普通移动；锁期间不表现移动；解锁应用最新 pending |

#### 8.6.2 单一仲裁者

所有移动消息进入同一个 `MovementArbiter`，View 不再直接写位置：

```text
Idle / Joystick / Path / SkillMove / Locked / Forced / Dead
```

- 锁期间：普通输入和服务器坐标都不表现；只保存最新的 pending 位置/路径。
- 技能释放：取消旧路径和旧补间；以服务器 `SkillOrigin` 为准；进入锁或技能位移。
- 强同步：取消路径/技能位移补间；锁期间只保存。
- 路点数组：按路径内容/index 合并；同路径只裁剪已消费点，保留当前段；不同路径在安全点切换。
- 状态坐标：最新值覆盖旧值；只在没有更高优先级移动时做校正。
- 子弹是独立运行时，不参与角色移动仲裁。

没有跨协议序号时只能按到达顺序加优先级；若服务器允许新增字段，建议所有移动消息带单调 `Seq` 或 `ServerTick`；若不能改协议，只能使用客户端内部序号，无法还原服务器时间。

#### 8.6.3 路点、index 与坐标

- 路点数组 + index 是“路径 + 服务器当前目标”，不是逐点时间采样。客户端沿路径按速度移动；不按队列长度加速，这样网络堵塞后一次收到多个点也不会忽快忽慢。
- index 是服务器当前的目标点下标：服务器正在前往 `points[index]`，`points[index+1]` 是到达后的下一个点。它不是已到达点，也不是时间戳；不能命令客户端瞬移到 index 点。
- 首次进入/AOI 首次创建：客户端落在服务器坐标（首次出现不算瞬移），目标 `points[index]`，不是吸附到 index 点再走向 index+1；运行中同一条路径的 index 只能裁剪已消费点，不能跳。
- 同一条路径的 index 更新：只裁剪已经消费的点，保留当前段和当前补间。index 相同或落后时忽略；index 前进时不要清空路径、不要瞬移到 index 点，当前段走完后再跳过已消费点；落后太多才考虑追赶或校正。
- 服务器路径不带版本。新路径只能用数组前缀/后缀和几何连续性判断是否同一路径；不同路径在 index 到达后应用（路点数组先到只缓存），以服务器坐标 + `points[index]` + `points[index+1]` 为当前方向，用客户端当前位置投影选前方顶点；不要直接“清空 + 从 index 重建”，那会切掉弯道。
- 因为服务器不给 PathId，客户端只能用数组前缀、点数、首点位置和几何连续性判断；无法判断时宁可在当前段结束后切换。
- 服务器重规划路径时，index 是服务器当前目标点，可能回到 0 或变化。不能把“新路径 + index”直接当成从 index 点重新出发：以服务器坐标 → `points[index]` → `points[index+1]` 为权威方向，把客户端当前位置投影到该折线，选前方最近顶点；入口相对当前移动方向只许向前，没有前方候选时保持当前段，延后到段末安全点再按最近点接入，并保留弯点。服务器只发剩余后缀时按同路径合并，index 按后缀偏移映射。
- index 可能早于路径数组到达，也可能晚于路径（Stars 的常见顺序是坐标 → 路点 → index）；两种情况都先缓存，index 到达时再应用新路径；同一帧多个 index 只处理最后一个，避免多次 kill/restart。
- Stars 当前是 `Clear_FollowUp_Target` 清空 `FindPathPoints`，`ContinuousEnterWaypointDataByIndex(index)` 重新入队，`DoPathMove` 再 `KillLerpMover_StopInPlace`，所以每次 index 更新都会切当前段；这是移动不同步的直接原因。
- 建议记录 `pathHash/首点/点数/index/当前段/位置/tween kill-start` 的移动 trace；现仓库没有运行日志文件，相关日志点多为注释。
- 状态坐标是校正量，不是移动段。最新值覆盖旧值；不逐条播放；用固定表现延迟和小幅平滑吸收抖动。
- 强同步是纠错，不是路径；直接取消当前移动并校正。
- 技能/强同步是允许主动打断路径的高优先级事件；普通 index 更新不能打断弯道。锁期间任何位移（含击退/技能位移）都不允许。
- 没有服务器时间时无法精确还原服务器到达每个点的时间；路径 + index 合并、最新值覆盖和固定延迟是当前协议下的近似。要根本解决，需要给移动消息加序号或 tick。

#### 8.6.4 原子锁

- 锁开始：停止普通移动，取消路径和补间；摇杆输入丢弃或缓存。
- 锁期间：服务器下发的坐标和路点只保存为 pending，不驱动表现；技能效果可以播放，但角色不移动。
- 锁结束：应用最新的 pending 坐标或恢复 pending 路径；服务器数据优先。
- 锁事件迟到：立即停止；以最新服务器位置作为锁基准，锁期间不再移动。
- 锁冻结的是位移/转向等 locomotion，不是动画/VFX；技能动画仍可播放。
- 锁期间 ViewSync 也冻结：不执行视觉追赶或平滑，否则看起来仍在移动；解锁后再按 pending 校正。
- 技能释放和锁同时到达时，技能是最高优先级：先把服务器 `SkillOrigin` 写入 `ClientPosition`，再进入锁；位置校正只能在锁生效前完成，锁生效后不做任何位移。
- 锁开始时 `VisualPosition` 如果还落后：≤0.5m 可保留视觉差；>0.5m 在锁前对齐（技能激活例外）；锁生效后才到达则等解锁或服务器强同步。
- 锁期间任何位移都不允许，包括技能位移、击退、闪现；这些事件先记 pending，解锁后再执行。击退也必须先解锁再击退。

Stars 的客户端实现是在 `OnAOICurrPathIndexChange` 检查 `Data.Is___ForbidMove`，锁住时不启动路径；解锁时 `OnBattleStateChange` 如果还有 `FindPathPoints` 就调用 `ClientExecuteWayPoint(false,false)` 继续。服务器坐标在锁期间通过 `ServerSetPosition(value,false,false)` 只存不表现。思路是对的，但检查分散在路径、摇杆和 View 多处，并且有技能位移/强同步补丁，应该收敛成一个锁状态。

#### 8.6.5 技能释放与怪物路径

- 技能释放是最高优先级：打断当前路径、补间和当前普通动画，随后播放技能动画，由技能状态接管移动。
- 技能消息带 `CastTime`/`SkillOrigin`；客户端按时间锚点调度，不用收到消息时的当前位置当施法点。
- `SkillOrigin` 先写入/校正 `ClientPosition`，再交给 ViewSync 决定视觉策略；不能直接写 `VisualPosition`。
- 误差判断分两层：逻辑误差看 `ClientPosition` 与 `SkillOrigin`，用于决定校正；视觉误差看 `VisualPosition` 与 `SkillOrigin`，用于决定平滑/追赶/瞬移。不要把两者混成一个距离。
- 误差距离优先按 XZ/平面计算；Y 轴差异单独处理，不能把服务器缺失或不可信的 Y 当成真实水平误差。
- 逻辑位置始终以 `SkillOrigin` 的 XZ 为准，Y 由地形决定；误差按 XZ 计算。
- 视觉误差 ≤0.5m：不做位置修正，技能立即在 `SkillOrigin` 播放，然后进入锁；模型允许保留 ≤0.5m 的视觉差。
- 视觉误差 >0.5m：在进入锁之前把 `VisualPosition` 对齐到 `SkillOrigin`（技能激活例外），再进入锁；这是锁前校正，不算锁期间位移。
- 如果锁已经生效才收到技能且误差 >0.5m：不能移动；只能等解锁、请求服务器强同步或延后技能表现，锁期间不做视觉追赶。
- 逻辑事件（技能开始、扣血、后续状态）不等待视觉校正；视觉对齐只发生在锁前，锁期间不追。
- 不采用“先让客户端走到服务器坐标再放技能”：这会把后续输入、动画和事件全部排队，导致整体异步；服务器给施法原点和时间、客户端按阈值校正，更符合动作游戏。
- 怪物沿路点走完再放技能：如果技能事件到达时客户端还没到 `SkillOrigin`，以技能事件为准，取消剩余路径并校正到 `SkillOrigin`；普通路径 index 更新不能覆盖技能事件。
- 自己主动释放：可以本地预测；服务器返回 `SkillOrigin` 后，XZ 误差 ≤0.5m 不强制修正，>0.5m 在锁前对齐或按服务器强同步处理，锁期间不移动。
- 服务器强制释放和其他玩家/怪物：使用服务器 `SkillOrigin` 和锁；技能内带时间的效果按技能时间轴执行。

#### 8.6.6 子弹

- 当前客户端控制子弹移动和销毁，服务器只发创建/销毁；客户端不知道权威终点时，不能把本地预测目标当成事实。
- 服务器帧率 15/20 时，按收到的位置样本插值，不把每个样本当成一段固定时长补间。
- `BulletDestroy` 是权威：提前到达时立即停止逻辑，播放命中/消失；视觉可以做极短收尾，但不能继续造成伤害，也不能继续飞向客户端预测的 100。
- destroy 迟到：立即停在最后权威/当前视觉位置，不要反向飞回；已销毁的子弹用 `RuntimeId` 拒绝迟到更新。
- 当前协议不带最终位置，客户端不能依赖 destroy 提供终点；只能在最后权威位置结束并播放短收尾。
- 未来若服务器允许，再考虑客户端按 spawn 参数模拟轨迹、服务器只创建/销毁并带最终位置/原因/tick；当前实现不做这个依赖。

#### 8.6.7 协议最小补充建议

- `Seq`/`ServerTick` 若服务器允许新增则优先使用，至少用于丢弃过期消息和跨协议排序；如果服务器协议完全不能改，只能做客户端内部序号，不能还原服务器时间。
- 当前 `BulletDestroy` 不带最终位置，客户端不能依赖它；只能停在最后权威位置并做视觉收尾。
- 原子锁可增加开始/结束标记；技能释放已有时间，保持。
- 没有这些字段时，路径合并/裁剪、最新值覆盖、固定表现延迟和锁门控仍可工作，但无法精确对齐服务器时间。

验收场景：突发坐标、路点突发、移动中迟到技能锁、锁期间服务器坐标、怪物路点未走完就放技能、子弹提前/迟到销毁、重复/过期消息。

#### 8.6.8 运动组件分层

- `MovementController`：唯一写 `ClientPosition` 的组件；管理输入、路径、服务器校正、锁和技能位移。
- `PathFollower`：保存路径版本、当前段和段内进度；只推进路径，不操作 View。
- `ServerCorrectionBuffer`：锁期间保存 pending 位置/路径，解锁后交给 MovementController。
- `ViewSync`：读取 `ClientPosition` 快照，拥有 `VisualPosition`；按 `CorrectionPolicy` 选择平滑、追赶、瞬移或冻结。
- `EntityView`：只应用 `VisualPosition` 和动画，不读逻辑位置，不写回。

MovementController 状态建议：`Normal / SkillActivation / Locked / Forced / Dead`。`SkillActivation` 负责把 `SkillOrigin` 写入 `ClientPosition` 并请求一次视觉激活（小偏差直接对齐，中/大偏差混合或淡出）；技能带锁则进入 `Locked`，否则回到 `Normal`/`SkillMove`。`Locked` 期间 `ClientPosition` 冻结，服务器坐标/路径进 pending，ViewSync 策略固定为 `Freeze`。

所有权规则：MovementController 不读 `VisualPosition`，ViewSync 不写 `ClientPosition`，两者没有反馈环。多个 View 共享同一份 `ClientPosition`；视觉平滑可以统一在 ViewSync 做，也可以按 View 做，但不影响逻辑。

建议把 `VisualPosition` 实现为 `ClientPosition + VisualOffset`：普通移动 `VisualOffset = 0`，摇杆只改变 `ClientPosition`；服务器校正/技能激活时把旧视觉位置与新 `ClientPosition` 的差记入 `VisualOffset`，再按策略衰减或冻结。这样摇杆永远不直接改 `VisualPosition`，视觉层也不会变成第二个移动权威。

- `VisualPosition` 是当前渲染位置，不是终点；终点是 `ClientPosition`。Transform 不自己 lerp 到 `VisualPosition`，而是每帧接收 ViewSync 计算出的当前值。

例 1（≤0.5m）：`ClientPosition = 100`、`VisualPosition = 100`，收到 `SkillOrigin = 100.4`。逻辑位置变成 100.4，视觉误差 0.4m，不做强制修正；技能立即播放，然后进入锁。

例 2（>0.5m）：`ClientPosition = 100`、`VisualPosition = 100`，收到 `SkillOrigin = 102`。逻辑位置变成 102；在进入锁之前把 `VisualPosition` 对齐到 102（技能激活例外），再进入锁。锁期间不追、不移动。

View 只应用 `VisualPosition`，Transform 不自己 lerp 到目标。若允许 ≤0.5m 的极短平滑，可用 `MoveTowards` 或指数衰减，速度按时间计算，不按帧数。

### 8.7 移动专题待讨论

1. 客户端移动系统用固定 tick 还是渲染帧驱动，tick 频率是多少？
2. 服务器不带 PathId/版本；同路径靠数组前缀/几何连续性判断，重规划和 index 重置如何避免切断弯道？（前缀/后缀/前方守卫已落地，见 §8.7.1；循环/重复几何歧义仍需确认）
3. Y 已确定为地形/导航采样；采样频率、导航查询归属和地形缺失时的降级仍需明确。
4. 本地玩家的校正策略：直接平滑、回滚重放，还是分距离分级？
5. 远程实体的插值延迟、缓冲深度、断流外推上限。
6. 强制位移、闪现、技能位移、击退、黑洞等特殊移动的取消与优先级规则。
7. 碰撞、导航和地形查询由谁执行：移动系统、独立 motor，还是场景服务？
8. 多 View、AOI 进入/离开和 View 迟到时的快照策略。
9. 原子锁期间 pending 坐标/路径在解锁时如何应用：最新位置、恢复路径，还是由服务器再下发一次？
10. 击退/技能位移/闪现在锁期间记 pending，解锁后执行的顺序、是否需要合并，仍需明确。
11. 当前 bullet destroy 不带最终位置；客户端收尾窗口、命中特效位置和提前销毁距离如何记录？
12. Seq/Tick 的来源：服务器字段还是客户端内部序号？服务器协议不能改时只能本地排序。
13. 0.5m 内是否允许极短视觉平滑；>0.5m 且锁已生效时如何降级（等解锁/服务器强同步）？
14. 当前客户端子弹在服务器提前销毁时的视觉收尾窗口；未来客户端模拟 + 服务器创建/销毁的协议形态。
15. 服务器 15/20 帧时，子弹位置样本的插值、外推上限和断流兜底。
16. index 在运行中是否只作为 trim hint；是否只在 AOI 首次进入和路径重规划时使用？
17. 原子锁与视觉对齐：0.5m 内保留视觉差，>0.5m 锁前对齐；锁前对齐是否算技能激活例外？
18. VisualPosition 的所有权：ViewSync 统一计算，还是每个 View 各自平滑？多 View 是否共享同一视觉状态？
19. `SkillOrigin` 与 `ServerPosition` 的优先级：同一次施法是否总是以 SkillOrigin 的 XZ 为准？Y 已定为地形。
20. 锁期间技能激活的视觉例外：哪些情况允许短混合，哪些只能淡出/瞬移，谁来决定？

#### 8.7.1 已确认：路径重规划安全切换（2026-12-09）

- `index` 是服务器当前目标点（正在前往的点），`index + 1` 是下一点；首次进入/AOI 创建落在服务器坐标，目标 `points[index]`。
- 新路径在 index 到达后应用；方向为服务器坐标 → `points[index]` → `points[index+1]`，用客户端当前位置投影选前方顶点。
- 重规划入口相对当前移动方向只许向前；投影钳制在弯点时取弯点，不跳过弯道。
- 没有前方候选时保持当前段，延后到段末安全点再按最近点接入；延后期间的 index 只属于新路径。
- 服务器只发剩余后缀时按同路径合并，index 按后缀偏移映射到当前数组。
- 证据：S16–S19，19 个 EditMode 场景通过；详见 [实体与表现驱动交接](entity-view-driving-handoff.md) §0.2 与 [Unity EditMode 测试报告](unity-test-report.md)。

## 9. 候选方案与取舍

| 方案 | 关系 | 优点 | 代价 |
| --- | --- | --- | --- |
| Session 直接转发 | Session → Entity + View | 改动最小，现有结构即可 | Session 逐渐知道所有玩法事件，容易变成上帝类 |
| **Feature Presenter（推荐）** | Presenter → Entity + View；Entity 与 View 互不引用 | 玩法事件归玩法，通用层干净 | 需要 Session 暴露 View 句柄或绑定通知 |
| View 持有 Entity（Stars） | View → Entity | 实现直接，事件订阅方便 | 具体 View 依赖具体 Entity；多 View 重复订阅；池化生命周期风险 |

当前只有一个主模型 View，可以先实现一个最小 Presenter；不要提前为每个玩法建立接口层。出现第二种 View（图标、影子、独立特效）或需要测试替身时，再引入 `IEntityView` 之类的窄接口。

## 10. 最小落地范围（未实施）

1. **Entity**：增加运行时状态读取（快照）和变更通知；事件在结束路径清空。快照至少覆盖 `ServerPosition`、`ClientPosition`、最近一次 `SkillOrigin`、`Yaw`、`MoveMode` 和必要的表现状态。
2. **EntitySession / EntityViewSet**：`TryGetView` 已增加；仍需 `ViewBound` / `ViewReleased`，或让 `RequestView` 返回 `EntityViewInstance`。不把玩法事件放进 Session。
3. **新增玩法 Presenter**：在具体 Feature 下实现订阅、快照推送、事件转发和退订；不修改 `ViewObject` / `ViewFactory`。
4. **EntityViewInstance**：增加 `pendingSnapshot` 与 `ApplySnapshot`；`OnInstanceReady` 应用；`OnRelease` 清空。
5. **EntityView**：增加应用位置、朝向、动作阶段的方法；保持 MonoBehaviour 只做表现适配。
6. **测试**：覆盖晚绑定、技能在途、技能已结束、释放表现、退役、池化复借、无 View 场景。
7. **首个移动接入时的边界**：客户端移动系统统一处理服务器路点、摇杆输入和地形高度，写 `ClientPosition`；不要把导航和地形高度放进 `EntityViewInstance`。

本轮 M4 范围不做（不是最终需求排除）：

- AOI、服务器同步、LOD、距离裁剪；
- 多主模型 View、图标/影子/特效的统一调度；
- 全链零 GC、请求记录池化；
- 具体角色、技能、状态机玩法内容。

后续已确认：全局 View 调度、AOI/服务器生命周期和 View 根节点必须实现；当前只有 `EntityViewScheduler` 空骨架，具体方案见 [实体表现地址与换装交接](entity-view-address-and-swap-handoff.md)。

## 11. 验收场景与风险

### 11.1 必须覆盖的场景

| 场景 | 预期 |
| --- | --- |
| View 先就绪，实体后移动 | View 跟随最新位置，不重复创建 |
| View 未就绪，实体移动 | 就绪时应用最后一次快照，不出现回跳 |
| 服务器只发 XZ，客户端需要地形 Y | 移动系统写 `ClientPosition`；View 只读；`ReleaseView` 不停止移动 |
| View 未就绪，技能开始并结束 | 不进入卡死的施法状态；应用当前 Idle/Dead |
| View 未就绪，技能仍在起手 | 从当前阶段进入，不从头重播 |
| `ReleaseView` 时技能在途 | View 结束后不再收到回调；实体保留，可再次请求 |
| `TryRelease` 时加载在途 | 迟到结果回收；Presenter 已退订 |
| 池化复借 | 新借出的 Entity/View 不收到上一轮的订阅、pending、VisualOffset 或锁状态 |
| 没有 View | 逻辑正常推进，不产生空引用 |
| 同路径 index 前进 | 只裁剪已消费点，当前段和 tween 不被 kill，不切弯道 |
| 路径重规划且 index=0 | 当前位置投影到新路径，选前方点，不倒退、不跳过弯道 |
| index 先于路径到达 | 缓存 index，路径到齐再应用，不停止或乱走 |
| 锁期间收到坐标/路径 | 只进 pending，ViewSync 冻结，不移动 |
| 技能 100→100.4（≤0.5m） | `ClientPosition=100.4`；不强制视觉修正；技能播放后锁 |
| 技能 100→102（>0.5m） | 锁前把 `VisualPosition` 对齐到 102；锁期间不移动 |
| 技能 >0.5m 且锁已生效 | 不移动；等解锁或服务器强同步；不做视觉追赶 |
| 子弹提前销毁 | 逻辑立即停止，不继续伤害；视觉短收尾/命中 |

### 11.2 风险

- 同一帧多次状态变化的事件顺序和合并规则；
- TTL 取值、队列上限和丢弃策略的产品决定；
- Animator 对 `normalizedTime` / seek 的支持差异；
- Root Motion 或客户端插值反写逻辑时的权威归属；
- 事件在池化对象结束路径上未清空导致的串回调；
- 异步加载失败时快照和事件的保留/清理规则。

## 12. 待决定

1. 连续量采用每帧推送还是 Presenter 采样？
2. 技能阶段是否由逻辑层统一建模，还是各玩法自行定义？
3. 瞬时事件 TTL、队列上限和合并规则。
4. 是否需要 `IEntityView`，以及多个 View 的注册方式。
5. View → 逻辑的写回是否允许，若允许走哪个显式命令。
6. 服务器状态同步接入后，快照字段与网络同步字段如何对齐。

## 13. 关联文档

- [实体与表现驱动实现计划](entity-view-driving-implementation-plan.md)：阶段、文件、测试矩阵和 Code Review 检查点。
- [实体与表现驱动交接计划](entity-view-driving-handoff.md)：当前状态、已确认决策、未决问题和接手顺序。
- [实体模块交接](README.md)：当前源码契约、生命周期、测试与未验证项。
- [Stars 实体与 View 设计分析](../Stars/entity-and-view-analysis.md)：Stars 源码入口与取舍背景。
- [Stars 设计参考](../Stars/README.md)：Stars 文档入口。
- [工程规范草案](../Standards/ProjectConventions.md)、[C# 代码规范](../Standards/CSharpStyle.md)、[资源目录规范](../Standards/ResourceStructure.md)：实现时遵循的项目约定。

本文是设计提案，不代表已经实现或通过运行验收。具体源码事实以工作区代码为准；接入前先核对 [实体模块交接](README.md) 的最新状态。
