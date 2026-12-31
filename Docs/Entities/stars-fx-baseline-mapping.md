# 首版 FX 配置：Stars-X 导出到 Project3D 底层输入

基线：Mac 上 `~/Code/WorkSpace/Stars-X` 的实际工作树，Git HEAD `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`；不等同于假定每个工作树文件都在该提交中。不修改 Stars-X 工作树。配置优先看实际运行导出 `Assets/Res/Config/Skill`，对照编辑器导出 `Assets/DevTools/SkillEditor/Export/Json`、`SkillEditorUtils.cs:310–338`、`SpecEffect.cs:26–162`、`FxParam.cs:296–364`。优先级：**源数据显式值 > 已核实的源缺省 > 仅针对新增字段的 Project3D 已确认/构造器默认**。0、false 是显式值，不代表缺省。这次的解析接口只接**阶段 Fxs[] 的一条普通 FX 记录**，不把 Buff/被动或命中效果内嵌的 fxJson 当场景或阶段定时播放请求。

| 源数据 | 首版转换或延后边界 |
| --- | --- |
| EffectName / EffectPath | 保留。真正 Addressables address 由调用方/资源映射提供，不用 Prefab 名猜完整地址，不把同名逐项覆盖。 |
| Start、End | 阶段相对毫秒，是上层触发范围；配置读取保留，不用它冒充绝对游戏时钟、发射延迟或恢复时间。 |
| Duration、ClipIn | 各自毫秒除以 1000；本适配要求阶段 Duration 正值；底层原有 Duration=0 且 loop 不自动到期，不通过配置层改写。ClipIn 缺省 0；明确存在的值保留。旧 Stars-X 游戏普通 FX 没读它，6 条非零导出初次接入应单列视觉行为差异，不能说旧版已经播过。 |
| SpeedMultiplier、IsLoop | 倍速是无量纲，缺省 1；IsLoop 缺省 false；倍速不改变正式时长。显式非法非正倍速报告配置问题，不当缺省吞掉。 |
| HangPoint、IsFollowMove、IsFollowRot | 源默认为 Root / false / false。两个跟随开关独立保存，不把 Stars 旧版对单独旋转的告警照搬。挂载和生命周期分开；缺明确槽时才按既有回根告警，Root 是合法值。 |
| XYZOffset、XYZOffsetTowards | 位置原值是百分之一 Unity 单位，除以 100；角度为度，保留各分量，交现行外层挂点规则合成，不改源配置。 |
| IsFollowOwnerScale、XYZScale | 0 Origin → 不跟体型；1 NoFollow → 首次有效挂载采一次；2 Follow → 持续。XYZScale 缺省各 100，除以 100 得独立倍率。 |
| IsFaceToBuilder、IsFaceToCamera | 源缺省 false / false。旧 FaceBuilder 映射瞬时；相机持续从首帧优先。没有配置的“持续看施放者”不启用；双持续冲突仍由配置工具后续提示。 |
| IsFollowOwnerHide、IsAll | 各自保持 false、true 默认。隐藏来源由业务输入；新增“来源死亡解除跟随隐藏”默认 false。IsAll=false 时缺少新增二级选项按已确认的 Builder 或 Owner；不当做服务器隐私功能，也不宣称 Stars-X 原来按此过滤。 |
| IsFollowLoop、IsChangeCancel、IsSyncBreak | 分别保留源缺省 false、false、true。它们不是粒子循环或资源归属；只保留上游配置，不接技能帧和 Broken 定时决策。 |
| FxDuration 和 FxDetail | 两份资源估算元数据分开保留，不据非零值改粒子寿命或正式时长。真实美术原速下的估时单位尚未定，首版解析先不把源估算强塞给准入字段，沿 FxPlaybackSettings 的未提供估算默认。 |
| 新增字段 | EmissionDelaySeconds=0、RestartWhenSeekUnsupported=false；AOI 会话开关默认开启、不是每条数据里的新字段；场景/UI/屏幕跟随实体生命周期缺省仍未定，不自动补 true/false。其他 Timeline 控制字段、镜头分类继续保留源数据，不冒充已映射为普通粒子参数。 |

定向验收应同时用真实导出片段（至少：Bullet_109042 的 YOffset=20 及 XOffsetTowards=90、Skill_500702 的 ClipIn=216、真实 NoFollow 与 IsAll=false）和人工最小片段（缺省和显式 0/false）。无地图或技能接线也能核验数值与播放请求，不据此标成品素材运行验收。

## 零时长不混用

在锁定工作树的 1,171 份运行导出中，阶段 Fxs[] 共 1,782 个对象：246 个镜头、1,531 条有资源名的普通项（均为正时长）以及 5 个无 EffectName/EffectPath 的占位。单条适配拒绝占位；后续批量调用应隔离坏行，不能让占位中断整段。零时长在 Buff、被动或命中效果的内嵌 fxJson；例如 Bullet_117022.json 行 26 起的 BoY 罩子是非循环 0，运行变体含 Animator、源 Prefab 含 ParticleSystem。Stars GameEffect.cs:219–242 只有取得主粒子后才回落到 duration + startDelay；Project3D 对 0 则仍靠纯粒子自然结束或明确的 Stop，不承诺用 Animator/脚本结束来回收。后续内嵌效果适配必须单列这个边界；这次阶段转换不会猜测估算时长，也不改变底层零时长能力。
