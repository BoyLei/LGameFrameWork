# Stars FX 参数独立复审（新强子）
基线 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。源码通过 Git 对象读取，样本为检入的编辑器导出；仅静态复审，不推断线上或 Unity 实际表现。证据路径缩写同 `stars-fx-parameter-requirements.md`。

| 编号 | 独立复核结论 |
|---|---|
| FX-001 | 宿主由入口决定。AUX:1727–1737 以目标 ID 取控件实体，缺失直接返回；P:335–336 分存施法者和 Owner，不能拿 Buff 回复效果目标替代 FX 宿主证据。 |
| FX-002 | S:26–32 默认 Root、StringEnumConverter；Bullet_103062:268,295 证 Hurt_D。A:1901–1919 按当前离线模型查找，缺模型或点回退 View 根且绕过跟随分支，是现行为。 |
| FX-003 | S:64–68 默认不跟；A:1925–1945 只跟移动使用无转向节点下复制点，双跟才保持真实挂点。B10/B1 配置为 true/false；Bullet_10041:45–46 双 true；Bullet_100051:244–245 双 false。 |
| FX-004 | S:70–74 默认不跟；A:1947–1951 单跟旋转明确不支持，警告后保留真实挂点，实际仍可能随位移，不能列为单跟旋转能力。无此组合样本。 |
| FX-005 | Bullet_109042:68 的 Y=20，P:320–322 各轴 ÷100，即0.2；A:1972 是世界准入位置，M:438–440 才给父点局部偏移，两者不可互代。 |
| FX-006 | Bullet_109042:70 的 X=90，P:324–326 未做比例变换；A:1986 加到基准，M:440 写局部欧拉角，非绝对世界角。 |
| FX-007 | Bullet_110011:412=true；A:1884–1896 一次计算施法者方向，M:440 写局部角，既不持续追随，旋转父点下也不保证世界精准。 |
| FX-008 | P:315→A:2038→M:417→G:245,125–130，每帧 LookAt Camera.main；缺相机未判空是实现风险，不是需求。按检入 JSON 字面未找到 true，B10/B1=false。 |
| FX-009 | P:773–846 Follow 使用当前碰撞盒/参照根 localScale；NoFollow 初始随，之后仅骨骼下用初始碰撞盒反补偿，Origin 不读盒尺寸。Bullet_102041=0、Buff_10000003:61=1（新补）、B10/B1=2。同轴分母为零无保护并非契约。 |
| FX-010 | 默认100→1倍，Bullet_102041=200；P:844–846 将每轴倍率乘入盒尺寸/参照根比例，和宿主体型模式独立。 |
| FX-011 | P:318 技能配置读 IsFollowOwnerHide，A:2202–2218 查自己的 FX 字典而不是查施法者，命名是误导。B10=false、B1=true，不等同暂停或回收。 |
| FX-012 | ED:309–315 导出 Start/End 为阶段相对毫秒，Duration 是 clip 长度；FRAME:198–206 只对开始帧发 Play。暂未确认真实技能阶段非零样本，Bullet clip 不能替代。 |
| FX-013 | G:219–242，0→主粒子 duration+delay，正值也加 delay；无主粒子时不重写这两支；-1 强制无截止。B10/B1 的0且循环为无限，不用外层 Buff Time 推 FX 时长。 |
| FX-014 | P:310 技能 FX 延迟为0；M:417 ActorFx 毫秒÷1000；G:213–217 非零才覆盖主粒子延迟，0不保证清除此前池化的覆盖值。与时间轴 Start 无关。 |
| FX-015 | FRAME:148,198–206 恢复要求 clip 结束晚于恢复点，ACTION:442–446 接收进度，M:395–401,807–838 资源表时间 <= 起播进度拒播（表缺或时长0放行）；M:455 按秒传入，G:367–377 模拟后再播主粒子。不是策划 Start，也没有真实网络恢复样本。 |
| FX-016 | S 默认 false；B10/B1=true，P:328–332 只有 loop 且 Duration=0 转 -1。M:458→G:251–277 写主粒子 loop；有截止的循环仍可能按计时关闭。 |
| FX-017 | S 默认 false，Bullet_2109111:279–300 有 true 导出。ACTION:422–446 去重条件是阶段循环且 false，粒度 StageID+EffectName；不是 clip Index，也不是粒子循环。 |
| FX-018 | ED:315 从 clip.timeScale 导出，P:311 读，G:326–339 对根及已缓存子粒子设倍速；G:125–145 按 deltaTime 计生命周期，不随倍速同比缩短。B10/B1=1，没确认非1的同型 FX 实例。 |
| FX-019 | Passive_20801:35–55 有 true；FRAME:287–302 先跳过 Recover，其余退出时 IsChangeCancel 优先请求停止；不能说每种退出都停，也不能与打断位混淆。 |
| FX-020 | S:40–44 标签与行为冲突；FRAME:304–316 有策划确认注释。ServerBreakSkill、ClientBreakSkill 或 Reset 都汇合到阶段 Broken（FRAME:453–481）；服务器阶段同步打断（SkillEntity:617–674）、跳段（1618–1622）、部分本地打断（SkillControllerSkillPartial:1491–1495）也进入 Broken。Default/ServerDefault 不由此标志发停；Recover 在 FX 分支提前返回；独立 IsChangeCancel 可先发停。停止链见下；B10/B1=true，Bullet_117021:332–347=false。 |
| FX-021 | S:34–38 默认 true；B10/B1=true、Passive_1151:60–83=false。P:106,212,333 声明/赋值；对 Assets/Scripts 的成员引用检索未找到角色路径消费者；不确认网络广播、全局可见策略或优先级过滤。 |
| FX-022 | ED:326–334 从 Prefab 根粒子导出 FxDuration；Bullet_109042 的1500与 clip Duration 1799 是两值；M:788–838 出现另一份 FXDetail 时长，缺路径返回 -1，判断播放时表缺或0放行。另 M:401,458 把值直接交 G:251–277 用作非循环主粒子 startLifetime；这是疑似单位冲突（恢复比较用毫秒而粒子寿命用秒），不要未经原始表确认就当正确规则。 |
| FX-023 | ED:337–340 以命名前缀区分；Bullet_102051:313–317 有 Impulse 正样本，未搜到 CameraOffset=true。SkillStage:1153–1177 进度0才发 impulse(true)/offset；非0 impulse 发 false，offset 不发；角色 FX 走另一支。SkillStage:1224–1233 只有 Impulse 有专用停止事件，Offset 落普通 FX 停止，不宣称所有相机分支都可恢复/撤销。 |
| FX-024 | 新补 Bullet_109042:47–53：ControlActivation、Directors、Particles、TimeControl=true，postPlayback=2、ControlChildren=false、RandomSpeed=2058；不是全部默认。ED:318–325 明确字段来源（RandomSpeed 来自 particleRandomSeed，绝不是倍速；ControlChildren 写入被注释）。Assets/Scripts 静态成员检索未证这些控制项在角色 FX 路径消费，不列为 Project3D 功能需求。 |

### FX-020：打断与关停链
- 段退出：SkillEntity:617–674/1618–1622 → ACTION:261–284 `BreakStage/BreakCurStageToNext` → SkillStage:754–776 `ExitStage/OnExit` → SkillStage:732,1079 的阶段帧通知 → FRAME:380–408（普通阶段结束也调用 Stop，抢位失败不调用）→ FRAME:287–318 按标志判定。整技能退出则 SkillEntity:1379/1384 → SkillStage:783–787,743,1091 → FRAME:453–481，仅打断或 Reset 映射 Broken；这两条线路不能合并解释为“正常技能结束也停止”。
- 普通角色 FX：SkillStage:1224–1233 → ACTION:1458–1467 以 FXJson/RuntimeID/StageIDStr 重建键 → SkillController:535–544（空 EffectName 不发）→ NPCEntityBase:706 → HeroEntityBase:1101–1104 → ViewVitalAnim:102 → A:2176–2179 按该键 CloseFx → A:2125–2148 移除 manager 记录、Reset、删 View 条目和回收复制挂点。Camera Impulse 则收到专用 false 事件。生命周期自然结束另借 A:1957–1962 的 close 回调自删，不靠 IsSyncBreak。
- `IsChangeCancel=true` 仍依赖阶段退出入口有没有调用帧 Stop：对 Default/Broken 可停，Recover 不停，FailedSetMainSkill 没派发。不是“除了 Recover 任何出口都停”。

### FX-022：检入资源表与单位补证
- `Assets/Res/Config/Skill/FxDetail.json` 和 `Assets/DevTools/SkillEditor/Export/Json/FxDetail/FxDetail.json` 在基线是同一 Git blob。两份第1975行均有 `fx_jielz_sz_boss_skill01_wuqi_xiaoshi: 1500`，与 Bullet_109042:42–44 对应；这是真实检入的资源配置，仍不是已上线内容证明。
- ED:1568–1590 并非单取根粒子的 duration：根粒子只作为入口，剔除根自身和无启用 Renderer 的子粒子，取最大子粒子 delay+startLifetime 后乘1000。M:401,458 无除1000地把表值传给 G:251–267 的 `main.startLifetime`，样本路径若命中传 1500；静态上单位不匹配，实际渲染效果未跑 Unity，不把该行为列为需求。

### 未验证和边界
按编号完成 24 项静态复审；未运行 Unity、未读取线上包、未模拟恢复/乱序网络，也不将 Bullet 或 Buff 的配置当真实技能轴覆盖。非零技能轴起点、只跟旋转、持续面向相机正值、非1的 FX 速度、CameraOffset 正值及 IsAll/Timeline 是否有其他消费链仍须单独补验。未改底稿、代码，未提交或推送。

### 续审：FX-001 策划目标入口（独立补证）
- 权威生成源 `Assets/DevTools/SkillEditor/Config/BaseDataConfig.xml:391` 明列「在目标播放特效」类；S 同目录 `EffectTypePlayEffectAtTarget.cs:20–45` 证策划配置的是「目标Key」`InputKey CheckKey`、特效数组和输出Key。 `InputKey.cs:26–31` 证从下拉选输入，Result 默认空；`SkillEditorDefine.cs:305,1460,1551` 证菜单名和枚举 1002。
- `NPCEntityBase.cs:2984–3006` 用 CheckKey.Result，空键/空特效数组时直接失败；AUX:326–368：Builder 取施法者、Owner 取拥有者，其他键查黑板，接受 ulong 单目标或 SkillTarsMsg 的 IsHited 项。随后 NPCEntityBase:2956–2978 按已解析目标派发，AUX:1729–1736 找目标实体并在它身上播放；缺目标实体不播。Builder/Owner 仍随 FxParam 传下去，但不是这一入口的最终挂载实体的固定来源。
- 原实现风险：`NPCEntityBase.cs:2957–2964` 内层遍历 fxJsons 用 j，取元素却用目标索引 i；多目标/多 FX 可能重复、选错或越界。这显然不是配置所表达的行为，不能照抄。未跑 Unity。
- 至此未见检入导出含该类名，亦未命中常见 EffectType=1002 序列化形式；只记为待确认，不把 Buff 内层的 Builder 配置当此类的真实导出。

- **普通技能 FX**：ED:309–340 普通 FX clip 导出 SpecEffect，不含 CheckKey。SkillStage:1153–1177 的非镜头分支 → ACTION:422–446 → SkillControllerSkillPartial:239 → SkillController:509–522 → 每个 NPCEntityBase 自己的 controller 订阅 (696–708)，HeroEntityBase:1077–1098 派发给本实体的 View。Builder Avatar 可参与取资源路径，不会由此把宿主切成 Builder。
- **Buff 循环 FX**：BaseDataConfig.xml:847–856 的 BuffConfig 单列 LoopEffectInEditors；Buff_10:25–62 是真实检入样本，无目标键。Buff 创建记录的 OwnerEntityID 和 BuilderID 不相同于选挂点（SkillBuff:115–120）；PlayerCtrlGroup:1078–1084 将消息交当前受控实体的 controller，SkillControllerBuffPartial:46–62,112–124 注册；SkillBuff:177–189,487 与 ServerControlStageEntityBase:234–267 走该 controller 的实体 View，按 RuntimeID+循环项索引区分实例，不走 CheckKey。SkillBuff:166–175 有明确设计说明：将创建表现推迟到 EnterFrame 避免同类 Buff 替换时旧实例清理覆盖新效果。不能拿任意效果轴内层目标替代 Buff 宿主。
- **真实导出与串型排除**：Buff_10000003:41–61 有 Owner 且含 HitEffect，但是 EffectType=21；底稿及本报告 FX-009 可用它证 NoFollow 参数，却不能用它证明 1002 的配置被生产使用。Buff_10:118–138 是 EffectType=21 的 Builder 和空 HitEffect；检索到 EffectID=1002 只是实例号，不是 EffectType。当前检出范围仍无 1002 普通导出样本。
- **同型漏点筛查**：BaseDataConfig.xml:869–890 复核 SpecEffect 权威生成源：FX-020 标签确实写「跟随技能结束」，并非 C# 后来误写；应采用 FRAME:304–316 中与策划核实的打断限定，同时标清代码把跳段/Reset 算 Broken 的兼容行为。FX-021 确证作者意图「全局可见」且默认 true，但没有据此确定谁看得到。FX-005/006 XML 仅有 Position/Rotation 轴，不宣称世界坐标、百分换算来自该表；FX-006 还应保留 SkillController:509–515 的策划沟通：技能自动转向处理基础朝向，不再额外把逻辑层角度写进 FX；不要把配置旋转偏移解释成独立覆盖角色逻辑朝向。FX-004 的上游确有「跟随旋转」开关，并没宣称与移动可完全独立；保留单旋转分支警告作为现状，不补造产品意图。
- **范围需 Lei 确定**：如果 Project3D 只做普通角色/阶段 FX 参数，本轮证据建议保留入口选择宿主，不把目标Key塞进通用 FX 参数；如果要求完整复刻 Stars 效果轴，另列 1002 目标选择、XML:377–386 的两点特效和 XML:387–390 连线。这些是独立入口，不该默默并进 24 个属性。是否开放单旋转组合、是否在 Project3D 实作 IsAll 的可见策略，也需产品定义，不宜照抄猜测。
