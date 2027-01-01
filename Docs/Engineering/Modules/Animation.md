# game-animation：角色动画播放器与 Animancer 适配

> 当前状态导航与缺口。基线：Mac checkout `08d90f7`（任务给定；本次仅只读核查源码与文档，未运行 Unity、测试或脚本，未核对工作区差异）。本文只写源码可见的当前实现与缺失契约，不把评审草案、历史验收或建议写成已生效结论。

## 1. 设计（先图后文）

### 1.1 总体依赖与边界

```mermaid
flowchart LR
    Life["Unity 激活路径<br/>PrefabView.LoadBound 绑定 ViewMonoComponent<br/>EntityView.SwitchToStandby → root.SetActive(true)"]
    Caller["外部调用方<br/>当前仓库无 ApplyMotion / PlayAction / EndAction 生产调用点"]
    View["ViewMonoComponent · game-views<br/>IsBound"]

    subgraph MOD["game-animation"]
        Binding["ModelAnimationBinding<br/>模型根可选组件"]
        Player["AnimationPlayer<br/>每个绑定实例一个"]
        Core["IAnimationBackend<br/>接口"]
        Backend["AnimancerProBackend<br/>Animancer Pro 适配"]
    end

    Motion["MotionSnapshot / speed · game-entities"]
    Req["AnimationRequest<br/>逻辑 Key + 时间 / 偏移 / 融合 / 倍速"]
    Anim["AnimancerComponent / AnimationClip<br/>Assets/Plugins/Animancer"]

    Life -->|"OnEnable / OnDisable"| Binding
    Binding -->|"OnEnable 校验"| View
    Caller -.->|"当前未接线"| Binding
    Motion -.->|"ApplyMotion（未接线）"| Binding
    Req -.->|"PlayAction / EndAction（未接线）"| Binding
    Binding -->|"OnEnable 创建 / OnDisable 丢弃"| Player
    Binding -->|"持有"| Backend
    Player -->|"backend"| Core
    Backend ..|> Core
    Backend -->|"Play / Time / Speed / OnEnd"| Anim
```

输入是基础运动意图与逻辑动作键请求，输出只作用于当前模型根上的 `AnimancerComponent`。模块不决定技能、移动、优先级、网络或 Root Motion，不加载/归还 Clip；Clips、Animancer 组件与模型实例由外部资源和 View 体系持有。当前没有模型 Prefab/Scene 引用 `ModelAnimationBinding`，源码检索也只有其自身 `.meta` 命中脚本 GUID。

### 1.2 实际类关系

```mermaid
classDiagram
    class AnimationPlayer {
        -IAnimationBackend backend
        -BaseMotion baseMotion
        -ActionHandle currentAction
        -long nextActionId$
        +AnimationPlayer(IAnimationBackend backend)
        +SetBaseMotion(BaseMotion motion) void
        +PlayAction(AnimationRequest request) ActionHandle
        +EndAction(ActionHandle handle, float blendSeconds) bool
        -RestoreIfCurrent(ActionHandle failed, ActionHandle previous) void
    }

    class ActionHandle {
        <<struct>>
        -long id
        ~ActionHandle(long id)
        +bool IsValid
        +Equals(ActionHandle other) bool
        +Equals(object obj) bool
        +GetHashCode() int
    }

    class IEquatable~ActionHandle~ {
        <<interface>>
    }

    class AnimationRequest {
        <<struct>>
        +string Key
        +double TriggerSeconds
        +float BlendSeconds
        +float SampleOffsetSeconds
        +float Speed
        +AnimationRequest(string key, double triggerSeconds, float blendSeconds, float sampleOffsetSeconds, float speed)
        ~IsNonnegativeFinite(float number) bool$
    }

    class BaseMotion {
        <<struct>>
        +LocomotionState State
        +float Speed
        +BaseMotion(LocomotionState state, float speed)
    }

    class LocomotionState {
        <<enumeration>>
        Idle
        Move
    }

    class IAnimationBackend {
        <<interface>>
        +PlayBase(BaseMotion motion) void
        +TryCrossFadeAction(AnimationRequest request, ActionHandle handle) bool
        +ReturnToBase(BaseMotion motion, float blendSeconds) void
    }

    class AnimancerProBackend {
        -AnimancerComponent animancer
        -AnimationClip idle
        -AnimationClip move
        -Func~string, AnimationClip~ resolveAction
        -float baseBlendSeconds
        -float moveReferenceSpeed
        -Action~ActionHandle~ onActionEnded
        -AnimancerState activeAction
        -ActionHandle actionHandle
        +CreatePlayer(AnimancerComponent animancer, AnimationClip idle, AnimationClip move, Func~string, AnimationClip~ resolveAction, float baseBlendSeconds, float moveReferenceSpeed) AnimationPlayer$
        ~CreatePlayer(AnimancerComponent animancer, AnimationClip idle, AnimationClip move, Func~string, AnimationClip~ resolveAction, float baseBlendSeconds, float moveReferenceSpeed, out AnimancerProBackend backend) AnimationPlayer$
        ~DetachCallbacks() void
        +PlayBase(BaseMotion motion) void
        +ReturnToBase(BaseMotion motion, float blendSeconds) void
        +TryCrossFadeAction(AnimationRequest request, ActionHandle handle) bool
        -PlayBase(BaseMotion motion, float blendSeconds) void
        -ForgetAction() void
        -IsFinite(float number) bool$
    }

    class ModelAnimationBinding {
        -AnimancerComponent animancer
        -AnimationClip idle
        -AnimationClip move
        -float baseBlendSeconds
        -float moveReferenceSpeed
        -ActionClip[] actions
        -Dictionary~string, AnimationClip~ actionClips
        -AnimationPlayer player
        -AnimancerProBackend backend
        +bool IsReady
        -OnEnable() void
        -OnDisable() void
        +ApplyMotion(MotionSnapshot snapshot, float speed) bool
        +PlayAction(AnimationRequest request) ActionHandle
        +EndAction(ActionHandle handle, float blendSeconds) bool
        -ResolveAction(string key) AnimationClip
        -IsNonnegativeFinite(float value) bool$
    }

    class ActionClip {
        <<private nested struct>>
        +string Key
        +AnimationClip Clip
    }

    class MonoBehaviour {
        <<UnityEngine>>
    }

    class ViewMonoComponent {
        +bool IsBound
        +Bind(Vector3 position) void
        +Unbind() void
    }

    class MotionSnapshot {
        <<struct>>
        +Vec3 ClientPosition
        +MoveMode MoveMode
        +bool IsLocked
    }

    class MoveMode {
        <<enumeration>>
        Idle
        Joystick
        Path
        Skill
        Forced
    }

    AnimationPlayer --> IAnimationBackend : backend
    AnimationPlayer ..> AnimationRequest : PlayAction
    AnimationPlayer ..> ActionHandle : 身份校验
    AnimationPlayer *-- BaseMotion : 最近基础意图
    BaseMotion --> LocomotionState
    ActionHandle ..|> IEquatable~ActionHandle~ : 实现
    MonoBehaviour <|-- ModelAnimationBinding : 继承
    MonoBehaviour <|-- ViewMonoComponent : 继承
    ModelAnimationBinding *-- AnimationPlayer : OnEnable 创建
    ModelAnimationBinding *-- AnimancerProBackend : 同生命周期
    ModelAnimationBinding *-- ActionClip : actions[]
    ModelAnimationBinding ..> ViewMonoComponent : OnEnable 读 IsBound
    ModelAnimationBinding ..> MotionSnapshot : ApplyMotion 读取
    ModelAnimationBinding ..> MoveMode
    ModelAnimationBinding ..> AnimancerProBackend : CreatePlayer / DetachCallbacks
    AnimancerProBackend ..|> IAnimationBackend
    AnimancerProBackend ..> AnimationRequest
    AnimancerProBackend ..> ActionHandle
    AnimancerProBackend ..> BaseMotion
    AnimancerProBackend --> AnimancerComponent : Play
```

### 1.3 关键流程

**模型激活/停用。** 触发点来自 `PrefabView.LoadBound` 绑定 `ViewMonoComponent` 后的激活（`PrefabView.cs:331-345`；`ViewMonoComponent.cs:22-31`），再由 `EntityView.SwitchToStandby` 先 `StageModel`、`root.SetActive(true)`、`Rebind`，隐藏旧模型 `SetActive(false)`（`EntityView.cs:184-231`）。

```mermaid
flowchart TD
    Start["PrefabView.LoadBound 绑定 ViewMonoComponent<br/>EntityView.SwitchToStandby root.SetActive(true)"] --> Enable["ModelAnimationBinding.OnEnable"]
    Enable --> Bound{"同根 ViewMonoComponent 存在且 IsBound?"}
    Bound -->|"否"| Skip["直接返回；player 保持 null"]
    Bound -->|"是"| Valid{"animancer/Animator/idle/move 有效<br/>baseBlendSeconds>=0 且 moveReferenceSpeed>0<br/>均为有限值?"}
    Valid -->|"否"| Warn["Debug.LogWarning 后返回"]
    Valid -->|"是"| Build["清空 actionClips；跳过空 Key 或空 Clip<br/>重复 Key → LogWarning 后返回"]
    Build -->|"无重复"| Create["AnimancerProBackend.CreatePlayer<br/>new AnimationPlayer 立即 backend.PlayBase(default Idle)"]
    Create --> Ready["IsReady == true"]
    Ready --> Disable["OnDisable / 模型失活"]
    Disable --> Detach["backend.DetachCallbacks()<br/>清 activeAction、handle、旧 OnEnd；player=null"]
```

**动作请求、覆盖与结束。** `PlayAction` 先登记新句柄再调用后端，以隔离同步结束和旧回调（`AnimationPlayer.cs:35-61`）；`TryCrossFadeAction` 先解析 Clip 和校验非循环偏移，失败前不改播放（`AnimancerProBackend.cs:80-110`）。

```mermaid
flowchart TD
    Req["调用方创建 AnimationRequest"] --> Validate["构造校验 Key 非空白、trigger 有限<br/>blend/offset>=0 有限、speed>0 有限"]
    Validate -->|"非法"| Throw["ArgumentException / ArgumentOutOfRangeException"]
    Validate --> Call["ModelAnimationBinding.PlayAction(request)"]
    Call --> Ready{"player != null?"}
    Ready -->|"否"| Default["返回 default ActionHandle"]
    Ready -->|"是"| NullKey{"request.Key == null?"}
    NullKey -->|"是"| Default
    NullKey -->|"否"| Register["Interlocked 生成新 handle；currentAction = 新 handle"]
    Register --> Resolve["backend.TryCrossFadeAction(request, handle)"]
    Resolve --> Found{"resolveAction(Key) 非空<br/>且（循环 或 offset < clip.length）?"}
    Found -->|"否"| Fail["RestoreIfCurrent 恢复 previous；返回 default<br/>后端尚未 ForgetAction，旧播放保留"]
    Found -->|"是"| Play["ForgetAction 摘旧 OnEnd<br/>animancer.Play(clip, blend, FadeMode.FromStart)<br/>state.Time = offset；state.Speed = request.Speed"]
    Play --> Loop{"clip.isLooping?"}
    Loop -->|"是"| Stay["不注册 OnEnd；保持当前动作直到显式 EndAction"]
    Loop -->|"否"| EndEvent["注册 OnEnd 守卫：ReferenceEquals(activeAction,state)<br/>且 actionHandle == handle"]
    EndEvent --> Ended{"片段自然结束"}
    Ended -->|"守卫通过"| Auto["ForgetAction → onActionEnded(handle)<br/>player.EndAction(handle, baseBlendSeconds)<br/>回最近 BaseMotion"]
    Ended -->|"旧 state / 旧 handle"| Ignore["忽略"]
    Stay --> Explicit["调用方 EndAction(handle, blendSeconds)"]
    Auto --> Explicit
    Explicit --> Match{"handle 有效且等于 currentAction?"}
    Match -->|"否"| False["返回 false"]
    Match -->|"是"| Blend{"blendSeconds 非负且有限?"}
    Blend -->|"否"| Throw
    Blend -->|"是"| Return["currentAction = default；backend.ReturnToBase(baseMotion, blendSeconds)<br/>ForgetAction + PlayBase(最新基础状态)"]
```

**基础运动。** `ApplyMotion(snapshot, speed)`：`player == null` 或 `snapshot.IsLocked` 返回 `false`；`MoveMode.Idle` → `SetBaseMotion(default)`，`Joystick`/`Path` → `SetBaseMotion(new BaseMotion(Move, speed))`，`Skill`/`Forced` 返回 `false`（`ModelAnimationBinding.cs:81-100`）。`SetBaseMotion` 仅在 `State`/`Speed` 任一变化时更新；有当前动作时只保存最新基础意图，不调后端；无当前动作时调用 `backend.PlayBase(baseMotion)`（`AnimationPlayer.cs:20-32`）。`AnimancerProBackend` 对基础状态使用 `FadeMode.FixedDuration`，Idle 速度为 1，Move 速度为 `motion.Speed / moveReferenceSpeed`（`AnimancerProBackend.cs:112-118`）。

## 2. 导航与职责

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-animation` |
| 状态 | `legacy`（`MODULES.json`；`testPaths` 为空，无仓库内专属测试与生产接线） |
| 负责人 | 待指定 |
| 基线 | `08d90f7`（用户给定 Mac checkout；工作区差异本次未检查） |
| 职责 | 每个角色表现一套 `AnimationPlayer`：持续维护 Idle/Move 基础意图，并允许一个动作覆盖；`AnimancerProBackend` 将解析好的 Clip 接到 Animancer Pro。不负责技能/移动/网络规则、优先级表、Root Motion、资源加载和模型生命周期。 |
| 源码目录 | `Assets/Game/Runtime/Features/Animation/`：`AnimationPlayer.cs`、`ActionHandle.cs`、`AnimationRequest.cs`、`BaseMotion.cs`、`IAnimationBackend.cs`；`AnimancerPro/`：`AnimancerProBackend.cs`、`ModelAnimationBinding.cs`、`LGame.Game.Animation.AnimancerPro.asmdef` |
| 程序集 | 核心五文件编入共享 `LGame.Game`（`Assets/Game/Runtime/LGame.Game.asmdef`，不引用 Animancer）；适配子程序集：文件名 `LGame.Game.Animation.AnimancerPro.asmdef`，程序集名 `LGame.Game.Animations.AnimancerPro`，引用 `LGame.Game` + `Animancer`。 |
| 配置/资源 | `ModelAnimationBinding` 序列化字段：`animancer`、`idle`、`move`、`baseBlendSeconds`（默认 0.1，Min 0）、`moveReferenceSpeed`（默认 3，Min 0.001）、`actions[]`（Key→AnimationClip）。无模块自有 Prefab/Scene/Addressables 资产；未发现项目内挂载该组件的模型或资源引用。Animancer 插件位于 `Assets/Plugins/Animancer`（第三方，授权与本地启用边界见调研文档）。 |
| 直接依赖 | 索引：`game-entities`、`game-views`。源码：适配层 `ModelAnimationBinding` 读取 `MotionSnapshot`/`MoveMode`（`game-entities`）与 `ViewMonoComponent`（`game-views`）；核心动画类型不依赖业务模块。外部：UnityEngine/Animancer。 |
| 现有文档 | [播放器设计评审草案（设计意图）](../../Animation/animation-player-design.md#我推荐的边界)、[待确认决策](../../Animation/animation-player-design.md#只需先确认的决策)、[Animancer 依赖与授权](../../Animation/animation-plugin-research.md#project3d-已启用仅本地)、[Stars 事件链参考](../../Animation/stars-animation-reference.md#2-技能动画事件的全链)、[验收回执](../../Animation/animation-player-validation.md#模型交付与移动输入接缝)。草案中“尚未实现”的旧段落已不代表当前源码。 |
| 测试入口 | 无模块专属测试（`MODULES.json testPaths=[]`）；仓库内未发现引用本模块类型的测试文件。仅有历史验收回执与 Stars 参考，未在本次复跑。 |

**实际调用证据（当前工作区）**

- `ApplyMotion`/`PlayAction`/`EndAction` 的调用点检索只命中模块自身与其它类型的同名方法，未发现生产宿主调用 `ModelAnimationBinding`，也未发现通过 `GetComponent`/`AddComponent` 使用它的代码。
- 生命周期接缝只落实在 `ModelAnimationBinding.OnEnable/OnDisable` 对 `ViewMonoComponent.IsBound` 的检查；移动宿主、Animancer 资产与动作映射尚未接入真实模型。

## 3. 接口契约、所有权与失败路径

- **纯托管核心**：`AnimationPlayer` 每个实例持有一个 `IAnimationBackend`、一个基础意图和至多一个当前动作；构造要求 backend 非空并立即 `PlayBase(default BaseMotion)`（Idle/0）。动作身份是每次 `PlayAction` 生成的全局递增句柄（同一 Clip 连播也换新句柄），不是 Clip 键；旧句柄不能结束新动作。`AnimationRequest.TriggerSeconds` 仅被保存，当前后端/播放器不读取，不做定时或过期判断；`SampleOffsetSeconds` 只用于起播时间。`AnimationPlayer` 注释约定单表现线程调用，仅句柄计数使用原子自增。
- **动作替换与返回**：新动作成功启动前先摘除旧动作 `OnEnd` 并清除旧跟踪字段；非循环动作自然结束时，仅当 `activeAction`/句柄仍匹配才回调 `player.EndAction(handle, baseBlendSeconds)`，返回最新基础状态（覆盖期间 `SetBaseMotion` 仍持续更新最新值，因此可回到 Move 而非固定 Idle）。循环动作不自动结束，必须显式 `EndAction`。`EndAction` 对无效或不匹配句柄返回 `false`；匹配句柄再校验 `blendSeconds` 非负有限，随后先清 `currentAction` 再调用后端。
- **后端契约**：`IAnimationBackend.TryCrossFadeAction` 返回 `false` 时必须保留已有播放；`true` 时立即选中新动作并从当前混出姿态融合（`BlendSeconds == 0` 为硬切）。`AnimancerProBackend` 每次调用都通过 `resolveAction(Key)` 查询 Clip，自身不缓存；绑定组件的 `ResolveAction` 查询 `OnEnable` 构建的 `actionClips` 字典。Clip 为空或非循环且 `SampleOffsetSeconds >= clip.length` 返回 `false`；成功后才 `ForgetAction` 并 `Play`。`ReturnToBase` 先清动作再播放最新基础状态。`DetachCallbacks` 只解绑旧结束回调，不停止 Animancer、不替换模型、不改资源。
- **组件装配**：只有模型根 `ViewMonoComponent` 已绑定且激活时才创建播放器；缺少组件/未绑定直接跳过，缺少 Animancer/Animator/Idle/Move 或参数非法只告警；动作表跳过空 Key 或空 Clip，重复 Key 告警并使组件保持未就绪。`OnDisable` 释放托管播放器和旧回调；重新启用按当前序列化配置新建，不保留此前动作或基础状态。
- **输入边界**：`ApplyMotion` 只解释 Idle/Joystick/Path，不读取 `ClientPosition`，不写位置、速度或 Root Motion；`PlayAction`/`EndAction` 不检查 `IsLocked` 或 `MoveMode`，由调用方保证时机。`BaseMotion` 校验 Idle/Move 与非负有限 Speed；`AnimationRequest` 校验非空白 Key、有限 Trigger、非负有限 Blend/Offset、正且有限的 Speed；`ActionHandle` 只有值与相等判断，无公开构造。
- **所有权/资源**：`ModelAnimationBinding` 只引用同根 `AnimancerComponent` 与序列化 Clip，不加载或创建资源、不持有资源凭证、不销毁 GameObject/Clip/Animancer；它在 `OnEnable` 由 `actions` 构建 `actionClips`（Key→AnimationClip）查询字典供 `ResolveAction` 使用，这是运行期查询表而非资源加载缓存。模型激活、隐藏、回收和资源凭证由 `EntityView`/`PrefabView`/资源服务负责（见[主模型双槽、换模与挂件](../../Entities/README.md#主模型双槽换模与挂件)）。核心无静态注册表，唯一静态状态是句柄计数。
- **失败/丢失路径**：
  - 未绑定、配置不完整、重复 Key：不创建播放器或保持未就绪；`IsReady == false` 时 `PlayAction` 返回默认句柄、`EndAction` 和 `ApplyMotion` 返回 `false`。
  - 缺 Clip 或非循环偏移越界：`TryCrossFadeAction` 在修改播放前返回 `false`；`AnimationPlayer` 恢复前一动作句柄，旧播放继续。
  - 旧尾帧/旧回调：`ForgetAction` 摘除旧 `OnEnd`，闭包同时校验 `activeAction` 引用与句柄，旧回调不会结束新动作。
  - 换模：旧模型由 `EntityView` 保留到新模型交付成功，随后旧根 `SetActive(false)` 触发 `OnDisable` 解绑回调；新模型启用时新建播放器并从默认 Idle 开始。**当前没有跨模型迁移动作/基础运动/偏移的契约或实现**，旧句柄也不会命中新播放器。
  - 异常：`AnimationPlayer.PlayAction` 捕获后端异常、恢复句柄并重抛；但 `AnimancerProBackend` 在调用 `animancer.Play` 之前已执行 `ForgetAction`，没有回滚旧动作状态。`EndAction` 在调用后端前已清空 `currentAction`；后端抛错不会恢复。两者为需确认的异常原子性缺口。

## 4. 缺失契约（待设计/确认，不作为已批准实现）

1. **生产宿主与路由**：谁按实体表现持有/取得 `ModelAnimationBinding`，谁把移动快照和技能/NPC 事件路由到 `ApplyMotion`/`PlayAction`/`EndAction`；技能重发、恢复偏移与预播确认由谁配对。当前只有模块内组件，无实体级访问入口。
2. **换模连续性**：动作进行中换模时，新模型从默认 Idle 重启，动作和最新 Move 意图不迁移；需决定迁移、按模型映射续播、明确取消还是保留旧模型播放，并定义缺目标动作时的策略。
3. **动作时序与状态映射**：`TriggerSeconds` 未被消费；`Skill`、`Forced`、`IsLocked`、受击/死亡/打断/冻结不映射到了播放规则；`PlayAction` 不受锁定保护。需确认这些规则归哪层，以及是否支持队列/优先级/打断。
4. **异常原子性**：确认 `TryCrossFadeAction`/`EndAction` 抛异常后的强契约（保留当前动作及回调，还是允许进入未跟踪状态），并补齐后端回滚与测试。
5. **资源就绪/取消**：当前 `resolveAction` 同步查表，无异步加载、取消、迟到回执或模型代次；缺 Clip 仅返回 `false`。需确认 Clip 预加载归属、失败策略及是否要求同帧起播。
6. **配置校验与失败策略**：重复 Key 使整个组件不就绪、空条目静默跳过、只写日志；需确认是否在 Editor 导入/校验阶段拦截以及错误暴露方式。
7. **测试契约**：缺少仓库内可复跑的核心/真实 Unity/换模用例与固定夹具；需补齐后再更新 `MODULES.json` 的 `testPaths`（索引更新另行协调）。

## 5. 扩展方式（示例：新增一个逻辑动作键；尚未接线）

1. 在真实角色模型 Prefab 根节点配置同根 `AnimancerComponent`（Animator 已绑定）、`idle`/`move` 片段、`baseBlendSeconds`、`moveReferenceSpeed`，并在 `ModelAnimationBinding.actions` 增加 `{ Key = "Dash", Clip = <AnimationClip> }`。模型须走 `PrefabView.LoadBound`/`EntityView` 激活路径，确保 `ViewMonoComponent` 先绑定再 `OnEnable`；不要手改 GUID/`.meta`，Clip 必须随 Prefab 依赖或既有资源流程已加载。当前仓库没有现成模型 Prefab 可直接挂载。
2. 在持有当前已交付模型的业务宿主中（该宿主与取组件入口当前缺失，属于第 4 节缺口）调用 `binding.ApplyMotion(snapshot, speed)` 更新基础状态；在技能/表现事件处调用 `binding.PlayAction(new AnimationRequest("Dash", triggerSeconds, blendSeconds, sampleOffsetSeconds, speed))`。有效句柄可用于显式 `EndAction(handle, blendSeconds)`；新动作会覆盖旧动作，旧句柄调用返回 `false`。该组件不自行订阅技能事件。
3. 若新增仅用于业务或适配器，保持核心 `LGame.Game` 不引用 Animancer；需要 Animancer 类型的新代码放入 `AnimancerPro/` 并由 `LGame.Game.Animation.AnimancerPro.asmdef` 引用 `Animancer` 与 `LGame.Game`，避免厂商类型泄漏到核心契约。
4. 验收建议（待实现）：通过真实激活路径验证 ①Idle/Move 更新后 `PlayAction("Dash")` 覆盖并在自然结束/显式结束后回最新基础状态；②`blendSeconds` 为 0 和不同非零值的姿态/权重；③融合中切第二个动作及同 Clip 连播仍取新句柄；④缺 Clip、非循环偏移越界、旧尾帧/旧句柄、未绑定/重复 Key 负控；⑤异步换模期间旧模型与新模型回调隔离。当前无仓库内测试入口或夹具，不能以本页示例代替运行证据。

## 6. 测试与历史证据

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| 核心托管契约（基础状态/动作身份/句柄/同步回调/失败） | `AnimationPlayer` 与替身后端；文档记 15/15 | 历史记录未在仓库内保留源版本与环境细节 | [验收回执](../../Animation/animation-player-validation.md#角色动画核心与-animancer-pro-验收回执) | 历史，未复跑；仓库无测试文件 |
| 真实 Animancer 过渡/骨骼姿态/抢占 | 隔离 Unity 2022.3.62f3c1 + Animancer 7.4.2.25；文档记 7/7 | 历史记录；XML/清单 SHA-256 记于回执，本次未校验 | 同上 | 历史，未复跑；固件不在仓库 |
| 模型交付/换模/移动快照夹层 | 隔离真实 Unity PlayMode；文档记 3/3 | 历史记录；文档未给出测试源文件 | [模型交付与移动输入接缝](../../Animation/animation-player-validation.md#模型交付与移动输入接缝) | 历史，未复跑 |
| 仓库内模块专属测试 | `MODULES.json` `testPaths=[]`；定向检索无测试引用本模块类型 | 当前工作区 | 本页源码核查 | 未运行/缺口 |
| 异常回滚、真实角色模型、业务接线、Root Motion、分层动作、联网 | 文档明确未验或源码未接 | — | 回执与当前源码 | 未验证 |
| 仓库内独立 Animancer 许可/版本启用 | 本地启用记录见调研文档 | 历史文档，本次未重验许可或插件文件 | [Animancer 依赖与授权](../../Animation/animation-plugin-research.md#project3d-已启用仅本地) | 文档记录，非本次验证 |

静态核查范围：仅本模块源码、直接边界类型、`MODULES.json` 对应条目及上述文档；未运行 Unity EditMode/PlayMode、Player、Addressables、性能或视觉验收。Mermaid 图未通过实际渲染器预览，仅按源码人工核对语法与内容。

## 7. 已知限制、未验证项与下一步

- 当前真实限制：无生产调用方、无项目模型资源、无仓库内测试；`AnimationRequest.TriggerSeconds` 与 `MotionSnapshot.ClientPosition` 未参与逻辑；无 Root Motion/位移写入、无 Avatar Mask/分层或覆盖栈；循环动作不会自动结束；换模不继承动作与基础意图；后端异常不回滚；`ModelAnimationBinding` 未就绪只通过日志和 `IsReady` 暴露。
- 历史验收仅代表回执所述隔离环境，不等于当前 `08d90f7` 工作区或真实 Addressables/Player 通过；`Assets/Plugins/Animancer` 为本地厂商资源，授权与再分发边界沿用调研文档。
- 下一步最小可验收任务（建议，需确认）：先确定生产宿主与换模契约 → 补入仓核心与真实 Unity 激活路径用例 → 用真实角色 Prefab 接 `ModelAnimationBinding`、移动快照与第一条技能动作事件。不要把评审草案中的旧“未实现”描述当现状，也不要把本文缺口当已批准方案。
