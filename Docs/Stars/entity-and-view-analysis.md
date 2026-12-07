# Stars 实体与 View 设计分析

> **本文只做分析引导和跨模型交接，不是源码事实的替代品，也不是完整架构批准书。** 后续接手者必须按源码入口核对具体代码、调用方、所有权和当前工作区；类名、注释、历史测试或本文中的简化图都不能单独证明实际行为。新的源码证据与本文不一致时，先记录差异，再修正文档，不照搬旧结论。

最近整理：2026-12-07。本文由 Project3D 实体与 View 讨论及本机只读源码核对整理。维护同一份文档，不按模型或轮次另建副本。当前实际实现、实施任务与验证状态以 [实体模块交接](../Entities/README.md) 为入口；历史首轮迁移见 [迁移记录](entity-view-migration-plan.md)。

## 来源与核对方式

- Stars 本机 checkout：`/Users/dl/Code/WorkSpace/Stars`；核对提交：`766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。其他机器使用各自 checkout，按提交、相对路径和符号定位，不要求相同绝对路径。
- 本轮核对时 Stars 的 `CollectionExtensions.cs` 有既有工作区修改，未修改 Stars 文件。接手时重新检查 `git status`，不要把 HEAD 当成全部源码状态。
- 以下 Stars 路径相对于其根目录；Project3D 路径相对于本仓库。方法名用于定位，行号可能随维护变化。
- Project3D 当前仍以单机玩法与工程基础为范围。服务器协议、网络连接、AOI 接入和正式角色玩法尚未实现；讨论目标关系不等于这些能力已落地。

## 重要概念与已确认方向

| 事项 | 讨论结论与边界 |
| --- | --- |
| ID 来源 | `Create` 显式接收最终 `long` ID。正数来自服务器，负数由业务宿主共用的 `ClientEntityIdAllocator` 分配，0 保留给未初始化或已清理。服务器须保证当前索引范围内唯一；工厂不补齐或改写 ID。此项已实现，仍以当前源码为准。 |
| 对象池与回收工厂 | `ObjectPool<T>` 保存空闲对象；`RecycleFactory` 使用它并补充按类型借出、池空创建、借出状态和帧末清理规则；`EntityFactory` 管实体初始化、索引与退役。保留组合关系，不让实体工厂继承全局回收服务。 |
| 实体继承 | 实体应支持抽象基类、多层派生及按具体类型复用。中间层须有真实共同状态或行为，不为分类新建空类，不把 Stars 的完整继承树迁入。 |
| AOI 的含义 | **Stars 的 `AOIEntityObject` 是服务器 AOI 同步实体基类。** 不能把它误当成客户端视野/距离裁剪或 LOD 的通用层。服务器离开 AOI 与客户端降低表现精度是不同的生命周期事件。 |
| 角色公共层 | 暂不新建 `CharacterEntity`。它与 Stars `NPCEntityBase` 的区别必须来自具体职责变化，改名和缩短继承树不能证明设计简化。 |
| View 的范围 | 通用 View 可独立于 Entity 存在，适用于模型、特效、投射物表现和独立图标等。实体关联属于业务协调，不是通用工厂的必要输入。 |
| 工厂与加载 | 通用 `ViewFactory` 只管理生命周期，不出现 ResourceManager、Addressables 或固定资源加载路径。具体 View 决定资源和装配方式；可见性/业务系统提出目标表现等级，具体 View 执行，不把选精度规则塞进工厂。 |
| 加载前的 View | 为支持“子类发起第一次加载”，通用 `ViewObject` 采用可先创建的托管控制对象；加载后的 GameObject 和 MonoBehaviour 是其表现适配对象。不能让尚未加载出来的 Prefab 脚本负责启动自己的首次加载。 |
| 资源凭证 | 具体加载方把资源模块无关的生命周期凭证交给通用工厂统一结束；凭证内部负责取消在途请求或归还结果。所有权转交后不得由两方重复释放。不能仅把字段换成全局资源单例来声称已解耦。 |
| 关闭快照 | 同一会话重复 Close 应幂等；新会话频繁关闭会反复分配当前 List 快照。临时 ID 快照采用 `ArrayPool<long>` 租借并在 finally 归还，记录有效数量；租借不是严格零分配保证。 |
| 暂定事项 | `EntityViewBinding` 继续保留值类型，暂不以未经测量的拷贝成本改变它；Pending/Bound 记录的池化与整条链路零 GC 优化暂定，不单独开展。架构变化导致旧记录不再需要时可以移除，不能为保留旧结构强行增加转发层。 |

数组租借 API 已核对 [Rent](https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1.rent?view=netstandard-2.1) 与 [Return](https://learn.microsoft.com/en-us/dotnet/api/system.buffers.arraypool-1.return?view=netstandard-2.1)：返回数组可能大于请求长度、内容未清零；归还同一池一次，归还后停止使用。其在本项目的实际编译与测试仍由实施验收证明。

## Stars 实体结构：事实入口

```text
EntityObject
├─ EntityRemoteDynamic
│  └─ AOIEntityObject
│     ├─ NPCEntityBase
│     │  ├─ HeroEntityBase
│     │  ├─ MonsterEntityBase
│     │  ├─ GameNPCEntityBase
│     │  ├─ PartnerEntityBase
│     │  └─ SummonEntityBase
│     ├─ BulletEntity
│     └─ ObstacleBase
├─ EntityLocalDynamic
│  └─ InteractiveShowEntity → Gateway / Wanted / TreasureBox
├─ EntityLocalStatic
│  └─ LocalSimulateEntity → LocalSummonEntity
└─ EntityRemoteStatic
```

此图用于导航，非穷尽分类。源码在 `Assets/Scripts/StarGame/Game/Entity/`：基类在 `Factory/`，`AOIEntityObject` 在 `RemoteDynamic/Base/`，角色在 `RemoteDynamic/`，本地实体在 `LocalDynamic/`。

`EntityFactory.InstanceEntity<T>` 借出并登记；调用方再完成业务 Create。`EntityObject.InstanceInFactory` 复位释放标记，`ReleaseInFactory` 当场执行业务清理；工厂在逻辑帧末扫描并回池。Project3D 应借鉴结束业务与允许复用分开的时机，沿用自己已有的回收队列，不复制 Stars 每帧扫描全部对象的方式。

## NPCEntityBase 实际承载的职责

源码：`RemoteDynamic/NPCEntityBase.cs`。下表是已读方法所表达的职责；后续分析还须追踪调用方和依赖实现，不能只凭方法名搬代码。

| 职责 | 源码入口 | 对 Project3D 的分析引导 |
| --- | --- | --- |
| 创建与退役协调 | `Init`、`Release`、`EnterFrame` | 基类规定生命周期，各层清理自己创建的状态、订阅和运行时；业务停止不能全部拖到帧末。 |
| 技能、Buff、被动运行时装配 | `CreateSkillDispatcher`、`ReleaseSkillController`、`BindSkillAction`、`BindBuffAction`、`BindPassiveAction` | Stars 已有 SkillDispatcher/SkillController，但实体基类仍承担大量装配与执行。按能力需要持有运行时，不要求所有 NPC 自动具备全部战斗能力。 |
| 服务器技能消息入口 | `OnUseSkill`、`OnEndSkill`、`OnRunStageRet`、`OnSkillRuntimeSyncRet` | 消息接入与具体技能执行分开；不能因为数据来自服务器就把所有技能执行堆进 AOI 公共层。 |
| 角色行为状态协调 | `ChangeState`、`CommandChange`、`SetStateByCondition` | 属于角色/行为规则的候选共性。当前项目还没有这些玩法，不提前复制状态机或建立空角色层。 |
| 技能效果执行与恢复 | `PlayClientSkillEffect`、`OnFuncTryPlayServerSkillEffect` 及伤害、治疗、碰撞盒、位移、投射物等处理 | 需要核对实际语义。例如伤害处理包含服务端结果、客户端特效和防重复执行，不能仅凭名称称为客户端伤害计算。后续归技能效果执行部分，不整体落在角色基类。 |
| 外观与表现资源 | `CreateShadowView`、`CreateMirrorShadowView`、`RefreshAvatarID` | `RefreshAvatarID` 同时更新外观数据、查询模型配置、装卸音频 Bank、通知模型切换。实体可保留外观身份，具体表现加载与替换归 View。 |
| 外部通知与脚本桥接 | 技能/Buff/被动 Lua 事件方法、`OnPlayerShowHPUI` | 对应集成方按需要订阅，避免成为每个实体必须携带的固定接口集合。 |

两个有判别力的调用点：

- `RemoteDynamic/GameNPCEntityBase.Create` 未创建技能分发器，`CreateSkillDispatcher` 调用被注释。这说明“属于 NPCEntityBase 子类”不等于当前实际持有完整技能运行时；不能据此构建所有角色强制战斗的基类。
- `HeroEntityBase` 与 `MonsterEntityBase` 的 `OnActionOnSkillPlayAnim`、`OnActionOnSkillPlayFx` 等存在真实重复。共性不应全部下推到叶子类，但要先区分它表达角色规则、技能规则还是表现规则，再确定共享位置。

目标关系可先考虑 `Entity → AoiEntity → 具体服务器实体`，本地交互物和投射物按实际能力从 Entity 派生。**这是后续设计导航，本轮不创建无协议输入、无共同规则的 AoiEntity/CharacterEntity/HeroEntity 占位类。** 服务器同步接入属于以后明确网络契约后的任务。

## Stars View 类别：只参考有哪些类

| 类别 | 已核对的类名 |
| --- | --- |
| 基础与模型 | ViewObject、ViewModel |
| 服务器实体表现 | ViewAOI、ViewVitalNPCNormal，以及 Hero/Monster/GameNPC/Partner/Summon 的 Normal、Anim 派生类 |
| 本地与交互表现 | ViewLocal、ViewLocalDynamic、ViewLocalStatic、ViewInterctive、GatewayView、WantedView、TreasureBoxView、SummonView |
| 其他表现 | OutLifeEntityViewBase、FxView、ViewObjectNormal、ViewInterActionObject、ViewVitalObjectAnim |

源码在 `Entity/Factory/ViewObject.cs`、`Entity/View/`。这些名称说明已有表现类别，**不表示 Project3D 应复制继承层数、动画插件、加载方式或所有类**。共享模型装配、动画或挂点契约成立时才引入相应中间层，无差异不建空派生类。

本机这份 Stars `ViewObject.Create` 仍接收 EntityObject；`ViewFactory.CreateViewAsync` 直接检查 `entity.IsReleased`。独立本地特效另有 `Assets/Scripts/StarGame/Service/LocalFxManager/LocalFxManager.cs`。因此不能把此版本 ViewFactory 描述为已经完全支持无实体 View 的通用工厂。

## 生命周期与复用必须保留的约束

- 实体退役先从活动索引摘除、当场停止业务，再结束关联 View，最后按约定提交托管对象回收。帧末才允许复借；初始化或清理失败不能把脏对象当成成功清理的库存。
- 服务器 AOI 结束实体生命周期、客户端暂时不显示 View、同一 View 切换表现精度，三者分别处理。隐藏或卸载模型不自动退役逻辑实体。
- 通用 View 不要求实体 ID，也不限制“一个 Entity 只能有一个表现”；业务协调层可以保留一个主模型的现有入口，额外独立表现由明确所有者管理。
- 子类在发起加载之前应使对应生命周期凭证受到管理，处理同步完成、回调内退出和返回请求句柄后的重入情况。
- 旧加载完成时不能把结果交给已经退役、已经复借或已经发起更新加载的 View。用本次生命周期/请求身份判断，不能仅检查 EntityId、对象引用、释放布尔值或地址相等。
- 结束凭证后，已交付资源按对应后端协议归还；取消在途请求不等于释放已交付实例。不得双重 Recycle/Destroy，不在 ViewFactory 叠加一套 Prefab 池。
- 如果后来池化请求记录，单靠 ReferenceEquals 不再能区分复借后的请求；必须重新核对捕获身份与安全回池时机。当前“暂定池化”不是允许忽略现有迟到结果与重入约束。

## 本次实施跟踪

2026-12-07，`job-tj_bv8v3 review-1` 已完成本轮六项返工源码核对；局部托管测试 43/43 通过，使用引擎和资源类型替身。16 项 PlayMode 用例尚未经过 Unity 编译或运行，整体集成验收仍未完成。具体 API、生命周期、源码证据和剩余工作统一维护在 [实体模块交接](../Entities/README.md)，本节仅帮助定位，不代替源码或该交接中的验证边界。角色与 AOI 继承图仍是后续分析方向，没有因此新增完整角色或服务器系统。

## 尚未决定与接手顺序

1. 先读 [实体模块交接](../Entities/README.md)、本轮实际差异、对应测试及证据，再判断哪些契约已落地。历史 ID 改造的 EditMode 8/8 和 PlayMode 授权阻塞均不是后续改造的验收结果。
2. 后续分析角色公共层时，以真实玩法共有状态与行为为依据；不得只把 NPCEntityBase 改名成 CharacterEntity，就声称已降低复杂度。
3. AOI 具体协议、属性差量、权威端和移动同步尚待设计；客户端距离/可见性及模型精度选择策略也尚待设计。本轮通用 View 改造只提供子类自主加载和生命周期管理，不实现这些系统。
4. EntityViewBinding 的值类型选择、请求记录池化与整体分配预算继续暂定。没有实测时不承诺零 GC 或给出性能通过结论。
5. 更新本文件时区分“Stars 源码事实”“用户已确认方向”“分析建议”“Project3D 实现结果”。保留纠正记录：曾将服务器 AOI 基类误解成客户端可见性层；曾用更短继承树替代实际职责分析。这些旧解释已被纠正，不应作为后续设计依据。
