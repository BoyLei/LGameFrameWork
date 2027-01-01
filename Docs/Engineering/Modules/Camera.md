# game-camera 模块补充（当前实现与缺口）

本页只补充当前源码的真实实现、调用契约与缺口；需求与外部参考复用既有文档，不重复历史。基线按任务给定为 `08d90f7`（Mac checkout），不把历史文档或历史验证当作本轮运行结果。

## 1. 总体依赖与边界

```mermaid
flowchart LR
    Host["上层宿主 / 相机控制器<br/>（目标源码检索未发现调用点）"]
    Clock["注入时钟 Func<double>（秒）"]
    Player["CameraPlayer<br/>LGame.Game.Cameras"]
    Output["Vector3 局部偏移 / Pose"]
    Camera["Unity Camera 或上层基础位姿"]

    Host -->|"PlayShake / PlayOffset / Stop / Clear"| Player
    Host -->|"Compose(basePose)"| Player
    Clock -->|"now()"| Player
    Player --> Output
    Output --> Host
    Host -->|"一次写入最终位姿<br/>本模块不持有 Camera"| Camera
```

- 当前模块只有一个顶层类型 `CameraPlayer`（含公开嵌套 `sealed` 类 `Handle` 与私有嵌套 `readonly struct` `Effect`），负责按时间采样并合成临时局部平移；不持有 `Camera`、`Transform`、`GameObject`，不负责基础跟随、玩家输入、视角限制、FOV、Timeline、资源加载或启动装配。
- 模块目录下无配置、Prefab、Scene、Addressables 资源；对 `Assets` 的定向引用检索只命中源码自身，未发现调用方或测试。
- 代码位于程序集 `LGame.Game`（`Assets/Game/Runtime/LGame.Game.asmdef`）；asmdef 引用 `LGameFramework.Runtime` 与 `AddressableResources.Runtime`，但 `CameraPlayer.cs` 本身只使用 `System`、`System.Collections.Generic`、`UnityEngine`。

## 2. 实际类关系

```mermaid
classDiagram
    class CameraPlayer {
        <<sealed>>
        -Func~double~ now
        -List~Effect~ effects
        +CameraPlayer(Func~double~ now)
        +PlayShake(Vector3 localAmplitude, float frequencyHz, float durationSeconds) Handle
        +PlayOffset(Vector3 localDisplacement, float durationSeconds) Handle
        +Stop(Handle handle) bool
        +Clear() void
        +SampleLocalOffset() Vector3
        +Compose(Pose basePose) Pose
        -Add(Vector3 displacement, float duration, float shakeFrequency) Handle
        -RequirePositiveFinite(float value, string name) void
        -IsFinite(float value) bool
    }
    class Handle {
        <<sealed>>
        ~Handle()
    }
    class Effect {
        <<struct>>
        +Handle Handle
        +double Start
        +float Duration
        +Vector3 Displacement
        +float ShakeFrequency
        +Effect(Handle handle, double start, float duration, Vector3 displacement, float shakeFrequency)
    }

    CameraPlayer "1" *-- "0..*" Effect : effects
    CameraPlayer ..> Handle : 返回 / 传入
    Effect --> Handle : ReferenceEquals 身份
```

源码位置：`Assets/Game/Runtime/Features/Camera/CameraPlayer.cs:8-161`。`CameraPlayer`、`Handle` 均为 `sealed`；`now` 与 `effects` 为 `readonly`；`Effect` 为私有 `readonly struct`，公开字段也是 `readonly`；`Handle` 为公开嵌套类但构造函数为 `internal`，外部程序集不能构造，同一 `LGame.Game` 程序集内可构造，公开 API 中仅由 `PlayShake`/`PlayOffset` 返回；`RequirePositiveFinite`、`IsFinite` 为私有静态方法。

## 3. 关键调用、采样与失败路径

```mermaid
flowchart TD
    P["PlayShake(localAmplitude, frequencyHz, durationSeconds)<br/>PlayOffset(localDisplacement, durationSeconds)"] --> V{"参数校验<br/>Shake 先校验 frequency，随后 duration / displacement"}
    V -->|"frequency/duration <= 0 或非有限<br/>displacement 非有限"| E1["ArgumentOutOfRangeException<br/>不登记，不创建 Handle"]
    V -->|"参数合法"| N{"读取 now()：为 NaN / 无穷？"}
    N -->|"是"| E2["InvalidOperationException<br/>不登记，不创建 Handle"]
    N -->|"否"| A["Start = 已读取并校验的 now()<br/>new Handle；effects.Add(Effect)"]
    A --> S["SampleLocalOffset()"]
    S --> T{"now() 为 NaN / 无穷？"}
    T -->|"是"| Z["直接返回 Vector3.zero<br/>不裁剪，不修改 effects"]
    T -->|"否"| L["按索引遍历 effects，kept 计数"]
    L --> El{"elapsed = sampleTime - Start<br/>elapsed >= Duration？"}
    El -->|"是"| Skip["跳过，不写入 kept"]
    El -->|"否"| Keep["effects[kept] = effect；kept++"]
    Keep --> LE{"elapsed <= 0？"}
    LE -->|"是"| More{"还有 effect？"}
    LE -->|"否"| F{"ShakeFrequency == 0？"}
    F -->|"是：Offset"| O["progress = elapsed / Duration<br/>包络 0.5 - 0.5·cos(2π·progress)<br/>偏移 += Displacement × 包络"]
    F -->|"否：Shake"| H["phase = 2π·frequency·elapsed<br/>三轴相位为 phase × 1、× 1.37、× 0.73<br/>偏移 += 三轴 Sin × (1 - progress) × 幅度"]
    O --> More
    H --> More
    Skip --> More
    More -->|"是"| El
    More -->|"否"| Trim{"kept < effects.Count？"}
    Trim -->|"是"| Prune["RemoveRange(kept, count - kept)"]
    Trim -->|"否"| Ret["返回累计 offset"]
    Prune --> Ret
    Ret --> Compose["Compose(basePose)<br/>position = basePose.position + basePose.rotation × offset<br/>rotation 保持不变"]
```

- **时间与调度**：`Play*` 在登记时读取一次 `now()` 作为 `Start`；`SampleLocalOffset` 每次调用读取一次 `now()`，没有定时器、帧订阅或自动刷新。调用方负责每帧/每阶段调用及最终写回。时钟单位为秒；源码只检查有限性，不强制检查单调递增。
- **波形语义**：`PlayOffset` 以 `ShakeFrequency == 0f` 作为内部标记，余弦包络在起点与终点为零、中点达到峰值；`PlayShake` 为确定性三轴不同相位振荡并线性衰减，不使用随机数。两者都只产生局部平移，多个未过期效果按登记顺序累加，没有按键替换、优先级、打断或分组 Scope。
- **停止与清理**：`Stop(handle)` 按 `ReferenceEquals` 查找 `effects`，命中则 `RemoveAt` 并返回 `true`，否则 `false`。已过期的效果在下次 `SampleLocalOffset` 裁剪前仍留在列表里，此时 `Stop` 仍可能返回 `true`；裁剪后、重复停止、传入空或另一个实例的 `Handle` 返回 `false`。`Clear()` 清空所有效果，旧句柄之后 `Stop` 返回 `false`。过期效果只在采样时清除；从未再采样的过期效果不会被回收。
- **失败路径**：构造函数收到空时钟抛 `ArgumentNullException`；`PlayShake`/`PlayOffset` 的非法参数抛 `ArgumentOutOfRangeException`，`Play*` 时时钟返回非有限值抛 `InvalidOperationException`，两者都不会登记效果；`SampleLocalOffset` 遇到非有限时钟返回 `Vector3.zero` 且不裁剪；时钟倒退时 `elapsed <= 0` 的效果被保留但不贡献位移；注入时钟自身抛出的异常不被捕获，直接向调用方传播。
- **线程与所有权**：`effects` 为可变 `List<Effect>`，源码没有锁或线程约束声明；调用方应串行化对同一实例的访问。`Handle` 是公开 `sealed` 嵌套类，构造为 `internal`，同程序集内可构造，外部程序集不能构造；它不是 `IDisposable`，不拥有 Unity 资源。公开 API 中将 `Handle` 当作不透明身份使用，但这不是程序集内强制约束。

## 4. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-camera` |
| 状态 | `legacy`（按 `MODULES.json`；无专属测试） |
| 负责人 | 待指定 |
| 基线 | `08d90f7`（Mac checkout，任务给定；非运行证据） |
| 职责 | 只计算临时相机震动/偏移的局部平移并与基础 `Pose` 合成；不持有最终 `Camera`，不负责基础位姿、输入、视角限制、屏幕效果与装配。 |
| 源码目录 | `Assets/Game/Runtime/Features/Camera/CameraPlayer.cs`（同目录仅有对应 `.meta`，无局部 asmdef） |
| 程序集 | `LGame.Game`（`Assets/Game/Runtime/LGame.Game.asmdef`） |
| 配置/资源 | 无 |
| 直接依赖 | `MODULES.json`：无；外部：`System`、`System.Collections.Generic`、`UnityEngine`（`Vector3`、`Pose`） |
| 现有文档 | [Project3D 相机需求清单](../../Camera/requirements.md)、[Stars 相机与屏幕效果参考](../../Camera/stars-reference.md)、[旧版 1.1 FxPlayer 评审](../../旧版本设计/特效播放/1.1版本/fx-player-review.md)（历史材料，非现行契约） |
| 测试入口 | 无；`MODULES.json` 的 `testPaths` 为空，定向检索未发现 `CameraPlayer` 测试文件或调用方 |

既有文档边界：[需求清单](../../Camera/requirements.md)记录已确认方向与待确认项，其工程基线写的是更早的 `59cf250`，不是当前实现验收；[Stars 参考](../../Camera/stars-reference.md)只记录参考项目；旧版 1.1 评审中的 `SessionManager`/`FxPlayer`/Scope 与多播放器结构已被后续设计取代，当前源码没有这些类型，不能当作本模块契约。

## 5. 接口契约摘要

| 入口 | 输入 / 输出 | 行为与调用时机 |
| --- | --- | --- |
| `CameraPlayer(Func<double> now)` | 注入秒级时钟；空值抛 `ArgumentNullException` | 构造后无可播放效果；不自动采样。 |
| `PlayShake(Vector3 localAmplitude, float frequencyHz, float durationSeconds)` | 返回新 `Handle` | 要求频率、时长正且有限，幅度分量有限；读取时钟登记，自身不立即改位姿。 |
| `PlayOffset(Vector3 localDisplacement, float durationSeconds)` | 返回新 `Handle` | 要求时长正且有限，位移分量有限；以频率 0 标记偏移效果。 |
| `Stop(Handle handle)` | 返回是否命中并移除 | 仅按对象身份停止当前列表中对应效果；不抛异常，不处理其他效果。 |
| `Clear()` | 无返回 | 清空全部效果；不使已返回句柄对象失效，但旧句柄无法再命中。 |
| `SampleLocalOffset()` | 返回当前局部 `Vector3` 偏移 | 以调用时 `now()` 采样、累加、清除已过期效果；非有限时钟返回零且不修改列表。 |
| `Compose(Pose basePose)` | 返回新 `Pose` | 调用一次 `SampleLocalOffset`；把局部偏移经 `basePose.rotation` 旋转后加到 `basePose.position`，保持 `basePose.rotation`。 |

当前 `Compose` 只能表达平移偏移；旋转、FOV 或投影效果没有对应输入/输出通道，不能由现有接口隐式实现。调用方若分别调用 `SampleLocalOffset` 和 `Compose`，会各读取一次时钟，没有同帧去重。

## 6. 扩展与验收方式（建议，非已批准实现）

接入上层相机控制或新增效果时：

1. **最小接入**：在模块外创建每个相机所有者自己的 `CameraPlayer`，注入实际单调有限秒级时钟；在基础跟随/输入计算完 `basePose` 后，每帧调用一次 `Compose(basePose)` 并将结果写回真实 `Camera`；技能/演出保存 `PlayShake`、`PlayOffset` 返回的 `Handle`，结束时 `Stop(handle)` 或 `Clear()`。不需要改 asmdef、Prefab、Scene 或 GUID。
2. **新增位移波形**：只涉及 `Assets/Game/Runtime/Features/Camera/CameraPlayer.cs`；当前用 `ShakeFrequency == 0f` 区分 Offset/Shake，扩展成显式效果种类或多公开一个 `Play...` 方法时，应在 `Effect` 保存区分字段并在 `SampleLocalOffset` 增加分支，同时保持过期裁剪、累加、失败和 `Handle` 契约不变。若要新增旋转/FOV 等非平移输出，则必须同时改公开输出类型/接口及所有上层写回点，不能只改内部波形。
3. **测试路径**：当前没有模块测试；建议在现有 EditMode 测试目录增加独立测试文件（例如 `Assets/Game/Tests/EditMode/CameraPlayerTests.cs`，仅建议，尚未创建或登记）。用可控假时钟覆盖：偏移中点峰值及起终点归零、震动确定性衰减、`Compose` 旋转后叠加且不改 `rotation`、多效果累加、负值/零/非有限参数失败、采样时钟非有限返回零且不裁剪、时钟倒退、重复/跨实例 `Stop`、`Clear`，以及“过期未采样仍可 `Stop`，采样裁剪后返回 `false`”。由项目现有 Unity EditMode Test Runner 执行；本轮未运行任何测试。

## 7. 测试证据与明确缺口

| 场景 | 现有入口 / 断言依据 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| 正常：震动/偏移采样、合成、多效果累加 | 源码 `CameraPlayer.cs:42-46,48-51,72-128`；无专属测试入口 | `08d90f7`，Mac checkout | `MODULES.json` `testPaths: []`；目标检索无测试 | 未运行；无测试 |
| 边界：起终点、零位移、过期裁剪、时钟倒退、非有限采样时钟 | 源码 `CameraPlayer.cs:72-123` | 同上 | 同上 | 未运行；无测试 |
| 失败/负控：非法参数、非有限登记时钟、重复/跨实例句柄、`Clear` 后句柄 | 源码 `CameraPlayer.cs:14-17,42-70,130-160` | 同上 | 同上 | 未运行；无测试 |

- **已知限制**：无调用方和启动装配证据，无 Unity 场景/真实 `Camera` 集成验收，无 PlayMode、性能或视觉验证，无资源生命周期测试；过期清除依赖再次采样；无锁、无线程安全声明；仅支持局部平移。
- **待确认**：谁负责创建和每帧驱动 `CameraPlayer`、使用哪个单调时钟源、何时在 `Sample` 与最终写回之间排序；是否需要 FOV/旋转/屏幕效果、按来源替换或优先级、事件作用域和打断规则；这些需求见[相机需求清单](../../Camera/requirements.md)，当前源码均未回答。
- **验证声明**：本页仅基于源码与既有文档的静态阅读；未运行 Unity、测试或网络，Mermaid 图仅做了语法静态编写，未在渲染器中实际预览。
