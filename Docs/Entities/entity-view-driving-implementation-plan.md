# 实体与表现驱动实现计划

> 状态：M4 原型核心已迁入项目层级，15 个 EditMode 场景通过；EntitySession/AppMain 集成、PlayMode、Addressables、网络与性能验收尚未实施。基于 [实体与表现驱动设计](entity-view-driving-design.md) 和 [交接计划](entity-view-driving-handoff.md)。最近更新：2026-12-09。

## 1. 目标

在不修改服务器协议的前提下，为实体与表现建立一条可验证的驱动链：

- 逻辑侧只有一个移动权威：`MovementController` 写 `ClientPosition`。
- 表现侧只有一个视觉权威：`ViewSync` 写 `VisualPosition`。
- 服务器坐标、路径数组 + index、强同步、技能释放、原子锁、子弹销毁都经过统一仲裁，不再由不同组件直接写位置。
- 路径更新不切断弯道；锁期间不表现移动；技能释放不被走路阻塞；子弹销毁不被客户端预测覆盖。
- 所有状态在池化复借前清理干净。

## 2. 非目标

- 不修改服务器协议、AOI 系统、网络层或服务器 tick。
- 不实现完整技能、战斗、AOI 或 LOD 玩法。
- 不追求全链零 GC；不在本轮引入第二套对象池。
- 不要求服务器补时间戳；没有时间时按设计文档的近似策略实现。

## 3. 约束

- 只有技能释放消息带释放时间和坐标；其它移动消息没有服务器时间。
- 坐标状态、路径数组、强同步、技能位移是不同协议，可能几乎同时到达。
- TCP 有心跳、无丢包，但会突发、延迟和队头阻塞。
- 服务器可能 15/20 帧；客户端 tick 可不同。
- 原子锁是玩家状态锁：锁期间任何位移都不允许，包括击退、闪现、技能位移；击退也要先解锁再执行。
- 子弹移动和销毁当前由客户端控制；服务器销毁是权威，且 destroy 不带最终位置。
- 服务器路径不带 PathId/版本；客户端只能用数组前缀/几何连续性判断。
- 技能偏差阈值暂定 0.5m（XZ）；Y 由地形/导航决定，客户端不直接手写 Y。
- 服务器现有协议不能改；Seq/Tick 是否可由服务器新增仍需确认。

## 4. 实施原则

1. **单一写者**：只有 `MovementController` 写 `ClientPosition`；只有 `ViewSync` 写 `VisualPosition`。
2. **View 不写逻辑**：`EntityView` 只应用视觉状态，不读 Entity、不写位置。
3. **路径优先合并不重建**：同路径 index 只裁剪已消费点；新路径按数组前缀/几何连续性识别，在安全点切换，不 kill 当前段。
4. **锁优先**：锁期间普通输入、服务器坐标、路径都不表现；只存 pending。
5. **技能优先**：技能释放取消普通移动；`SkillOrigin` 先校正 `ClientPosition`；XZ 误差 ≤0.5m 不强制视觉修正，>0.5m 锁前对齐；锁期间不移动。
6. **视觉不是第二套移动**：`VisualPosition = ClientPosition + VisualOffset`；普通移动 offset 为 0；Transform 不自己 lerp。
7. **可观测**：记录 pathHash/首点/点数/index/当前段/tween kill、SkillOrigin 误差、子弹提前销毁距离等，供验收和后续协议改进。

## 5. 实施阶段

### Phase 0：术语与基线冻结

- 固定字段：`ServerPosition`、`SkillOrigin`、`ClientPosition`、`VisualPosition`、`VisualOffset`。
- 明确 `SkillOrigin` 不是 `ClientPosition`；技能坐标先校正 `ClientPosition`。
- 建立移动 trace 开关：路径 hash/首点/点数/index、当前段、位置、tween kill/start、锁状态。
- 跑现有 EditMode/PlayMode 基线；记录当前失败/阻塞项。

验收：术语表评审通过；trace 能输出一次路径更新和一次技能校正。

### Phase 1：EntityMotion 与 MovementController 骨架

- 新增/扩展 Entity 运动数据：`ServerPosition`、`ClientPosition`、`Velocity`、`Yaw`、`MoveMode`、`SkillOrigin`（最近一次技能事件值）、`VisualOffset` 的归属边界。
- 新增 `MovementController`：唯一写 `ClientPosition`；先接普通移动和校正入口，不改变现有表现。
- `EntitySession` 提供 View 句柄或 `TryGetView` / View 绑定通知，供 ViewSync 使用。
- 不修改 `ViewObject` / `ViewFactory` 的通用职责。

验收：单测证明只有一个写者；池化复借时状态清空；现有行为不变。

### Phase 2：PathFollower 与路径合并

- 路径状态：`PathHash`、`Points`、`ServerIndex`、`CurrentSegmentIndex`、`SegmentProgress`；没有服务器 PathId。
- index 是服务器当前目标点（正在前往的点），index+1 是下一点；同路径 index 只裁剪已消费点，保留当前段和 tween；用数组前缀/后缀/几何连续性判断同一路径。
- 新路径：等 index 到达后应用，以服务器坐标 + points[index] + points[index+1] 为方向，用客户端当前位置投影选前方顶点，在安全点切换，保留切线。
- 首次进入/AOI 创建：落在服务器坐标，目标 points[index]。
- 处理 index 先于路径、路径先于 index、同帧多个 index、旧路径迟到。
- 不按队列长度加速；落后时有限速度追赶。

验收：路径重规划不倒退、不切弯；同路径 index 前进不 kill 当前 tween；旧路径被识别/丢弃。

### Phase 3：原子锁与 pending

- `MovementController` 增加 `Locked` 状态和 `ServerCorrectionBuffer`。
- 锁开始：取消普通移动/路径/tween；输入丢弃或缓存。
- 锁期间：服务器坐标/路径只进 pending；`ClientPosition` 不变；`ViewSync` 冻结。
- 锁结束：应用最新 pending 坐标或恢复 pending 路径；按误差选择平滑/校正。

验收：锁期间收到坐标/路径不移动；解锁后应用最新 pending；迟到锁立即停止。

### Phase 4：SkillActivation、ViewSync 与视觉偏移

- 技能事件：`SkillOrigin` 先写 `ClientPosition`；技能逻辑/动画立即开始。
- 增加 `SkillActivation`：XZ 误差 ≤0.5m 不做强制视觉修正；>0.5m 在锁前把 `VisualPosition` 对齐到 `SkillOrigin`；锁期间冻结。
- `ViewSync` 拥有 `VisualPosition`；普通移动 offset 为 0；校正时按 `CorrectionPolicy` 处理。
- 锁和技能同时到达：先 SkillActivation，再 Locked；锁期间禁止任何位移。
- View 只应用 `VisualPosition`，不自己 lerp。

验收：100→100.4 和 100→102 两个示例符合设计；技能逻辑不被视觉修正阻塞；锁期间不移动；Transform 没有独立位置插值。

### Phase 5：子弹兼容

- 当前模式：服务器 `BulletDestroy` 是权威；到达时立即停止逻辑，视觉可短收尾/命中，不继续伤害。
- 服务器 15/20 帧位置样本按插值处理，不逐样本补间。
- 记录提前销毁距离；不强行飞到客户端预测终点。
- 当前协议不带最终位置；不依赖 destroy 终点。未来若服务器允许，再考虑客户端模拟轨迹 + 创建/销毁 + 最终位置/原因/tick。

验收：提前销毁不继续伤害、不复活、不反向飞；迟到/重复消息被过滤。

### Phase 6：集成与验收

- 接入 AOI 风格突发坐标、路径重规划、技能锁、子弹提前销毁。
- 覆盖 §11 验收场景和设计文档 §8.6 的路径/锁/技能/子弹规则。
- 记录 trace 和 TRX；PlayMode 需真实 Prefab/Addressables 验证。

## 6. 建议类型与契约

以下为方向，不是最终 API：

```text
EntityMotion
├─ ServerPosition
├─ ClientPosition
├─ LastSkillOrigin
├─ Velocity
├─ Yaw
└─ MoveMode

PathState
├─ PathHash
├─ Points
├─ ServerIndex
├─ CurrentSegmentIndex
└─ SegmentProgress

ViewMotionState
├─ VisualPosition
├─ VisualYaw
└─ MotionMode

CorrectionPolicy
└─ None / Smooth / CatchUp / Snap / Freeze
```

`SkillOrigin` 建议作为事件值/最近值保存，不要混进 `ClientPosition` 的连续快照；应用后再更新 `ClientPosition`。

## 7. 文件与程序集

- 现有：`Assets/Game/Runtime/Features/Entities/Entity.cs`、`EntitySession.cs`、`EntityView.cs`。
- 现有：`Assets/Game/Runtime/Features/Views/PrefabView.cs`。
- 已迁入：`Assets/Game/Runtime/Features/Entities/Motion/`（EntityMotion、MovementController、PathFollower、ServerCorrectionBuffer、Vec3、地形接口、Diagnostics）。
- 已迁入：`Assets/Game/Runtime/Features/Views/Motion/`（ViewSync、ViewMotionState、CorrectionPolicy、VisualAlignmentRecord）。
- 已迁入：`Assets/Game/Runtime/Features/Bullets/`（BulletRuntime、BulletRegistry）。
- 运行时模块：`Features/Entities/Motion`（移动）、`Features/Views/Motion`（表现移动）、`Features/Bullets`（子弹）；测试与 Editor 工具独立。
- 模块边界：以上三个运行时模块当前未被 `Entity`、`EntitySession`、`EntityView`、`PrefabView`、`ViewFactory` 或 `ViewObject` 引用，属于已迁入未集成；接入点见交接 §0.1.1。
- 移动专题：设计、实现和接手顺序见 [移动同步设计与实现交接](movement-sync.md)。
- 测试：`Assets/Game/Tests/EditMode/MovementArbitration/`（19 个场景 + 测试替身 + NUnit 包装）；PlayMode 待接入实体会话后补。
- 保持 `ViewObject`／`ViewFactory` 的通用生命周期职责。移动逻辑留在移动模块，`PrefabView` 负责 Prefab 生命周期。

## 8. 测试矩阵

| 层级 | 覆盖 |
| --- | --- |
| EditMode/单测 | 路径合并/index 前进/重规划/整体在身后延后/剩余后缀/回环/重复点/index 先到、锁 pending、SkillOrigin 误差、VisualOffset 衰减、子弹销毁、池化清空 |
| PlayMode | Prefab 加载/替换、AOI 突发、移动中技能锁、路径重规划、ReleaseView/TryRelease、池化复借 |
| 手工/视觉 | 弯道不切、锁期间不移动、100→100.4/100→102 规则符合设计、Transform 不自己 lerp、子弹提前销毁不继续伤害 |

验收证据：测试 TRX、trace 日志、必要的录屏/截图；不能只报“工具返回成功”。

## 9. Code Review 检查点

- 只有 `MovementController` 写 `ClientPosition`。`EntityView` 与 `PrefabView` 只处理表现。
- 路径 index 更新不会 kill 当前段；无 PathId 时能靠前缀/几何识别旧路径。
- 锁期间坐标/路径进 pending，不表现移动；ViewSync 冻结。
- `SkillOrigin` 先进 `ClientPosition`，再走视觉策略；没有直接写 `VisualPosition`。
- `VisualPosition` 是当前值，Transform 不自己 lerp；普通移动 VisualOffset 为 0。
- 子弹 destroy 后逻辑停止，迟到消息不复活；不继续伤害。
- 池化复借清理路径、锁、VisualOffset、订阅和 pending。
- 测试覆盖设计 §11 的场景；没有用静态检查代替运行证据。

## 10. 风险与回退

- 无服务器时间：路径/index 只能近似；不承诺精确服务器到达时间。
- 无 PathId：只能用前缀/几何连续性推断；无法判断时等当前段结束。
- 锁与视觉激活边界：中/大偏差可能需要短混合/淡出/瞬移例外，需产品确认。
- 多 View：VisualPosition 统一在 ViewSync，避免每个 View 写逻辑。
- 性能：路径 trace、每帧 ViewSync 和多个 View 需测量；不做无依据的全链零 GC 承诺。

## 11. 完成定义

- 设计 §11 场景和 §8.6 规则全部有测试或明确未验证说明。
- 单一写者、路径合并、锁、技能原点、子弹销毁、池化清理均可从代码审查确认。
- 文档、实现和测试对同一术语（`ServerPosition`/`SkillOrigin`/`ClientPosition`/`VisualPosition`）一致。
- 不依赖服务器改动；如需协议补充，单独列建议，不阻塞当前客户端实现。

## 12. 关联文档

- [实体与表现驱动设计](entity-view-driving-design.md)
- [交接计划](entity-view-driving-handoff.md)
- [实体模块交接](README.md)
- [Stars 分析](../Stars/entity-and-view-analysis.md)
