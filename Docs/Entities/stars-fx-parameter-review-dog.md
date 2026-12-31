# Stars 特效参数独立复审（狗子）

基线 Stars `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`，Mac 上按 Git 对象取证。只审源码与检入样本，不代表 Unity、真机或线上已验证。文件缩写与底稿相同；导出 JSON 位于 `Assets/DevTools/SkillEditor/Export/Json/`。通过指陈述的功能及边界已有依据，并不保证覆盖全部组合。

| 编号 | 判定 | 配置、检入样本与运行时 |
|---|---|---|
| FX-001 | 需补证 | P:296,335–336 区分 Builder/Owner；AUX:1729–1736 按目标实体派发；AOIEntityObject.cs:1259–1275 可用施法者 Avatar 选资源路径，不改派发目标。B10:124–130 的 Builder 是效果目标，不能证明该 Buff 循环 FX 宿主。 |
| FX-002 | 通过 | S:26–32、ED:318、H:41、P:308；Bullet/Bullet_103062.json:294–295 有 Hurt_D；A:1901–1919、ModelOffLineData.cs:31–43 证实名字精确查槽及缺槽回退。 |
| FX-003 | 通过 | S:64–68、H:44、P:312；B10:63–64 是只跟位置，A:1925–1945 有已解析挂点才走复制分支。 |
| FX-004 | 需纠正（单开有配置，不等于支持） | S:70–74、H:45、P:313；Bullet/Bullet_10041.json:45–46 双开，Bullet/Bullet_100051.json:244–245 双关；A:1935–1951 显示只开旋转会警告但仍挂原骨骼，不是独立旋转能力，Skill/Skill_11004.json:655–675 有只开旋转的真实 FX，正好显示配置与角色运行时约束冲突；未用 Unity 验证其目标模型实际挂点。 |
| FX-005 | 通过 | S:101–120、H:48–50；Bullet/Bullet_109042.json:67–69 Y=20；P:320–322 /100，M:438–440 局部坐标。A:1969–1979 的相加仅准入；AUX:1705–1711 场景入口另用世界坐标。 |
| FX-006 | 通过 | S:122–141、H:51–53；同 Bullet:70–72 X=90；P:324–326、A:1985–1986、M:440 证实加基准后写局部欧拉。 |
| FX-007 | 通过 | S:52–56、H:43；Bullet/Bullet_110011.json:412 为真；A:1884–1896 与 SkillUtils.cs:602–608 证实仅采一次宿主到施法者的 Y，父节点旋转时不保证世界朝向。 |
| FX-008 | 需补证 | S:58–62、ED:318、P:315；B1:62 为假；A:2038→M:417→G:125–130,245 确认每帧 LookAt；固定提交导出树 grep 未找到 true，H:41–53 未复制该位。 |
| FX-009 | 通过 | S:88–93、SE:107–113；Origin/NoFollow/Follow 分别见 Bullet/Bullet_102041.json:134、Buff/Buff_10000003.json:69–93（内层 config=1）、B1:67。P:773–847、A:847–862,1703–1709 证实三种补偿算法，不承诺世界尺寸绝对不变。 |
| FX-010 | 通过 | S:143–162；Bullet/Bullet_102041.json:142–144 三轴200；P:364,844–847、G:296–319 证实按百分比乘 Prefab 原始局部尺寸。 |
| FX-011 | 通过 | S:82–86；B10:66=false / B1:66=true；A:2202–2218、G:475–492 证明当前宿主 View 只切粒子 Renderer。P:217,267–286,383–392 显示逻辑初始化不重写该位，复用并不保证默认 true。 |
| FX-012 | 通过 | CF:17–23、ED:310–315；Bullet/Bullet_100051.json:260–266 Start=1500、End=6500、Duration=5000ms；FRAME:198–206 仅开始帧发事件，P:309–310 的组件延迟是另外的值。 |
| FX-013 | 通过 | S:95–99、CF:19；Bullet/Bullet_109042.json:44,77–79 的 Duration=1799 与 FxDuration=1500 分离；B10:68,81 是 loop+0；P:328–332、G:219–242 核实 -1 无限和非无限根粒子回退。 |
| FX-014 | 需补证 | B10:56–85 没有 StartDelay；P:309–311 对 FXJson 固定0、M:379,417 Actor 毫秒转秒，G:213–234 只在非零才改根粒子延迟。运行时有入口，不是已证的策划字段；零不能保证清掉覆盖。 |
| FX-015 | 通过（静态链） | FRAME:142–169,198–206 把恢复时间相关条件与起始帧事件分开，ACTION:442–446 设置进度；M:395–399,455,807–838 过期可跳过，G:282–292,367–377 换秒 Simulate 后播主粒子，计时重置为0。B10:46 的 FxDuration 不是恢复进度；未做网络迟到回放。 |
| FX-016 | 通过 | S:95–99、H:42、P:317,328–332；B10:68=true；M:458、G:251–277 仅写根粒子循环标志；自身循环不等于阶段重播，非零时长仍受倒计时限制。 |
| FX-017 | 通过 | S:76–80、P:316；Bullet/Bullet_2109111.json:300=true；ACTION:422–446 / StageHandle.cs:331–351 按 StageID+EffectName 去重，不按 clip Index；仅在 IsStageLoop 且未开启跟随时生效。 |
| FX-018 | 通过 | CF:23、ED:315、P:311；B10:85 和 Bullet/Bullet_2109111.json:320 为1；M:454、G:326–339,397–399 写 simulationSpeed；G:125–145 的生命周期仍按 deltaTime。Bullet/Bullet_103071.json:114–118,151–157 确认是 Fxs 而非动画，倍速为0.5。 |
| FX-019 | 需纠正（范围） | S:46–50，Passive/Passive_20801.json:51=true。FRAME:287–302 是非 Recover 的 Stop 内先检查标志，不等于所有非 Recover 退出都调用 Stop。FRAME:380–437 实际只有阶段 Default/Broken 走 Stop；阶段 FailedSetMainSkill、Recover 及未处理类型不走。SkillStage.cs:831–836 的 OverMaxStageTime 直接通知外层，不经此处帧退出路径。 |
| FX-020 | 需纠正（实际触发范围） | S:40–44 标签“跟随技能结束”，B10:59=true、Bullet/Bullet_117021.json:347=false。FRAME:304–316 的实际条件是 Broken，且先受 IsChangeCancel 分支短路。不是所有技能结束，也不是只接受整段技能的显式打断：详细映射见下。 |
| FX-021 | 需补证 | S:34–38、P:210–212,333；B10:58=true 与 Passive/Passive_1151.json:74=false。确认有字段和 getter；全仓 C# 命中两处活代码计算：ViewLocal.cs:429–430、ViewObjectNormal.cs:778–779 用 IsAll 或 BuilderID==OwnerID 得到局部 isShow，但两处局部变量均未读取；A:1736 同逻辑已注释。没有证据表明此位实际决定广播、可见性或优先级。 |
| FX-022 | 需纠正（表已找到；区分单位） | ED:329–334、H:17–31 写 clip 的 FxDuration；ED:1568–1590 明确根粒子只是遍历入口，跳过根自身和未开启 Renderer 的子粒子，取最大（延迟+粒子寿命）×1000；FxGenera.cs:48–64 以同一算法另出表；LocalDataManager.cs:5242–5262 加载 FxDetail 表；Bullet/Bullet_109042.json:42–44=1500。独立表 `Assets/DevTools/SkillEditor/Export/Json/FxDetail/FxDetail.json:1975` 和 `Assets/Res/Config/Skill/FxDetail.json:1975` 也有该资源完整小写路径与1500，不能据此视为同一数据源。M:401,458,788–838 查表比较起播毫秒；G:251–277 非 loop 且正值直接赋 Unity startLifetime，无 /1000，这是单位不一致风险，不应作为需求照搬；未验证线上同表和可见效果。 |
| FX-023 | 通过（分类；子分支缺样本） | ED:337–340 按前缀导出、H:34–35；Bullet/Bullet_102051.json:313–317 有 Impulse 正例，导出树未搜到 CameraOffset=true。SkillStage.cs:1153–1177 表明恢复时 impulse 会发送 false，而 offset 直接跳过；普通角色 FX 另走 ActionOnStageTryPlayFx。 |
| FX-024 | 需纠正（非默认数据确实存在） | ClipStarControlAsset.cs:21–29 继承 ControlPlayableAsset；ED:319–325 从 Timeline 导出，ControlChildren 赋值被注释。Bullet/Bullet_2109111.json:284–290 有四个布尔 true、postPlayback=2、RandomSpeed=9599；A/M 运行时主路径没有这些参数，全仓 C# 对 ControlActivation、ControlPlayableDirectors、ControlParticleSystems、ControlTimeControl、ControlChildren、RandomSpeed 的搜索只命中 FXJson 声明及 ED 的赋值/注释，没有证明播放器消费；不能把导出字段当游戏运行时需求。 |

### FX-020：从上游到 Broken 的实际链

- 整个技能：SkillControllerSkillPartial.cs:1449–1489 将 ServerBreak→ServerBreakSkill、ClientQuit→ClientBreakSkill、CommonBreakSkill/Reset→Reset。SkillEntity.cs:1376–1385 交给先前阶段和当前阶段；SkillStage.cs:743–747,783–787,1091–1097 只遍历已执行事件队列，FRAME:467–481 将三种类型全部转换为 Stop(Broken)。
- 正常/失败：SkillEntity.cs:1360–1374 的 ServerDefault 只改状态，不向阶段派发；即便直接到 FRAME:450–465，Default、ServerDefault、FailedSetMainSkill 均不 Stop。阶段 Default 会 Stop(Default)，只满足 FX-019，不满足 FX-020；普通抢主位失败是 FailedSetMainSkill（SkillStage.cs:569–593）。
- 阶段级别也能触发：SkillEntity.cs:638,661,665,673 的服务器阶段打断/补赶阶段，以及 :1618–1622 的跳到指定阶段；SkillStage.cs:579–587 的 SkillBreak 进入但抢位失败跳段；SkillControllerSkillPartial.cs:1491–1495 的未列类型调用 OnBreakStage(Broken)。ACTION:237–283→SkillStage.cs:700–715,732–735,1079–1085→FRAME:402–409→Stop(Broken)。
- UseSkill 抢占当下只 SetBreakActiveTag 等服务器通知（SkillControllerSkillPartial.cs:1469–1478、ACTION:243–254），不直接 Stop。SkillEntityUserInputPartial.cs:103–115 还可由输入轴 KillSkill→ClientBreakSkill 或 KillStage→Broken 进入两条路径。已被出队的 FX 帧不会重新参与上述 Stop（SkillStage.cs:1079–1097）；静态证据支持“请求停止”，不等同任何情况下都立即销毁实例。

未运行 Unity、测试、网络恢复或实际粒子生命周期。未改底稿、源码、Git 提交。

## 续审：先核策划定义，再核实现

### FX-001 播放宿主（纠正：共有三条入口，不能归为一个宿主字段）

- **普通技能 FX 轨**：配置源 `Assets/DevTools/SkillEditor/Config/BaseDataConfig.xml:869–891` 的 SpecEffect 没有宿主选择字段，挂点不是实体 ID。ED:309–318 直接导出轨道配置；真实技能 `Skill/Skill_11004.json:655–678` 的 FX 配置没有目标 Key。FRAME:198–206→SkillStage.cs:1153–1177→ACTION:422–446；SkillControllerSkillPartial.cs:220–239、SkillController.cs:509–523、NPCEntityBase.cs:690–705 将事件送回绑定这个控制器的实体，HeroEntityBase.cs:1077–1098 表明 BuilderID 可选资源 Avatar，但不会把播放事件改派到 Builder。
- **Buff 循环 FX**：B10:27–57 的 LoopEffectInEditors 包含受击特效配置及嵌套 fxJson，无目标 Key；B10:124–130 是另一条回复效果目标。BuffInfo.cs:72–78 转换该列表，SkillBuff.cs:177–191 在首次初始化触发，ServerControlStageEntityBase.cs:234–267 传 BuilderID/OwnerID 后走宿主控制器回调，SkillControllerBuffPartial.cs:112–124 证明回到该控制器而非按非循环效果轴的 Key 路由。
- **在目标播放特效效果轴**：BaseDataConfig.xml:391–395 和生成类 EffectTypePlayEffectAtTarget.cs:20–45 明确策划可配「目标Key」和 HitEffect 列表。InputKey 默认空（BaseDataConfig.xml:169–171）；InputKeyExtensions.cs:19–72 从效果轨的输出 Key 与 Bullet/Buff 复制数据构建列表。EnumDefine.xml:207、SkillEditorDefine.cs:305 证实 EffectType=1002；在固定提交检入 JSON 按数值类型和类名检索没有命中，因此目前只有定义与消费闭环，没有 1002 的真实目标 Key 样本，其他 EffectType 的 CheckKey 不作替代。
- **执行及缺陷**：NPCEntityBase.cs:2914–2940 双执行线检查对方是否已执行，2984–3006 空 Key/空特效列表不播；AUX:326–368 中 Builder/Owner 直接取 effectParam（GameConfig.cs:257–258 的字面值），其他 Key 读黑板，ulong 是单目标，SkillTarsMsg 只取 IsHited 的 TarID。随后 NPCEntityBase.cs:2944–2976→AUX:1729–1736→AOIEntityObject.cs:1259–1275，实际宿主是找到的目标实体，Builder 不替换宿主。**运行时偏差**：内层按 j 遍历，但 :2964 用 fXJsons[i]，会重复用错条目或目标数量大于特效数量时越界；这是与多个目标/多个特效意图的冲突，不是需求。

### FX-002～024 上游定义缺口筛查（只重开有新增证据的项）

此次实际打开了生成配置原表 BaseDataConfig.xml、EnumDefine.xml，以及 Timeline 预览和导出实现。BaseDataConfig.xml:869–907 对读 SpecEffect 与受击 EffectTypeHitEffect，前者是 FX 轨配置，后者也是 Buff 循环的原表类型（:848–856）。附加核实：ED:505–536 将效果轨的 EffectData 深拷贝进阶段 Effects，独立于 Fxs；InputKeyExtensions.cs:74–85 还纳入 Passive 复制数据与内置 Key，SkillEditorGlobal.cs:18–20 包括 Builder、Owner、AllVictims、Victim、InputTarget 等。内置下拉项不都能直接当实体：除 Builder/Owner 外仍由黑板值类型决定。对编辑器导出及资源配置目录的 2342 个 JSON 路径同时筛查，未找到 EffectType=1002、IsFaceToCamera=true 或 IsCamaeraOffset=true；仅代表这次检入基线。

- **FX-002～006、010：槽点和预览不能拿运行时倒推。** EnumDefine.xml:329–349 明列 19 个槽点选项（0–18，Root=根节点、Root_D=脚下，非同一项；还有三类 Mouth 槽）；BaseDataConfig.xml:870,894 默认 Root。ClipStarControlBehaviour.cs:101–108 预览缺槽直接 return，游戏 A:1901–1919 回退到 View 根，是两条路径差异。预览 :114–140 明写位置 /100、欧拉角度数、缩放 /100，只列三种跟随组合，根本没有只跟旋转分支。Skill_11004 的只跟旋转是真实配置，但不能解读成运行时支持；预览以世界坐标加偏移/四元数组合，游戏 M:438–440 以挂点局部坐标应用，不能据此宣称二者画面等价。
- **FX-007：两种转向不要混淆。** BaseDataConfig.xml:874,895 的 FX 面向施法者，与 :40,256 的技能「释放自动转向」是两个字段。SkillController.cs:509–522 的注释解释为何不再给播放参数额外注入逻辑层角度，不能将这段注释理解成取消 FX 自己的 IsFaceToBuilder。
- **FX-008、010、017、019、020、021：普通 FX 轨和受击/循环特效的可配项不能合并。** 原表 BaseDataConfig.xml:869–907 显示只有 SpecEffect 直接定义面相机、三轴缩放、跟随阶段循环、阶段结束、技能结束和全局可见；EffectTypeHitEffect 不暴露这些独立字段，fxJson 隐藏，H:34–54 也不拷贝这些位。B10:27–77 可见外层没有上述字段、内层仍有 SpecEffect 值，不能把里面的 true/false/100 当作 Buff/受击入口有同样设置。FX-020 保留源表 :872 的「跟随技能结束」和 FRAME:304–316 明示与策划沟通后「被打断才取消」的冲突；FX-021 的配置目标确是全局可见（:871），当前计算值未使用，仅是实现缺口。FX-009 原表 EnumDefine.xml:60–64 再次直接确认 0 永不跟随 / 1 创建跟随 / 2 永远跟随，无新增矛盾。
- **FX-012/015：漏了 ClipIn，不能当恢复或发射延迟。** CF:17–23、ED:310–315 在 Start/End/Duration 之外还导出 Timeline 片内偏移 ClipIn×1000。Bullet/Bullet_939021.json:1001–1002,1036–1042 有真实 FX 起点4000ms、时长1000ms、ClipIn=16ms；该值不是“从阶段起点 16ms 起播”，也不是恢复进度。固定版本 C# 检索没有看到游戏 FX 播放消费 ClipIn；FRAME:163–169 的恢复进度是阶段恢复点减帧起点，非恢复为0。
- **FX-022：注释说明为何导出，不说明每条播放路径使用这个值。** H:17–30 的受击 FX 使用 ED:1639–1662 沿第一子链查到的粒子作为遍历根，ED:329–334 普通轨则要求 Prefab 根直接有粒子；两者都调用 ED:1568–1590，排除遍历根自身，算子粒子有效范围。ED:332–334 的注释目的是恢复时避免先加载每个 FX；M:783–785 的 FXJson 重载实际只取 EffectPath，再读 FxDetail，不取此 clip 的 FxDuration。FxDetail 表生成路径用 Prefab 根粒子（FxGenera.cs:48–64）；和本文上一轮确认的 startLifetime 单位风险分开。
- **FX-023/024：编辑器用途与游戏消费分开。** FXJson.cs:20–36 的注释是「摄像机震动」「摄像机偏移效果」「ControlChildren 暂时未导出来」，而 ClipStarControlAsset.cs:21–29 的父类明确是 Timeline 的 ControlPlayableAsset；ClipStarControlBehaviour.cs:88–99 会设置编辑器预览 sourceGameObject。已导出的非默认控制数据不证明能在游戏 FX 播放器配置相同效果。
- **未重开**：FX-011、013、014、016、018 未发现足以推翻上一轮的上游配置证据。FX-014 仍未确认是策划配置项；全量两个数据目录未检出 StartDelay 字段，不能用 ClipIn、资源粒子设置或接口默认值补成某个配置项。
