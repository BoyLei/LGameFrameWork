# Project3D 动画播放器与状态机（评审草案）

```mermaid
flowchart LR
    M["运动表现输入<br/>Idle / Move、速度"]
    N["NPC 演出调度<br/>可选的 Idle 小动作"]
    S["技能动画事件帧<br/>开始 / 替换 / 结束"]
    A["每个实体表现的 AnimationPlayer<br/>持续基础状态 + 一个当前动作覆盖"]
    L["模型动画表<br/>逻辑动作键 → 该模型的 Clip / 过渡"]
    B["IAnimationBackend<br/>从当前混合姿态立即切入，再按时长融合"]
    R["当前已交付模型<br/>播放实例隔离"]
    M --> A
    N --> A
    S --> A
    A --> L
    A --> B --> R
```

```mermaid
classDiagram
    class AnimationPlayer {
        -BaseMotion baseMotion
        -ActionHandle currentAction
        -long modelGeneration
        +SetBaseMotion(BaseMotion next)
        +PlayAction(AnimationRequest request) ActionHandle
        +EndAction(ActionHandle handle) bool
        +BindModel(ModelAnimationBinding model)
    }
    class AnimationRequest {
        <<value>>
        +AnimationKey Key
        +double TriggerSeconds
        +float BlendSeconds
        +float SampleOffsetSeconds
        +float Speed
    }
    class ActionHandle {
        <<value>>
        +long Id
    }
    class BaseMotion {
        <<value>>
        +LocomotionState State
        +float Speed
    }
    class ModelAnimationBinding {
        <<value>>
        +long Generation
        +IAnimationBackend Backend
        +ModelAnimationMap Map
    }
    class IAnimationBackend {
        <<interface>>
        +PlayBase(ResolvedAnimation clip)
        +CrossFadeAction(ResolvedAnimation clip, float offsetSeconds, float blendSeconds)
        +ReturnToBase(float blendSeconds)
    }
    AnimationPlayer --> "0..1" IAnimationBackend : 当前模型后端
    AnimationPlayer ..> AnimationRequest : 按请求启动
    AnimationPlayer ..> ActionHandle : 区分新旧动作
    AnimationPlayer *-- BaseMotion : 持续更新基础意图
    AnimationPlayer ..> ModelAnimationBinding : 当前模型交付
```

## 我推荐的边界

- **基础状态持续存在，动作只覆盖画面。** 基础先做 Idle / Move；NPC 站立小演出是低优先动作，不给每条动作配固定状态节点。技能动作通常覆盖小演出；覆盖期间基础仍更新，动作结束回「最新 Idle 或 Move」，而不是写死回 Idle。受击、死亡、打断技能是否能动等仍由各自业务状态决定，不在此发明战斗优先级表。
- **切入时点和融合时长是两件事。** 技能事件帧到时，接纳新动作就让它立刻参与采样，不等前动作自然结束，也不等前一轮 CrossFade 吃完。新动作从**当前已经混出的画面**融入，在配置的时长内改变权重；明确填 0 才硬切。冲刺→刹车：同一技能的下一编号动作覆盖冲刺，立即取刹车首帧并开始融合；晚到的旧冲刺尾帧不会停掉刹车。即使正处在 A→B 融合也可以切 C，不先跳到 B 成品姿态。对高要求动作尽量提前准备资源；没有 Clip 无法承诺同帧播。
- **动作身份与素材身份分开。** 同名 Clip 连播也拿新句柄，是否重播从请求可确定，不能被缓存吞掉。同一事件重发、预播确认或服务器恢复由技能层配对，不由动画模块靠名字猜；动画模块只凭当前动作句柄和模型代次忽略旧完成、旧加载回执、旧后端通知。接入时一个实体表现是一个实例；如需共享外部入口，只做按实体路由，不把状态或图放成全局唯一副本。
- **用逻辑键隔离后端和不同模型。** 技能事件给动作键与原始时间，不给 Animancer 类型或具体插件资源路径。每种模型映射逻辑动作键到本模型片段，后端只消费解析好的片段、起播偏移和融合时长。后端仅接 Animancer Pro，不用 Lite，也不换其他插件；接入以可核实的分享与本项目使用授权为前提，未获授权不导入，细节见 [Animancer 依赖与授权](animation-plugin-research.md)。两类验收缺一不可：可配置融壳时长、连续快速接管（含同片段）。
- **不从动画反写运动。** 当前动作表现只消费已有位移信息，逻辑移动仍走现模块。冲刺开始／刹车动作换了，不等于自动改物理速度、终点或服务器坐标。根位移与动画演出配合，是否按技能事件改变位移，待运动和技能方案一起确认。

## Project3D 已有接缝（下列不是已实现动画）

| 现状 | 用法 |
|---|---|
| `Assets/Game/Runtime/Features/Entities/EntitySession.cs:87,128–149` 请求并获取表现；`EntityView.cs:184–230` 只切已交付主模型，在渲染闸合之前同步通知 `EntityPresentation.Rebind`；`EntityPresentation.cs:180–186` 刷新模型、槽点并迁挂 | 动画播放器可由表现持有，在模型交接时绑定本模型后端；不把动画调度塞到 PrefabView 资源层，也不提前拆旧模型。新模型片段不全时究竟保留哪套姿态，是待定策略，不能替用户拍板。 |
| `Assets/Game/Runtime/Features/Entities/Motion/MovementController.cs:54–86` 有运动状态、路径和速度；`EntityMotion.cs:14–18,30–36,47–70` 明确 ClientPosition 单一写者 | 提供给基础动画的应是观察数据，不改位移。速度阈值、停止延滞等可在有真动画后按样本确认。 |
| 当前 `Assets/Game/Runtime` 未找到角色动画播放器或 AnimatorController 状态驱动，只有 FX 判断媒体可否跳播时读取 Animator（`Features/Views/FxParticlePlayback.cs:34–39`） | 新方案是设计，不宣称已有角色动画或已接技能；使用临时输入先独立验收。Mac 项目版本为 `2022.3.62f3c1`（`ProjectSettings/ProjectVersion.txt`）。 |

## 只需先确认的决策

1. 首版建议只做全身基础＋全身覆盖，先验移动中的急切及连段手感。是否真需要上半身放技能但腿继续跑，不提前加 Avatar Mask 或多覆写栈。
2. 我建议冲刺、急停等高时效片段预备齐；缺件时不硬切、不让旧资源回调抢回动作。具体是跳过本次，还是恢复到当前已过进度，由技能事件／策划的有效窗口明确；暂不写死。
3. 动画动作与根位移的关系待定。当前只做表现，保留既有移动单一写者；若某技能或 NPC 演出确实需要 Root Motion，再明确谁读、谁应用、网络以谁为准。

优先验收：Idle/Move 被技能覆盖后回最新移动状态；冲刺→刹车收到事件当帧进入融合；A→B 未融完直接转 C 时不跳姿态；同 Clip 两次都有新动作身份；旧尾帧／旧模型异步交付不能覆盖新动作。用真实动画记录事件时间、目标动作第一次采样与权重变化；只有实际 GPU/审美验收才能下手感结论。

参考证据与旧设计：[Stars 动画状态机和驱动链](stars-animation-reference.md)。
