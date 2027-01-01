# Bullets 模块（pilot）

## 1. 总体依赖图

```mermaid
flowchart LR
    subgraph Game["LGame.Game（同一运行时程序集）"]
        subgraph Bullets["Assets/Game/Runtime/Features/Bullets"]
            Registry["BulletRegistry"]
            Runtime["BulletRuntime"]
            Sample["BulletSample"]
            Visual["BulletVisualState"]
        end
        subgraph Motion["Assets/Game/Runtime/Features/Entities/Motion"]
            Vec3["Vec3"]
        end
    end

    subgraph Tests["LGame.Game.Tests.EditMode"]
        Test["S10BulletDestroy"]
        Base["Scenario / ScenarioContext"]
        Checks["CheckList"]
        Runner["ScenarioRunner"]
        Entry["MovementArbitrationScenarioTests"]
    end

    Registry -->|"创建并按 RuntimeId 路由"| Runtime
    Runtime -->|"samples：最多 32 条"| Sample
    Runtime -->|"Render 返回值"| Visual
    Registry --> Vec3
    Runtime --> Vec3
    Sample --> Vec3
    Visual --> Vec3
    Test --> Registry
    Test --> Runtime
    Test --> Vec3
    Test --> Base
    Test --> Checks
    Runner -->|"CreateAll 注册 S10"| Test
    Entry -->|"AllScenariosPass"| Runner
```

`Bullets` 与 `Entities.Motion` 都在 `LGame.Game` 程序集中；`Bullets` 目录没有独立 asmdef、配置资源或 Unity 资产。当前仓库检索只发现测试文件 `S10BulletDestroy.cs` 引用 `BulletRegistry`/`BulletRuntime`，未发现生产调用方；它仍是已迁入但未接入 `EntitySession`/`AppMain` 的原型链路。

## 2. 类图

```mermaid
classDiagram
    class BulletRegistry {
        -Dictionary bullets
        -HashSet destroyedIds
        +TrySpawn(int runtimeId, Vec3 position, float time, Vec3 predictedTarget, float logicSpeed, out BulletRuntime bullet) bool
        +TryRoutePosition(int runtimeId, Vec3 position, float time) bool
        +TryRouteDestroy(int runtimeId, float time) bool
        +TryGet(int runtimeId, out BulletRuntime bullet) bool
    }

    class BulletRuntime {
        -const int MaxSamples = 32
        -List samples
        -Vec3 predictedTarget
        -float logicSpeed
        -float interpolationDelay
        -float tailDuration
        -Vec3 lastAuthoritativePosition
        -Vec3 visualPosition
        -Vec3 logicPosition
        -bool isDestroyed
        -float destroyTime
        -Vec3 destroyVisualPosition
        -int hitCount
        +BulletRuntime(int runtimeId, Vec3 spawnPosition, float spawnTime, Vec3 predictedTarget, float logicSpeed = 100f, float interpolationDelay = 0.1f, float tailDuration = 0.15f)
        +int RuntimeId
        +bool IsDestroyed
        +Vec3 LastAuthoritativePosition
        +Vec3 VisualPosition
        +Vec3 LogicPosition
        +int HitCount
        +float? EarlyDestroyDistance
        +bool IsTailFinished
        +OnPositionSample(Vec3 position, float arrivalTime) bool
        +OnDestroy(float arrivalTime) bool
        +TickLogic(float dt, Vec3 targetPosition, float hitRadius) bool
        +Render(float now) BulletVisualState
        -Interpolate(float renderTime) Vec3
        -static MoveTowardsXZ(Vec3 from, Vec3 to, float distance) Vec3
    }

    class BulletSample {
        <<readonly struct>>
        +float ArrivalTime
        +Vec3 Position
        +BulletSample(float arrivalTime, Vec3 position)
    }

    class BulletVisualState {
        <<readonly struct>>
        +Vec3 Position
        +float Alpha
        +bool IsTail
        +bool IsTailFinished
        +BulletVisualState(Vec3 position, float alpha, bool isTail, bool isTailFinished)
    }

    class Vec3 {
        <<readonly struct>>
        +float X
        +float Y
        +float Z
        +Vec3 Zero
        +float LengthXZ
        +Vec3(float x, float y, float z)
        +DistanceXZ(Vec3 left, Vec3 right) float
        +Lerp(Vec3 from, Vec3 to, float t) Vec3
        +WithXZ(float x, float z) Vec3
        +Equals(Vec3 other) bool
        +Equals(object obj) bool
        +GetHashCode() int
        +ToString() string
    }

    BulletRegistry "1" o-- "0..*" BulletRuntime : bullets
    BulletRegistry ..> BulletRuntime : TrySpawn 创建 / TryGet 返回
    BulletRegistry ..> Vec3 : 参数
    BulletRuntime *-- "1..*" BulletSample : samples
    BulletRuntime ..> BulletVisualState : Render 返回
    BulletRuntime ..> Vec3 : 位置运算
    BulletSample ..> Vec3 : Position
    BulletVisualState ..> Vec3 : Position
```

说明：`BulletRegistry`、`BulletRuntime` 为 sealed class；`BulletSample`、`BulletVisualState`、`Vec3` 为 readonly struct。图中为避免多泛型 Mermaid 语法歧义，字段只写安全类型名；完整声明为 `BulletRegistry.bullets` 是 `private readonly Dictionary<int, BulletRuntime>`、`destroyedIds` 是 `private readonly HashSet<int>`，`BulletRuntime.samples` 是 `private readonly List<BulletSample>`。`BulletRuntime.MaxSamples` 实际为 `private const int MaxSamples = 32`；`EarlyDestroyDistance` 为 `public float? EarlyDestroyDistance { get; private set; }`（可空，销毁前为 `null`）；`MoveTowardsXZ` 为 `private static Vec3 MoveTowardsXZ(Vec3 from, Vec3 to, float distance)`；`IsTailFinished` 为私有 setter；`Vec3` 实现 `IEquatable<Vec3>` 并定义 `+`、`-`、`*` 运算符（图中未展开运算符）。

## 3. 销毁与迟到消息流程

```mermaid
flowchart TD
    A["BulletRegistry.TryRouteDestroy(runtimeId, time)"] --> B{"bullets 中存在该 RuntimeId?"}
    B -->|"否：未知或已移除"| R1["return false"]
    B -->|"是"| C["bullet.OnDestroy(time)"]
    C --> D{"isDestroyed 已为 true?"}
    D -->|"是：重复销毁"| R2["return false<br/>幂等，不修改状态"]
    D -->|"否"| E["isDestroyed = true<br/>destroyTime = time<br/>destroyVisualPosition = 当前 visualPosition<br/>EarlyDestroyDistance = DistanceXZ(visualPosition, predictedTarget)"]
    E --> F["OnDestroy 返回 true<br/>Registry 将 RuntimeId 加入 destroyedIds 并从 bullets 移除"]
    F --> G["之后 TickLogic 立即 return false<br/>不推进 logicPosition、不增加 hitCount"]
    F --> H["之后 OnPositionSample 立即 return false<br/>LastAuthoritativePosition 不变"]
    F --> I["之后 TrySpawn 同 RuntimeId 返回 false<br/>destroyedIds 拦截复活"]
    F --> J["之后 Render 进入收尾<br/>视觉位置固定为 destroyVisualPosition"]
```

销毁时捕获的是 `OnDestroy` 调用那一刻 `BulletRuntime.visualPosition` 的值（该字段只在 `Render` 中更新；尚未 `Render` 时为出生位置）。`BulletRegistry.destroyedIds` 当前没有上限或清理入口；`TryGet` 只能查到仍在 `bullets` 中的未销毁运行时。已被移除但调用方仍持有引用的 `BulletRuntime` 可以继续调用 `Render` 播放收尾，但 `TickLogic`、`OnPositionSample` 和重复 `OnDestroy` 均被拒绝。

## 4. 渲染状态流程

```mermaid
flowchart TD
    R["BulletRuntime.Render(now)"] --> D{"isDestroyed?"}
    D -->|"否：活动状态"| A["renderTime = now - interpolationDelay"]
    A --> A1{"samples.Count == 1<br/>或 renderTime <= samples[0].ArrivalTime?"}
    A1 -->|"是"| AOut0["位置 = samples[0].Position"]
    A1 -->|"否"| A2["从最后一条样本向前查找满足<br/>earlier.ArrivalTime <= renderTime <= later.ArrivalTime 的区间"]
    A2 -->|"找到区间"| AOut1["t = span <= 0 ? 1 : (renderTime - earlier.ArrivalTime) / span<br/>位置 = Vec3.Lerp(earlier.Position, later.Position, t)"]
    A2 -->|"未找到：超出最后样本"| AOut2["位置 = 最后一条样本 Position<br/>不外推"]
    AOut0 --> AState["visualPosition = 计算位置<br/>返回 BulletVisualState(position, 1f, false, false)"]
    AOut1 --> AState
    AOut2 --> AState
    D -->|"是：销毁收尾"| T["elapsed = now - destroyTime<br/>alpha = tailDuration <= 0 ? 0 : clamp(1 - elapsed / tailDuration, 0, 1)<br/>IsTailFinished = elapsed >= tailDuration<br/>visualPosition = destroyVisualPosition"]
    T --> TState["返回 BulletVisualState(destroyVisualPosition, alpha, true, IsTailFinished)"]
```

活动状态按 `now - interpolationDelay` 在服务器位置样本间插值；`samples` 在 `OnPositionSample` 中追加，超过 32 条时移除最早一条。销毁状态不推进、不外推、不反向飞，`visualPosition` 固定为 `destroyVisualPosition`，`Alpha` 在 `tailDuration` 内从 1 线性降到 0（`tailDuration <= 0` 时为 0），`IsTail` 恒为 true，`IsTailFinished` 在 `elapsed >= tailDuration` 时置 true。

## 5. 导航与职责

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-bullets` |
| 状态 | `pilot`（已稳定的小战斗模块试点；其他模块均为 legacy） |
| 负责人 | 待指定 |
| 核查基线 | 任务给定 HEAD `08d90f7`；本次只读源码，未运行 Unity |
| 源码 | [BulletRegistry.cs](../../../Assets/Game/Runtime/Features/Bullets/BulletRegistry.cs)、[BulletRuntime.cs](../../../Assets/Game/Runtime/Features/Bullets/BulletRuntime.cs) |
| 程序集 | 无独立 asmdef，编入 `Assets/Game/Runtime/LGame.Game.asmdef`（`LGame.Game`） |
| 直接依赖 | `game-entities`：仅使用 [Vec3.cs](../../../Assets/Game/Runtime/Features/Entities/Motion/Vec3.cs)（命名空间 `LGame.Game.Entities.Motion`） |
| 外部/配置/资源 | 无第三方依赖、无配置 JSON、无 Prefab/场景/GUID/Addressables 资源 |
| 测试 | [S10BulletDestroy.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/S10BulletDestroy.cs) |
| 相关文档 | [移动同步设计与实现交接](../../Entities/movement-sync.md)（移动/子弹原型背景）；[unity-test-report.md](../../Entities/unity-test-report.md)（历史测试证据） |

职责边界：本模块只做客户端子弹注册路由、逻辑推进/命中计数、服务器位置样本插值和销毁收尾。它不负责服务器协议收发、伤害结算广播、Unity 对象渲染或对象池；这些没有在源码中实现。

## 6. 接口契约（对应实际源码）

### 6.1 `BulletRegistry`（`Assets/Game/Runtime/Features/Bullets/BulletRegistry.cs`）

| 成员 | 实际行为 |
| --- | --- |
| `TrySpawn(int runtimeId, Vec3 position, float time, Vec3 predictedTarget, float logicSpeed, out BulletRuntime bullet)` | 若 `destroyedIds` 已含该 id 或 `bullets` 已含该 id，返回 `false`；否则用 `new BulletRuntime(runtimeId, position, time, predictedTarget, logicSpeed)` 创建（`interpolationDelay` 默认 `0.1f`、`tailDuration` 默认 `0.15f`），加入 `bullets` 并返回 `true`。未校验 `logicSpeed` 或数值合法性。 |
| `TryRoutePosition(int runtimeId, Vec3 position, float time)` | 仅在 `bullets` 找到活动运行时并转发 `OnPositionSample(position, time)`；未知或已移除的 id 返回 `false`。 |
| `TryRouteDestroy(int runtimeId, float time)` | 找到活动运行时后调用 `OnDestroy(time)`；接受时把 id 加入 `destroyedIds` 并从 `bullets` 移除，返回 `true`；重复、未知或已移除返回 `false`。 |
| `TryGet(int runtimeId, out BulletRuntime bullet)` | 只查 `bullets` 活动表；已销毁或未知 id 返回 `false`。 |

### 6.2 `BulletRuntime`（`Assets/Game/Runtime/Features/Bullets/BulletRuntime.cs`）

- 构造：`BulletRuntime(int runtimeId, Vec3 spawnPosition, float spawnTime, Vec3 predictedTarget, float logicSpeed = 100f, float interpolationDelay = 0.1f, float tailDuration = 0.15f)`。初始化 `lastAuthoritativePosition`、`visualPosition`、`logicPosition` 为 `spawnPosition`，并把 `(spawnTime, spawnPosition)` 写入 `samples` 作为第 1 条样本。
- 只读/受限属性：`RuntimeId`、`IsDestroyed`、`LastAuthoritativePosition`、`VisualPosition`、`LogicPosition`、`HitCount`；`EarlyDestroyDistance` 为可空 float，销毁前 `null`；`IsTailFinished` 初始 false，在收尾 `Render` 中更新。
- `OnPositionSample(Vec3 position, float arrivalTime)`：`isDestroyed` 时拒绝并返回 `false`（不复活、不更新任何位置）；否则追加样本，数量超过 `MaxSamples = 32` 时 `RemoveAt(0)`，更新 `lastAuthoritativePosition` 并返回 `true`。命中计数 `hitCount > 0` 不阻止继续接受样本。
- `OnDestroy(float arrivalTime)`：`isDestroyed` 时返回 `false`（幂等）；首次调用设置 `destroyTime = arrivalTime`、保存 `destroyVisualPosition = visualPosition`、计算 `EarlyDestroyDistance = Vec3.DistanceXZ(visualPosition, predictedTarget)`，返回 `true`。
- `TickLogic(float dt, Vec3 targetPosition, float hitRadius)`：`isDestroyed || hitCount > 0` 时直接返回 `false`；否则逻辑位置沿 `predictedTarget` 方向推进 `logicSpeed * dt`（只改 XZ，保留当前 Y），再判断 `Vec3.DistanceXZ(logicPosition, targetPosition) <= hitRadius`；不满足返回 `false`，满足则 `hitCount++` 并返回 `true`。`predictedTarget` 是移动方向/终点，`targetPosition` 是本次命中检测目标，二者不同。方法不触发任何回调或伤害结算，只返回是否本次新增命中。
- `Render(float now)`：返回 `BulletVisualState`，流程见图 4。活动态返回 `(position, 1f, IsTail=false, IsTailFinished=false)`；销毁态返回 `(destroyVisualPosition, alpha, true, IsTailFinished)`。`visualPosition` 在活动态按样本插值更新，在销毁态固定为 `destroyVisualPosition`；`Interpolate` 在样本数 1、早于首样本时取首样本，区间内 `Vec3.Lerp`（区间长度 `<= 0` 取 `t = 1`），超出最后样本时不外推，取最后样本。
- `MoveTowardsXZ`：XZ 方向距离推进；当前到目标 XZ 长度 `<= 1e-6f` 或本次 `distance >= length` 时直接落到目标的 XZ 并保留 `from.Y`；否则按 `distance / length` 插值 XZ，保持 `from.Y`。
- 线程与所有权：纯托管对象，无锁、无 Unity API、无事件订阅；`Bullets` 不持有 `dispose` 或归还逻辑。`BulletRegistry` 拥有活动子弹字典，销毁后仅保留 id 墓碑。

### 6.3 `Vec3` 与样本类型

- `BulletSample`：`readonly struct`，保存单条服务器样本 `ArrivalTime` 与 `Position`。
- `BulletVisualState`：`readonly struct`，渲染输出 `Position`、`Alpha`、`IsTail`、`IsTailFinished`。
- `Vec3`（`Assets/Game/Runtime/Features/Entities/Motion/Vec3.cs`，命名空间 `LGame.Game.Entities.Motion`）：X/Z 为平面坐标、Y 为高度；提供 `Zero`、`LengthXZ`、`DistanceXZ(left, right)`、`Lerp(from, to, t)`、`WithXZ(x, z)`、`Equals(Vec3)`/`Equals(object)`/`GetHashCode`/`ToString` 及 `+`、`-`、`*` 运算符。`Bullets` 只依赖它的坐标与 XZ 工具，不依赖 `MovementController`。

## 7. 扩展方式（可操作示例）

示例：为不同弹种增加可配置的收尾时长与插值延迟（当前由构造参数支持，但 `BulletRegistry.TrySpawn` 固定使用默认值 `0.1f`/`0.15f`）。

1. 修改 [BulletRegistry.cs](../../../Assets/Game/Runtime/Features/Bullets/BulletRegistry.cs)：保留现有 `TrySpawn(..., float logicSpeed, out BulletRuntime bullet)` 签名并继续委托默认参数，避免改变现有行为和 S10 断言；增加重载 `TrySpawn(int runtimeId, Vec3 position, float time, Vec3 predictedTarget, float logicSpeed, float interpolationDelay, float tailDuration, out BulletRuntime bullet)`，把参数传给已有 `BulletRuntime` 构造器并按相同 id 规则登记。无需新增 asmdef、配置资源、Prefab、GUID 或 Addressables 条目，不新增模块依赖（仍只依赖 `game-entities` 的 `Vec3`）。
2. 在 [S10BulletDestroy.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/S10BulletDestroy.cs) 保留现有默认参数负控断言，并追加新重载用例（例如 `tailDuration = 0.3f` 时销毁后 `0.15f` 仍未完成、`0.3f` 后完成；`tailDuration = 0f` 时 `Alpha = 0`）；或新增 `S20...` 场景并在 [ScenarioRunner.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/ScenarioRunner.cs) 的 `CreateAll()` 注册。断言仍通过 `ScenarioContext.Checks`/`CheckList` 表达正常、边界和失败路径。
3. 验收：由 `MovementArbitrationScenarioTests.AllScenariosPass` 真实入口执行全部已注册场景；仅在获授权且 Unity Editor 可用时运行既定定向测试入口，并记录源版本、结果与未验证项。不要只编译或运行新脚本就声称行为一致；不要改变现有默认参数或 `destroy` 语义。

如果要把子弹接入真实战斗表现，还需另行设计协议收发、Entity/View 关联、Prefab/特效所有权与 PlayMode 验收；当前模块文档不把这类未实现接入写成已有能力。

## 8. 测试与证据

### 8.1 实际入口与类

- 场景文件：[S10BulletDestroy.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/S10BulletDestroy.cs)，`public sealed class S10BulletDestroy : Scenario`；`Name => "s10-bullet-destroy"`；`Requirement => "服务器 destroy 不带最终位置：立即停止逻辑，最后权威位置视觉收尾，不继续伤害、不复活、不反向飞"`；`Run(ScenarioContext context)` 通过 `context.Checks`（`CheckList`）断言，不直接依赖 NUnit。
- 场景基类：[Scenario.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/Scenario.cs)（`ScenarioContext` 提供 `Checks` 与 `Trace`；`Scenario` 定义 `Name`/`Requirement`/`Run`）。
- 注册与运行：[ScenarioRunner.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/ScenarioRunner.cs) 的 `CreateAll()` 在 S09 后创建 `new S10BulletDestroy()`；`Run` 逐个场景执行，任一失败返回退出码 1。
- NUnit 真实入口：[MovementArbitrationScenarioTests.cs](../../../Assets/Game/Tests/EditMode/MovementArbitration/MovementArbitrationScenarioTests.cs) 的 `[Test] AllScenariosPass()` 调用 `ScenarioRunner.Run(ScenarioRunner.CreateAll(), false, output)` 并 `Assert.AreEqual(0, ...)`。该测试类中还有其他独立的移动/路径 NUnit 测试，不是 S10 的专属入口。
- 历史运行方式：[unity-test-report.md](../../Entities/unity-test-report.md) 记录通过 `Tools/run_unity_tests.sh` 在已打开 Unity Editor 内调用 `MovementArbitrationScenarioTests`，由单个 NUnit 用例统一运行 S01–S19（NUnit 统计 pass=1，不是 19 个独立用例）。脚本与监听器不在本模块源码范围内。

### 8.2 S10 覆盖的断言（按当前可读源码）

1. 创建 id=1、出生 `Vec3.Zero`、`predictedTarget=(100,0,0)`、`logicSpeed=100`；4 条位置样本分别在 `2m/4m/6m/8m`（每 `1/15s`）被接受。
2. 逻辑沿预测轨迹推进两帧各 `0.05s`，未到达目标不命中，`LogicPosition.X = 10`；销毁前 `Render(0.3f)` 按 `now - 0.1s` 插值得 `X = 6` 且 `IsTail = false`。
3. `TryRouteDestroy(1, 0.3f)` 接受，`IsDestroyed = true`，`EarlyDestroyDistance = 94`（`100 - 6`）；销毁后 `TickLogic` 连续调用均返回 false，`HitCount = 0`，`LogicPosition` 不变。
4. 销毁后 `Render(0.35f..0.6f)` 位置固定 `X = 6`、`IsTail = true`，`IsTailFinished` 在窗口内变为 true；不飞向 `X = 100`，也不反向飞。
5. 迟到样本被拒绝且 `LastAuthoritativePosition.X` 保持 `8`；同 RuntimeId 再 `TrySpawn` 被拒绝（不复活）；重复 `TryRouteDestroy` 返回 false；重复销毁后收尾位置仍为 6。
6. 迟到销毁对照组 id=3：已有最后权威位置 `X = 10`、销毁前视觉位置 `X = 6`，销毁后停在视觉位置 6，不跳回 10，也不向两端补飞。
7. 负控组 id=2：未销毁子弹循环 `TickLogic` 最终命中一次，`HitCount = 1`，证明“销毁后无伤害”不是命中逻辑永久失效的偶然结果。

### 8.3 历史证据与本次边界

- 历史证据：[unity-test-report.md](../../Entities/unity-test-report.md) 记录 2026-12-09 通过 `./Tools/run_unity_tests.sh` 在已打开 Editor 中执行 `MovementArbitrationScenarioTests`，单用例内部 S01–S19 共 19 场景，`success=true`、pass=1、fail=0、skip=0（含 2026-12-09 18:24:23 与 19:51:45 记录）；[movement-sync.md](../../Entities/movement-sync.md) 保留该原型背景和验证边界。这些是历史版本证据，不证明当前 HEAD 已重新编译或运行。
- **本次及本轮返修未运行 Unity、EditMode、PlayMode、Player 或任何测试命令**；以上仅按当前可读源码与历史文档记录。本轮只按独立审核修正类图与签名说明，未重跑或改变行为结论。
- 证据文件 `Temp/unity-test-result.json` 是历史运行时产物，不随仓库作为当前保证；本次没有读取 Unity 状态或修改测试。

### 8.4 测试缺口与已知限制

- 当前无专门针对 `BulletRuntime` 的独立 NUnit 测试文件；`S10` 通过 `AllScenariosPass` 单一聚合用例执行，无法在结果中单独看到 S10 的逐条断言。
- 未覆盖：`TryGet` 的命中/未命中/销毁后；同 id 活动重复创建（非销毁态）的负控；`TryRoutePosition`/`TryRouteDestroy` 未知 id；`OnPositionSample` 超过 32 条时淘汰最旧样本；单样本/早于首样本/恰好落在样本时间/超出末样本不外推；零长度或逆序样本间隔；`tailDuration <= 0`；出生后尚未 `Render` 即销毁的收尾位置；命中半径边界（恰好等于、刚超出）；`hitCount > 0` 后继续 `TickLogic` 与接受样本；命中后再销毁；负/零 `logicSpeed`、负 `dt`、时钟倒退；多个样本同一到达时间的顺序；并发调用（无锁，不承诺线程安全）。
- 性能与内存：当前没有对象池或分配预算；`samples` 是 `List<BulletSample>`，`destroyedIds` 为无上限 `HashSet<int>` 墓碑，长局/大量 RuntimeId 需另定清理策略；尚无 GC 或帧耗时数据。
- 集成缺口：没有服务器消息适配器、伤害结算消费者或 Unity 视觉消费方；`EntitySession`/`AppMain`/`AoiSession` 未引用本模块；无真实网络、Bundle、PlayMode 或视觉验收。

## 9. 工程决策与下一步

- 已确认的当前行为（源码与 S10 表达）：`destroy` 是权威且不带最终位置；逻辑立即停止、命中计数不再增加；视觉停在销毁时视觉位置按 `tailDuration` 淡出；迟到样本、重复销毁、同 id 复活、迟到销毁均被拒绝/保持幂等。
- 待决定（未在本次任务中批准）：`destroyedIds` 墓碑上限与回收策略；是否将子弹接入实体/表现主链；是否需要每弹种配置及配置来源；是否增加独立 asmdef。以上均为后续讨论事项，不改变本试点已记录的现有行为。
- 下一步建议（按授权另开任务）：先补充上节列出的边界/失败用例并保留现有 S10 负控，再根据真实协议与表现需求决定最小接入范围；任何扩展都先核对 `BulletRegistry`/`BulletRuntime` 的公开契约与 `EntitySession`/`AppMain` 的最小调用链。
