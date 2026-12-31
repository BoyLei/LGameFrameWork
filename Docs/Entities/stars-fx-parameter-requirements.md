# Stars FX 参数需求证据清单

基线：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。这是原版需求证据，不是 Project3D 方案。已读取的是检入的编辑器导出 JSON，不是游戏运行抓取或线上表；样本中存在某值，不等于验证了运行时结果。编号固定，缺证据不删编号，也不把分支缺陷升级为需求。

```mermaid
flowchart LR
  S["策划字段和注释"] --> E["编辑器写 FXJson / Buff 导出"]
  E --> D["读取真实导出值与路径"]
  E --> R["追踪实际调用、单位、分支及副作用"]
  D --> C["逐项核对：意图 / 样本 / 实现"]
  R --> C
  C --> O["只确认有证据的需求；冲突、缺样本、疑似 bug 单列"]
```

### 证据索引

- **S**：`Assets/DevTools/SkillEditor/Scripts/Define/SpecEffect.cs`；**SE**：同目录 `SkillEditorDefine.cs`；**ED**：`Assets/DevTools/SkillEditor/Scripts/SkillEditorUtils.cs`；**CF**：同插件 `Scripts/JsonExport/CommonClipJson.cs`；**H**：同插件 `Scripts/Extensions/EffectTypeHitEffectExtensions.cs`。
- **P**：`Assets/Scripts/StarGame/Game/Skill/Base/FxParam.cs`；**A**：`Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs`；**M**：`Assets/Scripts/StarGame/Service/LocalFxManager/LocalFxManager.cs`；**G**：同目录 `Base/GameEffect.cs`。
- **B10**：`Assets/DevTools/SkillEditor/Export/Json/Buff/Buff_10.json`；**B1**：同目录 `Buff_10000001.json`。两者都是正式检入的导出记录，样本是两个 Buff 的 `LoopEffectInEditors[].fxJson`，不假定覆盖所有技能轴配置。外层 Buff `Time` 与内层 FX `Duration` 是两个字段。
- **AUX**：`Assets/Scripts/StarGame/Game/Skill/EffectUtils.cs`；**FRAME**：同目录 `SkillStageFrame.cs`；**ACTION**：同目录 `SkillPartial/SkillEntityActionPartial.cs`。

## A 批：宿主、空间、缩放与显隐

| 编号 / 中文功能点 | 配置、默认、单位 | 原意和导出证据 | 运行时实现证据 | 检入导出值 | 差异、置信 |
|---|---|---|---|---|---|
| FX-001 播放宿主 | 调用侧实体 / 目标 ID；技能参数 BuilderID、OwnerID；不是 SpecEffect 的挂点值 | P:296,335–336 区分两种角色；AUX:1727–1737 标明目标身上播放 | AUX:1729–1737 明确按目标找实体；`Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/Base/AOIEntityObject.cs:1259–1275` 可用施法者 Avatar 选资源路径而仍由目标派发 | B10:124–130 的内层效果目标是 Builder，但它是回复效果的目标，**不能证明这个 Buff 循环 FX 的独立宿主选择** | 宿主由调用入口决定：源码高；专门的“特效宿主”配置样本未核，不把技能效果目标混入 |
| FX-002 绑定槽点 | HangPoint=Root；枚举序列化为名称 | S:26–32；ED:318 拷配置；H:41 传播；P:308 读 | A:1901–1919 从当前模型按名取 Transform；`Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs:31–43` 字典精确查询 | B10:29–35,56–67；B1:30–35,57–67 都为 Root | 槽点支持已证；未找到的 View 根回退是当前实现，且跳过跟随分支，不当作需求；非 Root 样本待补 |
| FX-003 跟位置 | IsFollowMove=false；bool | S:64–68；H:44；P:312 | A:1925–1945：仅跟位置时复制点挂未随模型转向的 View 根子节点；与旋转都开则用骨骼 | B10:32–33,63–64、B1:32–33,63–64 均 true/false | 真实配置确认“只跟位置”；是否落入复制分支还取决于模型能否解析该 Root 槽点 |
| FX-004 跟旋转 | IsFollowRot=false；bool | S:70–74；H:45；P:313 | A:1925–1951 根据组合选父节点；只开旋转则警告但保留真实挂点，空间上没有做到仅旋转 | B10:63–64、B1:63–64 都是 false；只开旋转已有真实配置，见双审合议 | 不把“只开旋转反而也跟位移”列为需求；配置意图/分支高，正样本缺 |
| FX-005 位置偏移 | X/Y/ZOffset=0，整数；除以100成为 Unity 位置单位 | S:101–120；H:48–50；P:320–322 | A:1969–1979 将相加结果用于准入，M:438–440 将偏移写局部位置；独立场景入口 AUX:1705–1706 使用世界相加 | B10:69–71、B1:69–71 皆为零 | 单位及两种坐标口径已证；尚无非零样本；不把准入坐标当生成坐标 |
| FX-006 朝向偏移 | X/Y/ZOffsetTowards=0，欧拉角度数 | S:122–141；H:51–53；P:324–326 | A:1884–1896,1985–1986 把配置偏移加到基准朝向；M:438–440 写局部 Euler；AUX:1705–1711 为独立世界入口 | B10:72–74、B1:72–74 都是零 | 功能及单位已证，正样本缺；局部角不应被解释成绝对世界角 |
| FX-007 初始朝向施法者 | IsFaceToBuilder=false；bool | S:52–56；H:43；P:314 | A:1884–1896；`Assets/Scripts/StarGame/Game/Skill/Utils/SkillUtils.cs:602–608` 计算宿主到施法者的 Y 朝向；M:438–440 交付时写局部角 | B10:61、B1:61 都 false | 是一次采样，不是持续跟踪；旋转父节点下不保证精准世界朝向；true 样本待核 |
| FX-008 持续面向相机 | IsFaceToCamera=false；bool | S:58–62；P:315；ED:318；H:41–53 未单独拷贝该项 | A:2038、M:417、G:125–130,245 把标志传到每帧 LookAt | B10:62、B1:62 都 false | 正样本待核；它不是相机震动，并可覆盖由挂点派生的朝向 |
| FX-009 跟体型缩放 | IsFollowOwnerScale 默认 Origin=0；NoFollow=1、Follow=2 | S:88–93；SE:107–113 注释分别为不跟、初始跟、持续跟；P:338–353 映射 | A:847–862,1703–1709，P:773–847：Follow 按碰撞盒和参照根重算；NoFollow 初始化跟，随后按是否在骨骼下补偿；Origin 以1代替碰撞盒 | B10:67、B1:67 都为2 | 已有真实 Follow；Origin、NoFollow 待找独立样本；不把缩放补偿算法等同于世界缩放绝对不变 |
| FX-010 每轴缩放倍率 | X/Y/ZScale=100 表示1倍，按百分数转换 | S:143–162；P:338–364 | P:844–847 把配置倍率乘入计算；G:296–319 乘 Prefab 原始尺寸 | B10:75–77、B1:75–77 都100 | 已确认默认倍率；非100配置样本待找 |
| FX-011 随宿主显隐 | IsFollowOwnerHide=false（SpecEffect）；逻辑输入的 FxParam 字段初值 true 且 Reset/InitWithLogic 不写该位 | S:82–86；H:46；P:215–218,267–286,318,383–392 | A:2202–2218,2325–2332 按当前 View 的记录检查，G:475–492 切粒子渲染；接口虽名 IsFollowBuilderHide，却不是查施法者 | B10:66=false；B1:66=true | 真/假均已证；不把接口名误写为跟施法者，也不把隐藏等同暂停或销毁 |

## B 批：时间、循环和可见范围

| 编号 / 中文功能点 | 配置、默认、单位 | 原意和导出证据 | 运行时实现证据 | 检入导出值 | 差异、置信 |
|---|---|---|---|---|---|
| FX-012 时间轴起播 | FXJson.Start/End/Duration；轨道按毫秒导出，起播位置与实例内延迟不同 | CF:15–23；ED:约300–318；FRAME:142–158,198–206 | FRAME:198–206 仅起始帧发 Play，P:309,310 将 Duration 除1000而技能输入延迟置0 | B10:79–85、B1:79–85 循环 Buff FX 起点0；不是非零技能轴样本 | 功能有静态证据；精确导出赋值行与真实非零技能轴尚需补确认，不能称完成三证 |
| FX-013 播放时长 | Duration ms→秒；0 的非循环场景回落根粒子时长+延迟；loop 且0→内部 -1（无限） | S:95–99；CF:17–19；P:309,328–332；G:219–242 注释解释计时 | M:417 传入；G:125–145,219–242,282–287 用 elapsed 比目标时长。无根粒子在非 -1 分支并不正常重写时长 | B10:25,68,81；B1:68,81 都展示 Duration=0 且 loop=true；B10 外层 Buff Time=10000 与 FX 时长不同 | 已证至少这一种配置；计时边缘、无根粒子复用属实现缺口，不当需求 |
| FX-014 发射延迟 | GameEffect 接口 startDelay 默认0秒；ActorFx 的 M 入参按毫秒；技能 FxParam 初始化写0 | P:269–275,309–310；M:375–386,417；G:213–217 注释 500ms 转秒 | 非零才覆盖根粒子 startDelay；0 不写并非保证清掉上一次覆盖。延迟计入播放时长；见 G:213–242,427–435 | B10 与 B1 的 FXJson:56–85 无 StartDelay；不能用 Start 字段代替 | 有运行时能力，未证为技能轴可配字段；池中的延迟残留单列风险 |
| FX-015 起播进度 / 恢复 | FX 起播进度由事件计算，ms→秒；不是固定的 FX 配置开关 | FRAME:142–158,198–206，ACTION:442–446；M:807–838 的时间比较 | M:395–399,455 过时可拒绝，否则 Play(ms/1000)；G:282–292,367–377 通过 Simulate 后播主粒子 | B10:46、B1:46 的 FxDuration=0 是资源导出时长，不是恢复进度样本 | 功能已证，实际网络迟到和包内时长查表未核。不把 startTime 误标为策划 Start |
| FX-016 特效自身循环 | IsLoop=false；bool | S:95–99、H:42、P:317,328–332 | M:458、G:251–277 设置根粒子的 loop；是否一直显示仍取决于时长，Duration=0 且 loop 才转无限 | B10:68、B1:68 为true | 正样本已证；不是技能段循环 |
| FX-017 技能段循环时重播 | IsFollowLoop=false；bool | S:76–80，P:316 | ACTION:422–446 判断阶段是否循环且该位 false，用 StageID+EffectName 去重；另见 `Assets/Scripts/StarGame/Game/Skill/StageHandle.cs:331–351` | B10:65、B1:65 为false，但都是 Buff 环绕样本，不能证明技能段采样打开此项 | 意图与 guard 已证，true 技能轴样本缺；限制粒度是 StageID+名字，不是 index |
| FX-018 倍速 | SpeedMultiplier=1；无量纲倍数 | CF:22–23；P:311；ED 的精确赋值行待补 | M:454、G:326–339,397–399 写粒子 simulationSpeed；G:125–145 逻辑计时仍用 deltaTime，不能说时长同步按倍速缩短 | B10:85、B1:85 是1；`Buff_100001.json:168–172` 的 1.5 在其他 clip，**不算 FX 的非1样本** | 功能已证，FX 非1样本待核 |
| FX-019 阶段结束联动 | IsChangeCancel=false | S:46–50；FRAME:287–302 | 阶段 Default/Broken 到帧 Stop 才读标志；Recover 不发；并非每次阶段结束都停 | B10:60、B1:60 都false | 代码高、真实 true 样本缺；Recover 例外单列 |
| FX-020 技能打断联动 | IsSyncBreak=true | S:40–44 标签写“跟随技能结束”，FRAME:304–316 注释说“被打断时取消” | FRAME:314–316 要求退出类型 Broken；不能推为默认正常结束都停 | B10:59、B1:59 都true | 字段和注释冲突已经证实；需求写“收到归一化为 Broken 的退出时请求取消”，含阶段打断和 Reset，非正常结束；同枚举承载段/技能打断是实现限制 |
| FX-021 可见范围 IsAll | IsAll=true；bool | S:34–38 “全局可见”，P:333 读入 | 在已读 A/M 角色 FX 主路径没核到此位决定谁可见；这里存在全局优先级过滤，但不能等同此位 | B10:58、B1:58 为true | 只有字段+样本，不确认语义，也不凭注释声称广播/网络过滤 |
| FX-022 资源时长/粒子寿命 | FXJson.FxDuration，来自根粒子实际时长导出；实际播放逻辑还查 FXDetail | ED:332–338、H:17–31；M:788–838 | M:401,458 设置 loop 和粒子寿命；G:251–277 缺有效值使用组件默认最大寿命；这不等同 Timeline Duration 或粒子 Update 倒计时 | B10:44–46、B1:44–46 FxDuration=0；已核检入 FXDetail（见双审合议），未核线上条目 | 不将两个数据源当同表，不以字段0推断粒子瞬停；真实 FXDetail 待核 |
| FX-023 镜头特效分类 | IsCameraImpulse / IsCamaeraOffset 由 Prefab 名 `Impulse_` / `CameraOffset_` 前缀生成 | ED:337–340、H:34–35 | `Assets/Scripts/StarGame/Game/Skill/SkillStage.cs:1153–1177` 走相机事件分支而非角色 FX；部分恢复起播不触发同样事件 | B10:47–48、B1:47–48 都false；没有正样本 | 与 FX-008 独立；有明确执行分支，缺真实例 |
| FX-024 Timeline 控制字段 | ControlActivation、postPlayback、ControlPlayableDirectors、ControlParticleSystems、ControlTimeControl、ControlChildren、RandomSpeed | FXJson 导出字段；已核非默认导出，运行时消费仍未证 | 已读 A/M 的游戏播放调用无这些参数；未完成全仓消费点确认 | B10:49–55、B1:49–55 为 false/0 | 分类为“导出存在、需求未证”，不机械列成运行时需求 |

### 双人逐项验收

每一项应分别核对意图、样本行、实际行为，并独立记录结论；“待审”不是通过。

| 编号 | 强子 | 狗子 |
|---|---|---|
| FX-001 | 待补证 | 待补 FX 自身宿主样本 |
| FX-002 | 通过（静态） | 通过（静态） |
| FX-003 | 通过（静态） | 通过（静态） |
| FX-004 | 需纠正（见合议） | 不支持；早期未寻到样本 |
| FX-005 | 通过（静态） | 通过（静态） |
| FX-006 | 通过（静态） | 通过（静态） |
| FX-007 | 通过（静态） | 通过（静态） |
| FX-008 | 待补证 | 待补 true 样本 |
| FX-009 | 通过（静态） | 通过（静态） |
| FX-010 | 通过（静态） | 通过（静态） |
| FX-011 | 通过（静态） | 通过（静态） |
| FX-012 | 通过（静态） | 导出规则核实；早期缺非零技能轴 |
| FX-013 | 通过（静态） | 通过（静态） |
| FX-014 | 待补证 | 未证为策划字段 |
| FX-015 | 通过（静态） | 静态链核实；未跑网络恢复 |
| FX-016 | 通过（静态） | 通过（静态） |
| FX-017 | 通过（静态） | 通过（静态） |
| FX-018 | 通过（静态） | 倍速路径核实；早期缺非1样本 |
| FX-019 | 需纠正（见合议） | 须限定为实际进入帧 Stop |
| FX-020 | 需纠正（见合议） | 核实 Broken 与停止链 |
| FX-021 | 待补证 | 待证有效消费者 |
| FX-022 | 需纠正（见合议） | 核实检入表及单位差异 |
| FX-023 | 分类通过；缺 CameraOffset 正样本 | 分类核实；缺 CameraOffset 正样本 |
| FX-024 | 需纠正（见合议） | 核实非默认导出；运行未证 |

### 缺失边界

固定 GitHub commit 上已读取上述 Buff 样本；Mac 断开前确认存在 `Assets/DevTools/SkillEditor/Export/Json` 导出树。尚未完整取样非零技能轴 FX、正值相机分支、FXDetail/Prefab 的实际粒子配置，早期取样边界，新增证据见末尾合议，仍不宣称线上包已核。未运行 Unity 或测试。

### 补证批：非默认导出值（按原编号覆盖此前待找状态）

以下路径以 `Assets/DevTools/SkillEditor/Export/Json/` 为根。它们证实导出值，不证明每个 Bullet/Passive 的最终显示入口都与 ViewAOI 相同。

| 编号 | 新证据 |
|---|---|
| FX-002 | `Bullet/Bullet_103062.json:282–295`：`Fx_WD_Shi_skill03_hit` 的槽点是 Hurt_D；没有据此声称任意模型都能找到该槽。 |
| FX-003 / FX-004 | `Bullet/Bullet_10041.json:26–49` 跟位置和旋转都 true；`Bullet/Bullet_100051.json:225–248` 两者都 false。仅跟旋转已有真实配置，见双审合议。 |
| FX-005 / FX-006 | `Bullet/Bullet_109042.json:42–75`：YOffset=20（0.2 Unity 单位）、XOffsetTowards=90（90°）。 |
| FX-007 | `Bullet/Bullet_110011.json:395–412`：`Fx_JieLZ_ZZ_Boss_Attack_01_hit01` 的 IsFaceToBuilder=true。 |
| FX-009 / FX-010 | `Bullet/Bullet_102041.json:111–144`：Origin(0)，三轴各200（2倍）；之前 Buff 样本仍是 Follow(2)。NoFollow(1) 已补，见双审合议。 |
| FX-012 / FX-013 | `Bullet/Bullet_100051.json:225–266` 的 FX clip Duration=5000ms；`Bullet/Bullet_109042.json:42–79` 的 Duration=1799ms、FxDuration=1500ms，两个字段可不同。ED:310–318 明确 Start/End 是 clip 秒数×1000减阶段起点，Duration 是 clip 长度×1000；Start 是相对于阶段的时间。 |
| FX-017 | `Bullet/Bullet_2109111.json:279–300`：IsFollowLoop=true。 |
| FX-018 / FX-024 | ED:316–326 确认 SpeedMultiplier=clip.timeScale，Timeline 控制字段从 ClipStarControlAsset 导出，ControlChildren 赋值则被注释。FX 非1倍速已补，见双审合议。 |
| FX-019 | `Passive/Passive_20801.json:35–55`：IsChangeCancel=true。 |
| FX-020 | `Bullet/Bullet_117021.json:332–347`：IsSyncBreak=false，Buff 样本为true。 |
| FX-021 | `Passive/Passive_1151.json:60–83`：IsAll=false；真/假已证，实际网络可见语义仍未核。 |
| FX-022 | `Bullet/Bullet_109042.json:42–44`：导出 FxDuration=1500；另见 FX-012 的对照，依旧没有拿导出字段冒充 FXDetail 表。 |
| FX-023 | `Bullet/Bullet_102051.json:313–317`：`Impulse_skill_11005` 的 IsCameraImpulse=true；CameraOffset 的真实正样本仍缺。 |

### 双审合议：冲突、修订证据与缺口

两份独立意见见同目录 stars-fx-parameter-review-dog.md、stars-fx-parameter-review-qiangzi.md。通过指静态证据，非线上或 Unity 验证；已有正例优先于早期“未找到”。

- **FX-004**：实际内层 `Assets/DevTools/SkillEditor/Export/Json/Skill/Skill_11004.json:655–675`，Fx_JieLZ_ZZ_Boss_Skill01_03 的 config.HangPoint=Root（668）、IsFollowMove=false（674）、IsFollowRot=true（675）。真实配置不等于支持：有点时 A:1947–1951 告警且保留真实骨骼挂点，仍随其移动；没点会回退 View 根 (A:1915–1919)。未验目标模型实际挂点。
- **FX-009 / 012 / 018**：同导出根 `Buff/Buff_10000003.json:69–93` 的内层 fxJson.config.IsFollowOwnerScale=1 已证 NoFollow；`Skill/Skill_11004.json:690–692` 是真实技能轴 Start=1100、Duration=933ms；`Bullet/Bullet_103071.json:114–118,151–157` 的 Fxs 条目 SpeedMultiplier=0.5，并非动画数据。生命周期仍按 deltaTime。
- **FX-019**：FRAME:380–437 阶段仅 Default/Broken 到 Stop；Recover、FailedSetMainSkill 和未处理类型不走。SkillStage.cs:831–836 的 OverMaxStageTime 直接通知外层，不经帧退出。到达 Stop 后才依次查 Recover 和 IsChangeCancel（FRAME:287–302）；整技能也可能经下条映射进入同一 Stop。
- **FX-020**：直接条件是 FRAME:314–317 的 IsSyncBreak && Broken，IsChangeCancel 可先发停止。服务器阶段打断、跳段或部分本地打断可直接发 Broken；整技能 ServerBreakSkill / ClientBreakSkill / Reset 由 FRAME:467–481 统一转为 Broken。ServerBreak、ClientQuit、CommonBreakSkill/Reset 映射到上述整技能原因；UseSkill 抢占当下只设活跃位打断标记，等待服务端，不直接停止。正常阶段 Default 只可能由 FX-019 停；整技能 Default/ServerDefault 不由此位停（ServerDefault 提前返回），Recover 不派发。见 `Assets/Scripts/StarGame/Game/Skill/SkillEntity.cs:638–673,1360–1385,1618–1622`、同目录 `SkillPartial/SkillControllerSkillPartial.cs:1449–1495`、`SkillStage.cs:1079–1097,1556–1563`。只遍历已执行且仍在队列的帧；是请求停止，不保证立即销毁实例。
- **FX-021**：字段与真/假导出已证；ViewLocal.cs:429–430、ViewObjectNormal.cs:778–779 计算的 isShow 未被读取，A:1736 是注释。没有证实可见范围、网络广播或优先级消费者。
- **FX-022**：`Assets/Res/Config/Skill/FxDetail.json:1975` 与 `Assets/DevTools/SkillEditor/Export/Json/FxDetail/FxDetail.json:1975` 是同一 Git blob，检入值均为该资源路径对应 1500；不能把 Bullet_109042:44 的 clip 值与资源表当成同一数据源。ED:1568–1590 以根为入口，排除根自身和未启用 Renderer 的子粒子，取最大 delay+startLifetime 后×1000。M:788–838 用表值和起播进度按毫秒比较；M:401,458→G:251–267 却把正值直接赋给秒制 startLifetime，未 /1000。记录为静态单位差异，不列为需求，未核线上表及渲染。
- **FX-023 / 024**：有 Impulse 正例，CameraOffset=true 仍没有正例，且非零进度不发 Offset、未证有专用停止路径（SkillStage.cs:1153–1177,1224–1233）。导出根下 `Bullet/Bullet_109042.json:47–53` 四项控制为 true，postPlayback=2、RandomSpeed=2058；`Bullet/Bullet_2109111.json:284–290` RandomSpeed=9599。ED:318–325 显示 RandomSpeed 是粒子 seed，不是倍速，ControlChildren 的赋值被注释。只有非默认导出证据，游戏消费未证。

**剩余缺口：** FX-001 缺能证明 FX 自身宿主选择的配置，不能拿回复目标替代；FX-008 缺 IsFaceToCamera=true；FX-014 缺策划端非零发射延迟字段和数据；FX-015 缺实际网络恢复；FX-021/024 缺有效游戏消费链；FX-023 缺 CameraOffset=true。未新增编号，未运行测试。

### Project3D 已确认需求：FX-003 / FX-004

- **FX-003 跟随位置**与**FX-004 跟随旋转**是两个独立功能点，由各自的开关控制。开启旋转本身不告警。
- **FX-003 仅跟位置：** 仅在 `FollowPosition=true` 且 `FollowRotation=false` 时，初始位置取配置槽点的位置，之后只随角色根平移，不持续追踪动画槽点的位置，也不继承槽点旋转。此条不规定具体节点实现，不改变其他组合。
- **FX-004 仅跟旋转：** `FollowPosition=false`、`FollowRotation=true` 是合法组合，后续须正常实现。外层挂点留在生成点，只更新所选来源的朝向；不为该组合做配置表 lint 或运行时告警。FX-002 的缺槽告警不变。
- **应用例（狗子）：** 玩家在 A 点布置炮台，走到 B 点后，预警扇形仍留在 A，只随玩家瞄准方向转。这是一个朝向来源示例，不代表所有 FX 都跟角色整体朝向。
- **挂载节点：** 槽位副本作为外层挂点承接挂载姿态与偏移。特效 Prefab 根作为其子节点，保留资产自带的局部位置、旋转和缩放；不写真实槽点、不强制归零。
- 此节为 Project3D 已确认需求；上面的 Stars 行为与源码证据保留，不作为 Project3D 的隐式回退规则。

### Project3D 暂定设计注记：FX-020

> **暂定沿用 Stars 现行为。需求仍待沟通，不视为最终契约。** 启用 `IsSyncBreak` 时，凡实际归为 `Broken` 的退出都请求停止 FX，包括被映射到它的阶段打断、整技能打断、Reset 或部分跳段；并非把所有 Reset、跳段一律归为 `Broken`。正常退出、Recover 和其他未归为 `Broken` 的分支不因此开关停止。`IsChangeCancel` 是独立的阶段结束规则。
>
> Stars 策划注释表达的是「技能被打断才取消」，实际代码让阶段和整技能打断共用 `Broken`。Project3D 尚未接入技能 FX 退出入口。以后实现时，在真正的退出原因归一化或 `IsSyncBreak` 判定处留下简短代码注释，说明为什么暂沿用 `Broken`、覆盖哪些分支、哪些范围仍待确认。

### Project3D 已确认需求：FX-001

- 不限制播放请求由哪个系统发起。技能、Buff、场景或其他业务均可请求播放；挂载播放接收明确的宿主，世界播放接收明确的点位，不从请求发起者自动推导。
- 配置入口支持 `Builder`、`Owner` 或黑板目标三种宿主来源。上游按当前入口和配置解析，播放层接收解析后的宿主；这不要求宿主自行发事件，也不等于 `FxPlayer` 必须接收施法者、Owner 或黑板等业务字段。
- 停止责任、生命周期归属和具体接口签名另议。
- Stars 参考：`Assets/DevTools/SkillEditor/Scripts/Define/EffectTypePlayEffectAtTarget.cs:20–38` 定义「目标Key」。`Assets/Scripts/StarGame/Game/Skill/EffectUtils.cs:326–368,1729–1737` 解析 Builder/Owner/黑板目标并分发；`Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/NPCEntityBase.cs:2957–3006` 从该效果配置读取目标 Key。固定基线尚未找到此效果入口的真实导出正例；Buff 循环 FX 不用回复效果的 Builder 设置来证明宿主。此处三种来源是 Project3D 已确认需求。

### Project3D 已确认需求：FX-002

- 策划可配置任意约定好的槽点。明确配置且当前宿主能解析时，正常绑定到该槽点。
- 未填槽点时，默认选择宿主根节点。这是正常配置，不视为缺失，也不告警。
- 只有明确选了槽点、当前宿主却无法解析时，才回退并记录警告。位置和朝向均直挂槽位的 FX 回当前模型根，继续继承模型旋转；仅跟平移的 FX 留在稳定角色平移根，不继承模型旋转。缺槽回退是最终补救，不等同于未填槽点而正常选择根。
- **导入阶段预检：** 模型 Prefab 导入时使用已有的 BindDummy 工具扫描、绑定模型槽点。若找不到该 Prefab 按其约定应有的槽点，导入阶段就告警，便于美术或策划纠正。不要求每个模型都有所有槽名；各模型应有槽点的清单从何处取得，待设计。
- **运行时是最后一道防线：** 保留上面的缺槽回退和告警；未指定槽点仍正常走根，不告警。这里只记录导入绑定和预检需求，不代表现有 BindDummy 已接入导入流程或具备完整校验。
- 保留上文 Stars 的源码与配置证据；本节只记录 Project3D 已确认规则。


### Project3D 已确认需求：FX-005

- 挂载 FX 的位置偏移按选定挂点的局部坐标计算，作用于外层挂点。美术 FX Prefab 根自带的局部位置、旋转、缩放保持原样。
- 此条不适用于独立世界点位播放，不同时规定偏移单位或缩放规则。


### Project3D 已确认需求：FX-006

- 挂载 FX 的旋转偏移绕所选挂点的局部轴叠加，作用于外层挂点，保留美术 FX Prefab 根的局部旋转，不改变位置或旋转跟随状态。
- 本条不采用或规定 Stars 的欧拉分量相加、欧拉顺序、数值单位，也不适用于独立世界点位播放。


### Project3D 已确认需求：FX-007

- 启用面向施法者后，配置可选**瞬时**或**持续**。瞬时是取一次朝向，不是瞬发或播放时长为零；持续是播放期间根据施法者当前位置更新指向，不把 FX 的锚点移到施法者身上。
- 场景备注（阿飞）：火球从正面命中，目标胸口火花朝来向溅开；施法者随后闪到目标背后，已经溅开的火花不被带转。持续吸魂时，施法者绕到侧面，目标身上的漩涡口跟着转向施法者，但漩涡仍留在目标身上。
- 当前只确认两种方式可配置；默认模式、施法者丢失、与槽点跟随或面向相机的优先级待议。Stars 参考路径仅取一次初始朝向，原有源码结论不变。


### Project3D 已确认需求：FX-008

- 首版支持面向摄像机，作为独立配置，不并入 FX-007 的面向施法者「瞬时／持续」选项，也不由 FX-007 隐式禁用。
- 独立开关默认关闭（false）；只有策划显式配置为 true 时，特效才持续面向摄像机。与持续面向施法者同时开启属于配置冲突；其他组合见下方朝向补充。Stars 配置默认关闭的参考现状保持不变。

### Project3D 已确认需求：FX-009｜体型跟随：确认结果与场景备注

首版保留三种体型跟随模式：

- **不跟体型**：保持独立于角色体型的尺寸设置。例：固定尺寸的地面标记。
- **仅生成时跟随**：在 FX 第一次完成有效挂载时采样一次角色体型倍率，实例之后保留这次的体型倍率。发起请求、异步资源刚交付或挂在隐藏暂存根，都不算完成有效挂载；若挂载已经有效，隐身只控制显示，不推迟采样；观众在 Play 拒绝时不创建播放。换模或回到 AOI 不重新采样。例：怪物以 2 倍体型跺脚，已生成的冲击波在怪物恢复 1 倍后不缩回，仍照常扩散；踩出的巨型脚印也不会跟着缩小。
- **持续跟随**：角色体型变化时同步更新倍率。例：始终包住角色的护盾，在角色巨化或恢复时随体型变化。

备注：锁定的是体型倍率，不是冻结 FX Prefab 的缩放或扩散动画。本条只确定表现语义和应用场景，不决定取倍率的具体 Transform 或缩放合成算法。

### Project3D 已确认需求：FX-010｜逐轴缩放

首版保留 X、Y、Z 独立倍率，与 FX-009 的宿主体型跟随模式独立。三轴填相同值可做等比缩放；可只放大地面冲击波的水平尺寸，不拉高火焰。此次只确认逐轴能力，不额外确定配置默认值、单位或缩放合成算法。

### Project3D 已确认需求：FX-011｜跟随宿主显隐

首版保留独立跟随显隐开关，默认关闭。开启后跟随明确绑定的显隐来源，不由挂载对象或释放者身份自动推断；挂身 FX 与留在场景中的世界 FX 都可绑定玩家显隐。来源的隐身状态变化只改渲染，不停播、不重播、不释放。AOI、观众权限与状态显隐分别判断。死亡二级开关、复活及来源真正移除的规则见 [FxPlayer 现行设计](fx-player-design.md)。

### Project3D 已确认需求：FX-012｜时间轴边界

哪一帧发起特效由上层技能系统/时间轴调度；本轮只讨论 FxPlayer 收到请求后的播放行为，不定技能效果帧实现。

### Project3D 已确认需求：FX-013｜循环特效未配时长

循环特效未配置播放时长时，不自行到期，由业务主动停止或由所属生命周期清理。例：持续护盾的视觉实例随护盾移除而停止，不强制策划填上限。此次确认仅针对循环且未配置时长。

### Project3D 已确认需求：FX-014｜发射延迟

首版为策划提供独立的发射延迟字段，默认 0。它影响特效开始后粒子何时发射，不挪动技能时间轴的触发帧，不代表播放时长、ClipIn 或恢复起播进度。例如外壳先亮，按配置等待后再喷出火花。本次不规定字段单位、粒子层级或与 Prefab 原有延迟、播放时长的合成规则。

### Project3D 已确认需求：FX-015｜恢复时从已过进度补播

首版支持恢复起播。恢复请求还在特效有效期内时，从已过进度补播，不从头重播；已过期则跳过，不创建迟到的表现。例如总时长 2 秒、恢复进度 0.8 秒的光环从第 0.8 秒继续。与发射延迟、ClipIn 和技能时间轴调度分开。本次不指定不同 FX 组件的具体恢复算法。

### Project3D 已确认需求：FX-016｜特效自身循环

首版保留独立的「自身循环」配置，默认关闭。这个开关控制单个 FX 实例内部是否循环，不等于技能段每轮重新发起播放，也不改变 FX-013 的到期与清理规则。

### Project3D 已确认需求：FX-017｜技能段循环时重触发 FX

首版保留独立开关，默认只播首轮；启用后技能段每轮都可重新发起一次播放。例：蓄力段循环三轮，开启后每轮各冒一次火花。它不是 FX-016 的粒子自身循环。发起请求的时机仍由上层技能系统按 FX-012 处理，本次不展开调度实现。

### Project3D 已确认需求：FX-018｜播放倍速和配置时长独立

播放倍速改变粒子模拟速度，不缩放显式配置的播放时长。例：时长配置为 2 秒、速度为 0.5 倍时，粒子慢放，但仍在 2 秒时到期。此条不额外规定未配置时长、暂停或恢复时钟的细节。

### Project3D 已确认需求：FX-019｜阶段结束时停止特效

首版保留「阶段结束时停止特效」独立开关，默认关闭。显式开启时，阶段正常结束即发停止请求；未开启时不因阶段结束单独停止，由自身时长或其他停止规则收尾。例：打开阶段联动的蓄力光环在蓄力结束时停止。与 FX-020 的技能打断（Broken）联动分开，本条不改变后者的暂定行为或代码注释要求。

### Project3D 已确认需求：FX-021｜按特效配置可见范围

首版支持四种观众：全局可见、仅 Builder、仅 Owner、Builder 或 Owner（关闭全局可见后的默认）。全局可见无需身份，不代表全局广播。调用方在每次 Play 提供当前客户端 selfEntityId 和权威 Builder/Owner；播放器只在接受该次 Play 前匹配一次，Both 任一命中即可，某分支缺 ID 不匹配。未命中直接返回无效句柄，不登记、不借资源、不挂载；旧的身份容器只保留作每次新 Play 读取的兼容输入，不订阅变化。身份变更只影响新 Play，已接纳的在途、已播放或暂停订单不会因后来换 Owner 或 viewer 而改变渲染、停止或重播。AOI、来源状态隐身和生命周期继续各自独立。此为客户端表现过滤，不提供网络保密。此决定取代此前动态更新观众的方案。

### Project3D 已确认需求：FX-022｜资源估算时长

首版保留独立的资源估算时长，标明单位，只用于辅助判断恢复补播时是否还有可播放内容，不覆盖显式配置的播放时长，也不把估算值当作粒子寿命。与 FX-015 的过期过滤和 FX-018 的倍速规则分开；资源估算的生成方式、缺值处理及具体判断算法另定。

### Project3D 已确认需求：FX-023｜镜头震动与偏移

镜头震动与镜头偏移纳入首版范围，但作为独立相机事件，由相机模块承接，不经通用 FxPlayer 创建普通特效实例。它们改变镜头本身，与 FX-008 让特效持续面向相机不同。相机接口、参数与调度实现另定。

### Project3D：FX-024｜片内起点 Clip In（纳入普通 FX 首版）

普通 FxPlayer 首版复用 FxPlaybackSettings.ClipInSeconds，默认 0，不接入整套 Timeline。例：时间轴第 5 秒触发，片内起点 0.3 秒，则仍在第 5 秒触发，从 FX 内容第 0.3 秒开始。它不是 FX-014 发射延迟，也不是 FX-015 晚到后的恢复进度。不假设所有 Prefab 组件都能自动跳到同一时间；可精确跳转的资产范围另定。

- **实现口径**：先在素材坐标按 1 倍采样 Clip In；再以真实已过秒数调用 Simulate，保留运行时粒子倍速（美术原速 × 配置倍速），不对传入时间重复乘倍速。例如 ClipIn=1 秒、实际已过 0.5 秒、原速 1×、配置 2×，恢复到素材第 2 秒。过期仍跳过；不支持精确定位的素材沿用默认跳过或显式从头，不延长原定到期。资源估时单位另议。

### Project3D 已确认补充：朝向来源与跟随路径

- “瞄准”读取目标实体或目标槽点的位置，从 FX 的瞄准起点求方向；不复制目标槽点自身旋转。例如炮车瞄准另一人的手，手原地翻转而槽点位置不变时，炮口方向不变。“继承槽点朝向”是另一项行为。
- 持续面向施法者和持续面向相机互斥；同时配置即由配置 Lint 提示，见 [配置 Lint TODO](fx-config-lint-todo.md)。仅跟朝向不跟位置仍合法；瞬时面向施法者不触发这条双持续检查。
- 普通挂载保持既定节点树和 FX-003 行为。确实需要实时槽点位置和独立瞄准时，位置照其来源更新，朝向由瞄准求解，不叠加自身槽点的旋转；只更新外层挂点，不改 FX Prefab 根。见 [FxPlayer 设计](fx-player-design.md)。
- **持续瞄准的目标真正移除（已确认）**：已有有效朝向时，保留最后一次有效朝向，其他位置／显隐与播放时钟仍按各自规则；不因瞄准目标移除擅自停止 FX。出 AOI 或正常换模不等于目标移除；换模等待新模型就绪再切换，期间继续使用旧模型槽位。
- **持续瞄准首次没有可用目标（已确认）**：没有有效历史朝向时，正常跳过本次播放，不创建实例、不等待目标、不替换成默认朝向，也不因运行时找不到目标告警；这与配置本身无效、或播放中丢失目标时保留最后一次有效朝向是不同情况。
- **瞬时面向施法者与持续面向摄像机（已确认）**：两者允许同时配置；持续面向摄像机从首个可见帧生效，不先显示面向施法者的朝向。持续面向施法者和持续面向摄像机仍互斥。
