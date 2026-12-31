# Stars 动画状态机与动画驱动（固定源码核对）

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Move: 实体移动判定 / 选择普通或战斗动作
    Move --> Idle: 停止移动 / 重算实际基础状态
    Idle --> StandBy: 仅 Idle，头像配置与概率触发
    StandBy --> Idle: 非循环结束 / 回默认后重算
    Idle --> Skill1: 允许的技能动作首帧
    Move --> Skill1: 允许的技能动作首帧
    Skill1 --> Skill2: 下个技能动作请求
    Skill2 --> Skill1: 下个技能动作请求
    Skill1 --> BattleIdle: 尾帧仍匹配当前动作
    Skill2 --> BattleIdle: 尾帧仍匹配当前动作
    BattleIdle --> Move: 基础移动重新评估
    note right of Skill1
      Skill_Common1/2 是逻辑交替标记
      实际 Animancer 状态槽为 Idle 与两个 Common
      受击、死亡、表演等未逐项画在主流程图
    end note
```

```mermaid
flowchart LR
    J["策划动画轨<br/>AnimationJson / Start / End / FadeDuration"]
    S["SkillInfo + TimeLineStageInfos<br/>生成起帧、止帧和阶段内时间"]
    T["SkillStage / SkillStageFrame<br/>到点发出；恢复仅补尚有效的帧"]
    Q["SkillEntity / SkillController<br/>计算起播参数，按活跃阶段仲裁并校验止帧 Key"]
    V["NPCEntityBase / ViewVitalAnim<br/>状态通知、解析 Clip、异步装配"]
    P["VitalState + Animancer<br/>切换、采样、融合与结束回调"]
    J --> S --> T --> Q --> V --> P
    T -. Broken 或技能退出 .-> Q
```

## 核对口径

参考仓库：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`，由本机 Git 对象逐文件读取。Mac Stars 工作树 HEAD 并非此提交，不用工作树行号代替。下文是静态源码和配置核对，未播放工程。为便于定位：`Game/` 代表 `Assets/Scripts/StarGame/Game/`；`View/` 代表 `Game/Entity/View/VitalEnity/`；`Editor/` 代表 `Assets/DevTools/SkillEditor/`。不把仓内 `BattleRefactor` 的试验状态机或 Unity AnimatorController 当作这条实际 Animancer 链。

## 1. 角色状态怎么跑

| 层 | 实际行为和定位 |
|---|---|
| 逻辑状态 | `Game/Entity/RemoteDynamic/NPCEntityBase.cs:482–548,588–619,1289–1319`：移动、站立是逻辑输入，普通／战斗动作按现态转换；死亡可覆盖；`Skill_Common` 的请求在 `Skill_Common1/2` 交替，与中间是否曾回 Idle 无关。 |
| 默认状态与事件 | `View/ViewVitalAnim.cs:56–67,85–121,125–210`：绑定 Prefab 的 `ModelOffset/StateMachines/Idle`、`Common_1`、`Common_2` 三个 `VitalState`，Idle 为默认；实体订阅 `AnimStatePlay`，片段加载完成把下一状态标脏，进入帧时择 `TrySetState/TryResetState`。这是两个通用播放槽，不是为每个技能固化图节点。 |
| 资源映射 | `View/ViewVitalAnim.cs:214–278,301–356,380–386,497–577,763–795`：基础状态按配置找动画名；技能可由 `AnimParam` 接 Avatar 路径或条件动画再异步加载；空片段不切；异步旧回调按时间戳拒绝，但源码注释明确同帧同时间戳会有歧义。 |
| Idle 小动作 | `View/ViewVitalAnim.cs:595–607,634–750` 与 `Assets/Scripts/StarGame/Service/LocalDataManager/WrapData/AvatarData.cs:42–64`：配置有基础动作、待机展示间隔、概率、次数。只有合适的 Idle 才延时尝试 `StandBy`，移动／技能会使条件失效。NPC 对应实现也有这条配置链（`View/ViewVitalGameNPCAnim.cs:553,648,695`）。 |
| 底层 | `View/Base/ViewModel.cs:127–141` 装配 `AnimancerExtend`，`Assets/Scripts/StarFramework/ThdPartExtend/AnimancerExtend.cs:8–22` 继承 AnimancerComponent 并接美术 Wwise 事件，不是另一个状态机。状态的优先级和播放分别可追到 `View/ViewState/VitalState.cs:27–48,207–282`；默认非循环结束回 Idle，再由 `ViewVitalAnim.cs:402–406` 重算；可配置停在末帧。 |

## 2. 技能动画事件的全链

1. **导出与读入。** `Editor/Scripts/SkillEditorUtils.cs:250–279`：把动画轨放入所属阶段，导出相对阶段的起止、长度、ClipIn、倍速、动画名和自定义融合；`Editor/Scripts/Define/AnimatorCustomData.cs:26–42` 的融合字段默认为 100（单位结合 `VitalState.cs:81–87` 为毫秒）。运行时 `Assets/Scripts/StarGame/Service/LocalDataManager/LocalDataManager.cs:5188–5209` 按 `Skill_{ID}` 取配置并缓存；`Game/Skill/SkillInfo.cs:130–166` 把 Normals/Others 分别交给时间轴。
2. **配置变成两帧。** `Game/Skill/TimeLineStageInfos.cs:139–146,220–278,538–546,583–614`：每段动画生成起帧（带持续时间）、止帧（时长 0）。起帧归原配置阶段；止帧按边界分配，超出统一放最后阶段。不能推断所有阶段退出都硬停整个角色动画。
3. **触发和恢复。** 动画窗口跨普通阶段时，`TimeLineStageInfos.cs:280–287,359–425` 在随后关联阶段复制一个只供恢复的起帧；跨循环阶段停止复制，不把恢复副本当正常重播。来自服务器进入或重建阶段的时间从 `SkillStage.cs:600–624,654–670` 交给恢复分支；若客户端已比服务器回执时间推进更远，会直接返回。 `Game/Skill/SkillStage.cs:850–860,938–977,1056–1098`：队列到时执行，正常超时前补剩余阶段帧，退出对已执行帧做清理。`Game/Skill/SkillStageFrame.cs:138–186`：恢复时已到尾的动画窗口不补；窗口仍有效时偏移为 `Duration-(FrameEndTime-recoverTime)`，也就是原窗口内已过毫秒；不是从头播。这里核对的技能链直接传恢复偏移，没有把导出的 ClipIn 加到此公式。
4. **起、止与打断。** `Game/Skill/SkillStageFrame.cs:269–284,380–411`：动画帧的 `Broken` 发同一动画的止请求；正常续阶段不是无条件强停。`Game/Skill/SkillPartial/SkillEntityActionPartial.cs:356–388` 封装片段名／阶段型／恢复时间，并把技能 `RuntimeID` 进 Key；`View/ViewState/AnimParam.cs:76–90,116–144` 可见 Key 包含路径、索引和额外标识。`Game/Skill/SkillController.cs:243–290,318–354` 由活跃阶段、当前类型决定能否播放；只有 Key 仍匹配当前动作的尾帧才能清掉并发 BattleIdle，旧尾帧不能把新动作推回去。技能收尾还有 `Game/Skill/SkillEntity.cs:918–925` 对当前记录补止。
5. **从实体到后端。** `Game/Entity/RemoteDynamic/NPCEntityBase.cs:702,1289–1319` 绑定事件并写逻辑状态；例如 `HeroEntityBase.cs:1061–1068` 把技能动画转成 `ForceSetState`，再由视图异步取得 Clip（路径见 `View/ViewState/AnimParam.cs:188–210`）。`View/ViewState/VitalState.cs:134–158,240–282,295–336` 把毫秒起播转换成标准化时间并交 Animancer；有恢复偏移时这条代码取消融合直接切入。配置融合转换成目标片段比例，常规切换用 `NormalizedSpeed`，要求同片段从头时可用 `NormalizedFromStart`；退出挂有回默认或停末帧逻辑。
6. **别把字段当契约。** `AnimParam.SetFadeInTime` 将非正值变 `-1`，所以导出写 0 不宜直接解释为此链的硬切；恢复偏移另有明确硬切分支。样本还含 FootIK/Loop；在已查技能参数入口并没有读取 FootIK 或使用 `AnimationJson.Loop`，`InitAnimationJson` 明写 loop=false，而播放尾部由实际 clip 的循环属性判断。这不是证实所有 Stars 动画入口都忽略它们。

## 3. 真配置样本与可借鉴点

`Editor/Export/Json/Skill/Skill_100001.json:553–571,1156–1174` 是实际仓内导出，不是构造样例。阶段相对数据：

| 动作 | Start → End | 倍速 | 融合 | ClipIn |
|---|---:|---:|---:|---:|
| Attack01_01 | 0 → 1500 ms | 1.0 | 100 ms | 0 |
| Attack01_02 | 0 → 1333 ms | 1.0 | 100 ms | 0 |

这说明同技能资源可按窗口驱动多个动画动作；不是验证 Stars 存在「冲刺→刹车」配置。对 Project3D 应借鉴的是动作由事件接管、旧止帧不误停新动作、可配置融合并支持恢复，而不是复制两槽命名、时间戳竞争、技能内建 Idle 返回或每次临场才加载动作。
