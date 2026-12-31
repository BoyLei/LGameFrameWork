# 实体与表现驱动交接计划

> 状态：M4 原型核心已迁入项目层级，19 个 EditMode 场景通过；PathFollower 重规划前方守卫与 index 目标语义已按 Stars 约定修正；尚未接入 EntitySession/AppMain，未做 PlayMode/Addressables/性能验收。最近更新：2026-12-09。
>
> 地址清单、无缝换装、`EntityView` 和当前测试状态的最新交接见 [实体表现地址与换装交接](entity-view-address-and-swap-handoff.md)。

## 0. M4 代码优化交接（先读）

交接对象是已迁入项目层级的 M4 移动仲裁实现，不是工程外备份中的原始原型。开始优化前先核对当前工作区和以下路径。移动/同步专题的完整设计、实现与接手入口见 [移动同步设计与实现交接](movement-sync.md)。

### 0.1 代码地图

| 范畴 | 路径 | 说明 |
| --- | --- | --- |
| 运行时移动 | `Assets/Game/Runtime/Features/Entities/Motion/` | `EntityMotion`、`MovementController`（约 789 行）、`PathFollower`（约 732 行）、`ServerCorrectionBuffer`、`Vec3`、地形接口、`IVisualCorrectionSink`、`MotionSnapshot`、`MovementState`、`SkillCastMessage`、`Diagnostics`。 |
| 表现移动 | `Assets/Game/Runtime/Features/Views/Motion/` | `ViewSync`、`ViewMotionState`、`CorrectionPolicy`、`VisualAlignmentRecord`。 |
| 子弹 | `Assets/Game/Runtime/Features/Bullets/` | `BulletRuntime`、`BulletRegistry`。 |
| 场景测试 | `Assets/Game/Tests/EditMode/MovementArbitration/` | S01–S19 共 19 个场景，以及 `ScenarioRunner`、`ScenarioLoop`、`TestMotionRig`、`TestMotionRigPool`、`AnalyticTerrain`、`CheckList`。 |
| Editor 测试入口 | `Assets/Game/Editor/MovementTestRunner/EditorTestRequestListener.cs`、`Tools/run_unity_tests.sh` | 在已打开的 Editor 内调用 Test Runner API，不启动第二个 Unity 实例。 |
| 程序集边界 | `LGame.Game` / `LGame.Game.Tests.EditMode` / `LGame.Game.Editor` | 运行时在 `LGame.Game`；测试在 EditMode 测试程序集；Editor 监听器在 `LGame.Game.Editor`；`Assets/Game/Runtime/AssemblyInfo.cs` 向测试程序集开放 internal。 |
| 参考备份（工程外） | `/Users/dl/unity/Project3D-backups/entity-view-driving-v1-20261209/` | `minimaxM4` 是 M4 原始原型；另有 `cmpDsf`、`glm54`、`kimiK3`。只读参考，不属于 Unity 工程、不参与编译、不进入 git；不要复制回 `Assets`。 |

### 0.1.1 模块范围

M4 迁入代码目前只落在三个运行时模块；`Entity`、`EntitySession`、`EntityView`、`PrefabView`、`ViewMonoComponent`、`ViewFactory` 和 `ViewObject` 均未引用这些类型，当前处于已迁入、未集成状态。

| 模块 | 代码位置 | 职责 | 状态 |
| --- | --- | --- | --- |
| 实体移动 | `Assets/Game/Runtime/Features/Entities/Motion/` | `EntityMotion` 位置分层/快照；`MovementController` 唯一写 `ClientPosition`，仲裁输入/路径/锁/技能/位移；`PathFollower` 路径与 index；`ServerCorrectionBuffer` pending；`Vec3`、地形/视觉接口、`Diagnostics` | 已迁入，未接入 EntitySession/AppMain |
| 表现移动 | `Assets/Game/Runtime/Features/Views/Motion/` | `ViewSync` 拥有 `VisualPosition`/`VisualOffset`；`ViewMotionState`、`CorrectionPolicy`、`VisualAlignmentRecord` | 已迁入，未接入 `PrefabView` 或 `ViewFactory` |
| 子弹 | `Assets/Game/Runtime/Features/Bullets/` | `BulletRuntime` 逻辑/视觉/销毁收尾；`BulletRegistry` 按 RuntimeId 拒绝迟到路由 | 已迁入，未接入实际子弹实体/服务器路由 |
| EditMode 测试 | `Assets/Game/Tests/EditMode/MovementArbitration/` | S01–S19、`ScenarioRunner`/`ScenarioLoop`、`TestMotionRig`/`TestMotionRigPool`、`AnalyticTerrain`、`CheckList`、`SimulatedEntityView` | 19 场景通过；测试专用 |
| Editor 测试入口 | `Assets/Game/Editor/MovementTestRunner/`、`Tools/run_unity_tests.sh` | 在已打开 Editor 内调用 Test Runner API，不启动第二个实例 | 可用 |
| 程序集边界 | `LGame.Game` / `LGame.Game.Editor` / `LGame.Game.Tests.EditMode` / `Assets/Game/Runtime/AssemblyInfo.cs` | 运行时、Editor 监听器、EditMode 测试分离；internal 仅向测试开放 | 已落地 |
| 文档 | `Docs/Entities/`、`Docs/Stars/` | 设计、实现计划、交接、测试报告、Stars 分析 | 已同步 |

后续接入涉及实体会话、`EntityView` 与 `PrefabView`、`ViewMonoComponent`、`Bootstrap`／`AppMain`、资源服务、网络／AOI 消息分发及 PlayMode／性能测试。接入时按设计 §8.6.8 的分层装配。

### 0.2 当前验证状态

- 2026-12-09 18:24:23 CST 在已打开 Editor 内执行 `./Tools/run_unity_tests.sh`：`success=true`，pass=1、fail=0、skip=0；单个 NUnit 用例实际运行 S01–S19 共 19 个场景。结果在 `Temp/unity-test-result.json`，记录见 [Unity EditMode 测试报告](unity-test-report.md)。运行前确认 `LGame.Game.dll` 18:20、`LGame.Game.Tests.EditMode.dll` 18:22 已重新编译。
- PathFollower 重规划优化已落地（2026-12-09）：新增同路径剩余后缀合并与 index 偏移映射、重规划前方守卫、无前方候选时的段末安全点延后接入；按 Stars 约定修正 index 语义（当前目标点）、首次进入落在服务器坐标、路径先到也等 index 再应用；新增 S16–S19，原有 S01–S15 回归通过。
- 未接入 `EntitySession` / `AppMain`；未运行 PlayMode、真实 Prefab/Addressables、真实网络/AOI、多 View、Player、性能/GC。测试通过不代表这些集成验收通过。
- 迁入代码目前位于工作区且未提交；`git status` 有大量未跟踪 M4/Compare 文件。接手时保留，不要 reset/clean 或只按 HEAD 复现。

### 0.3 已知优化点（按优先级）

1. **PathFollower 重规划（已完成，2026-12-09）**：已补“相对当前位置只许向前”的前方守卫；入口在身后时保持当前段，延后到段末安全点按最近点接入；服务器只发剩余后缀时按同路径合并并映射 index。新增 S16–S19 覆盖整体在身后、弯点保留+重复点、剩余后缀、回环，19 场景通过。共享反例仍保留在工程外备份的 `ANALYSIS.md` §4，作为回归输入。
2. **MovementController 复杂度**：约 703 行，是四份实现中最高；拆分或收敛重复逻辑前先补不变量测试，保留私有写者令牌和单一写者约束。
3. **锁与 pending 来源**：核对锁期间 index 归属、技能/强同步/普通坐标的到达顺序和覆盖关系；M4 记录了客户端到达序号，但现有 15 场景没有覆盖所有交错组合。
4. **BulletRegistry 墓碑**：按 RuntimeId 拒绝迟到路由是正确的，但 tombstone 需要上限/清理策略，避免长局无限增长。
5. **trace/性能**：`Diagnostics`、写日志和 trace 是运行期开销；未做性能/GC 测量，不要以“零 GC”或性能已验收表述。
6. **测试粒度**：当前 NUnit 只有一个 `AllScenariosPass` 用例，失败靠场景输出汇总；优化时按场景或规则拆出更细用例，保留现有场景作为回归。

### 0.4 不要做

- 不修改服务器协议，不假设 Seq/Tick/PathId 已存在。
- 不修改或删除工程外参考备份，不把备份复制回 `Assets`。移动逻辑留在移动模块，`PrefabView` 处理 Prefab 生命周期。
- 不让 View/ViewMonoComponent 写逻辑位置；不绕过 `MovementController` 写 `ClientPosition`。
- 不 reset/clean 当前未跟踪的迁入代码；提交由用户或负责人决定。

## 1. 三份文档

后续 Code Review 以这三份文档为准：

| 文档 | 用途 |
| --- | --- |
| [实体与表现驱动设计](entity-view-driving-design.md) | 规则、边界、Stars 分析、移动/技能/子弹设计 |
| [实现计划](entity-view-driving-implementation-plan.md) | 阶段、文件范围、测试矩阵、审查检查点 |
| 本文 | 当前状态、已确认决策、未决问题、接手顺序和评审门禁 |

## 2. 当前状态

- 设计文档已按当前讨论更新：§5.5 四类位置、§8.6 协议约束下的移动仲裁、§8.6.8 运动组件分层。
- M4 原型核心已迁入项目层级，代码地图见 §0.1；当前是“已迁入、未集成”的状态，不是“代码未实施”。
- 19 个移动仲裁场景已迁入 EditMode，并在打开 Editor 内通过（2026-12-09 15:32）；PathFollower 重规划守卫已落地；PlayMode/Addressables/真实网络/性能仍未验收，详见 §0.2。
- M4 迁入代码在当前工作区且未提交；参考实现已移到工程外备份，不参与 Unity 编译，也不进入 git。接手先看 `git status` 并保留迁入代码，不要 reset/clean。
- 服务器当前不可改，所有方案以客户端兼容为前提。
- Stars 仓库只有 9 个提交，没有可用的移动历史日志；分析基于源码和注释。
- 现有实体/View 基线和验证缺口见 [实体模块交接](README.md)。

### 2.1 本次设计评审修正

- 统一术语：技能事件坐标使用 `SkillOrigin`，不再混写 `Origin`。
- 明确 `VisualPosition` 是当前渲染位置，不是终点；Transform 不自己 lerp；`VisualOffset = VisualPosition - ClientPosition`。
- 修正“所有移动消息都有服务器时间”的错误假设：只有技能消息有时间，其它坐标无时间。
- 补充路径 index 的语义、路径重规划合并、index 先到/重复、锁期间 pending、技能视觉激活、子弹提前销毁和验收场景。
- 仍缺少真实服务器/网络时序日志和服务器路径协议细节；这些属于集成前需要确认的开放项。

## 3. 已确认的方向

1. **位置分层**：`ServerPosition`（状态同步权威）、`SkillOrigin`（技能事件权威）、`ClientPosition`（客户端模拟结果）、`VisualPosition`（渲染结果）。
2. **单一写者**：MovementController 写 `ClientPosition`；ViewSync 写 `VisualPosition`；View 不写逻辑位置。
3. **VisualPosition 是当前值**：不是终点；Transform 不自己 lerp；视觉误差用 `VisualOffset = VisualPosition - ClientPosition` 表达。
4. **index 是服务器当前目标点**：服务器正在前往 `points[index]`，`points[index+1]` 是到达后的下一点；方向为“服务器坐标 → points[index] → points[index+1]”。客户端首次/AOI 进入落在服务器坐标、目标 points[index]；新路径在 index 到达后应用；运行中同路径 index 只裁剪已消费点，不瞬移。
5. **路径没有版本号**：服务器不带 PathId/版本；客户端只能用数组前缀、首点、点数和几何连续性判断同一路径；重规划在安全点切换。
6. **锁期间任何位移都不允许**：包括技能位移、击退、闪现；击退也要先解锁再执行；锁期间坐标/路径进 pending，ViewSync 冻结，技能动画/特效继续。
7. **技能最高优先级**：`SkillOrigin` 先校正 `ClientPosition`；XZ 误差 ≤0.5m 不强制视觉修正，>0.5m 锁前对齐；技能逻辑立即开始，不等待走路。
8. **子弹 destroy 权威且不带最终位置**：停止逻辑，最后权威位置视觉收尾，不强行飞到预测终点。
9. **Y 由地形/导航决定**：客户端不直接手写 Y；`ServerPosition`/`SkillOrigin` 只信 XZ。
10. **服务器协议不可改**：Seq/Tick 是否可由服务器新增仍需确认；不能确认时只能做客户端内部序号。
11. **重规划前方守卫**：新路径入口相对当前移动方向在身后时不立即切换；保持当前段，到段末安全点再按最近点接入。服务器只发剩余后缀时按同路径合并，index 按后缀偏移映射。

## 4. 未决问题

以下问题需要继续确认，统一更新到设计 §8.7 和本文：

- 无 PathId/版本时，如何可靠识别同一路径和重规划（前缀/首点/点数/几何连续性）；前缀、后缀、前方守卫和 index 目标语义已落地，循环/重复几何歧义仍需确认。
- index 在运行中是否只作为裁剪提示；AOI 首次进入和重规划的边界。
- 锁期间 pending 坐标/路径解锁后的应用顺序（最新位置/恢复路径/再下发）。
- 击退/技能位移在锁期间记 pending 的合并和时序。
- 0.5m 内是否允许极短视觉平滑；>0.5m 且锁已生效时如何降级。
- 子弹 destroy 不带最终位置时，视觉收尾窗口和命中特效位置。
- Seq/Tick 来源：服务器字段还是客户端内部序号。
- VisualPosition 的所有权和多 View 共享策略。
- 服务器 15/20 帧时子弹位置样本的插值、外推上限和断流兜底。
- Y 地形采样频率、导航查询归属和地形缺失时的降级。

## 5. 接手顺序

1. 读本文 §0（代码地图、当前验证、优化点、禁做项），再读 [设计文档](entity-view-driving-design.md) §5.5、§5.6、§8.1～§8.7 和 [实现计划](entity-view-driving-implementation-plan.md) 的 Phase 0～6。
2. 检查 `git status`：M4 迁入代码可能未跟踪；参考实现已移到工程外备份，不参与编译。保留迁入代码，不 reset/clean。
3. 先跑基线：`./Tools/run_unity_tests.sh`，确认 Editor 内 `success=true`、pass=1、fail=0；它实际运行 S01–S19 共 19 个场景，不是一个场景。
4. 从 §0.3 选一个优化点；先补对应反例/不变量场景，再改实现，保持第 3 节和 §7 的契约。
5. 每次修改后定向复跑 EditMode；未接入 EntitySession 前不把 PlayMode 当成已覆盖。
6. 代码评审逐条对照本文 §7 和设计 §11。

## 6. 角色与协作

| 角色 | 负责 |
| --- | --- |
| 设计维护者 | 维护设计文档和术语，裁决路径/锁/技能/子弹规则 |
| 移动实现者 | MovementController、PathFollower、ServerCorrectionBuffer、锁与技能激活 |
| 表现实现者 | ViewSync、VisualPosition/VisualOffset、ViewMonoComponent 应用 |
| 测试/验收 | EditMode/PlayMode、trace、验收场景和证据 |
| 服务器接口人 | 只读评估 Seq/Tick 是否可由服务器新增；PathId、子弹最终位置只作为未来建议，当前不改服务器 |

## 7. Code Review 门禁

- 只有 MovementController 写 `ClientPosition`；View/ViewMonoComponent 没有位置写回。
- 路径 index 更新不 kill 当前 tween；同路径保留当前段；无版本时靠前缀/后缀/几何识别旧路径；`index` 是服务器当前目标点，首次进入落在服务器坐标后目标 `points[index]`，新路径在 index 到达后应用。
- 新路径从当前位置投影/安全切换，不倒退、不切弯。
- 锁期间坐标/路径进 pending，ViewSync 冻结；锁期间任何位移（击退/技能位移/闪现）都不执行，解锁后再处理。
- `SkillOrigin` 先校正 `ClientPosition`；没有直接写 `VisualPosition`。
- 技能 XZ 误差 ≤0.5m 不做强制视觉修正；>0.5m 锁前对齐；锁后到达不追。
- `VisualPosition` 是当前值，Transform 不自己 lerp；普通移动 VisualOffset 为 0。
- 子弹 destroy 不带最终位置；逻辑立即停止，最后权威位置视觉收尾，不继续伤害/不复活。
- Y 由地形/导航决定，客户端不手写 Y；ServerPosition/SkillOrigin 只信 XZ。
- 池化复借清理路径、锁、VisualOffset、订阅和 pending。
- 测试覆盖设计 §11 的场景；没有用静态检查代替运行证据。

## 8. 验证与证据

- 当前 EditMode：打开 Editor 后执行 `./Tools/run_unity_tests.sh`；2026-12-09 18:24:23 CST 结果为 `success=true`、pass=1、fail=0、skip=0，单用例内部运行 S01–S19 共 19 个场景。结果在 `Temp/unity-test-result.json`，记录见 [Unity EditMode 测试报告](unity-test-report.md)。
- EditMode 覆盖：路径合并、剩余后缀、末尾追加、index 当前目标语义、首次进入落服务器坐标、路径先到等 index、整体在身后的延后接入、弯点保留与重复点、回环、锁、技能误差、VisualOffset、子弹销毁、池化清空。PlayMode 仍待接入 EntitySession 后覆盖 Prefab 加载/替换、AOI 突发、移动中技能锁、路径重规划、ReleaseView/TryRelease。
- 证据：当前通道是 Editor 内 Test Runner API 的结果 JSON，不是命令行 TRX/XML；后续补真实 Prefab/Addressables/PlayMode 时保留 TRX、trace 和必要截图/录屏。
- 测试通过只证明当前 19 个场景；不能替代 Unity 编译、PlayMode、真实网络/AOI、多 View、性能/GC 或 Player 验收。

## 9. 维护约定

- 设计决策更新到设计 §8.7，不另建重复设计文档。
- 实现计划随阶段变化更新；完成/回退/阻塞写回本文。
- 三份文档互相链接；交接不复制整篇内容，只引用章节。
- 发现文档与源码冲突时，以实际源码为事实，先记录差异再修正文档。

## 10. 接手启动消息

可直接把下面这段发给接手模型：

```text
你接手 Project3D 的 M4 移动仲裁优化。这是一个已迁入项目层级、但尚未集成的代码优化任务，不是重新设计，也不是从工程外备份复制原型。

第一步按顺序读：
1) Docs/Entities/entity-view-driving-handoff.md（重点 §0）
2) Docs/Entities/entity-view-driving-design.md（§5.5、§8.6）
3) Docs/Entities/entity-view-driving-implementation-plan.md
4) Docs/Entities/unity-test-report.md

现状（先核对，不要凭记忆）：
- M4 核心代码已在 Assets/Game/Runtime/Features/Entities/Motion、Features/Views/Motion、Features/Bullets；测试在 Assets/Game/Tests/EditMode/MovementArbitration。
- 2026-12-09 18:24:23 在已打开 Editor 内执行 ./Tools/run_unity_tests.sh：pass=1、fail=0、skip=0；单个 NUnit 用例内部运行 S01–S19 共 19 个场景。运行前确认 LGame.Game.dll 18:20、LGame.Game.Tests.EditMode.dll 18:22 已重新编译。
- PathFollower 已完成：index 目标语义（index 是服务器当前目标点，index+1 是下一点）、首次进入落在服务器坐标并走向 points[index]、路径先到等 index 再应用、前方守卫、剩余后缀 index 映射、段末安全点延后接入；新增 S16–S19。
- 未接入 EntitySession/AppMain；未运行 PlayMode、真实 Prefab/Addressables、网络/AOI/多 View、性能/GC。
- 工程外参考备份：/Users/dl/unity/Project3D-backups/entity-view-driving-v1-20261209/，不属于 Unity 工程、不参与编译、不进入 git。工作区含未跟踪的迁入代码；先 git status，保留，不 reset/clean。
- 需要 Unity 全量/PlayMode 验收时按项目规范交给 hyf；不要启动第二个 Editor。

已完成（2026-12-09）：PathFollower 重规划的前方守卫、剩余后缀合并/index 映射、无前方候选时的段末安全点延后接入；S16–S19 覆盖整体在身后、弯点保留+重复点、剩余后缀、回环，19 场景通过。

后续优化目标（按优先级，先补测试再改实现）：
1. MovementController 约 716 行：在不破坏私有写者令牌和单一写者的前提下收敛复杂度。
2. 锁与 pending 来源顺序、index 归属、技能/强同步/普通坐标的覆盖关系。
3. BulletRegistry 墓碑上限/清理，避免长局无限增长。
4. trace/性能/GC 测量；不要把未测量写成零 GC。
5. 测试粒度：当前只有一个 AllScenariosPass 聚合用例，按场景/规则补细用例，保留现有场景作为回归。

硬约束：
- ServerPosition/SkillOrigin/ClientPosition/VisualPosition 分层；只有 MovementController 写 ClientPosition，只有 ViewSync 写 VisualPosition；View/ViewMonoComponent 不写逻辑位置。
- 路径无 PathId/版本，index 是服务器当前目标点；首次进入落在服务器坐标后目标 points[index]；路径先到只缓存，index 到达再应用；同路径 index 只裁剪已消费点，不 kill 当前段；重规划以服务器坐标 + points[index] + points[index+1] 为方向，入口只许向前，无前方候选时延后到当前段末安全点再接入；锁期间任何位移进 pending，ViewSync 冻结；技能先校正 ClientPosition；Y 由地形采样；子弹 destroy 权威且不带最终位置。
- 不改服务器协议，不修改或删除工程外备份，不复制备份回 Assets。移动逻辑留在移动模块，保持现有工作区改动。

工作方式：
- 开始改代码前先用几句话说明：准备改哪些文件/类型、为什么、对现有契约的影响、如何验证。涉及共享契约或超出上述范围先停下确认。
- 先跑基线，再改；每次修改后定向复跑 EditMode；交付列出实际通过/失败/未验证和证据路径。NUnit pass=1 不代表 19 个独立测试，也不代表 Unity 全量验收。
```

## 11. 关联文档

- [移动同步设计与实现交接](movement-sync.md)
- [实体与表现驱动设计](entity-view-driving-design.md)
- [实体与表现驱动实现计划](entity-view-driving-implementation-plan.md)
- [Unity EditMode 测试报告](unity-test-report.md)
- [实体模块交接](README.md)
- [Stars 实体与 View 设计分析](../Stars/entity-and-view-analysis.md)
- 工程外参考备份（不在仓库）：`/Users/dl/unity/Project3D-backups/entity-view-driving-v1-20261209/ANALYSIS.md`
