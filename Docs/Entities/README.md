# 实体模块交接

最近交接核对：2026-12-09。本文是实体与通用 View 模块的持续交接入口，后续模型维护同一份文档。[项目协作规则](../../AGENTS.md)

> 本文记录实际源码入口、已确认契约和现有验证证据。Stars 分析文档只用于分析引导；具体细节仍须核对代码、调用方及当前工作区。**托管测试通过不代表 Unity 编译、PlayMode 或真实 Addressables 集成通过。**

## 2026-12-09 生命周期表面简化与回收命名统一

- `Entity.OnRelease` 改名为 `Entity.OnEnd`，与 `ViewObject.OnEnd` 对齐；`End`、退役顺序、幂等和帧末回收均未改变。
- `Entity` 与 `ViewObject` 的池清理方法改为显式接口实现 `void IRecycle.OnRecycle()`，业务侧不再可见或可直接调用；`RecycleFactory` 仍通过 `IRecycle` 调用。已核对生产代码与测试没有直接调用该接口方法。
- 回收链路区分主动与被动：`RecycleFactory.Recycle(item)` 是工厂主动提交入口，`ProcessPendingRecycles` 在帧末调用工厂内部 `RecycleItem` 主动回收，对象只收到被动的 `IRecycle.OnRecycle()` 清理回调；`RecycleFactory.Release()`（服务关闭）和业务侧 `ViewFactory.Release` / `EntitySession.ReleaseView` 保持不变。
- `EntityFactory.Retire(Entity)` 无回调重载改为 `internal`：它只结束逻辑实体、不通知主模型表现，避免业务把它当成会话级退役入口。`EntitySession` 继续使用带 `onRemoved` 的内部重载。
- 主动/被动拆分后复用隔离托管测试工程定向运行 `EntityFactoryTests`、`EntitySessionLifecycleTests`、`ViewFactoryTests` 与 `ReviewTests`：42/42 通过，0 失败、0 跳过。证据：`/Users/dl/.cache/agent-standards/codebuddy/entity-onrecycle-20261209/`（`test.log`、`onrecycle.trx`）。
- 同日通过已打开的 Editor 与 `Tools/run_unity_tests.sh` 运行 EditMode 定向测试：`EntityFactoryTests` 15/15、`EntitySessionLifecycleTests` 7/7、`ViewFactoryTests` 12/12，合计 34/34 通过，0 失败、0 跳过；Unity 已完成脚本编译。证据：`/Users/dl/.cache/agent-standards/codebuddy/entity-onrecycle-20261209/` 下 `unity-*.json`。
- 未启动第二个 Unity 实例，未运行 PlayMode；`SessionTestEntity.OnEnd` 仍只做静态核对。`python3 Tools/validate_framework.py` 仍因既有 `Assets/Game/Editor/LGame.Game.Editor.asmdef` 引用 `UnityEditor.TestRunner`/`UnityEngine.TestRunner` 报未知程序集，与本轮改动无关。

## 2026-12-09 会话分层骨架

- 新增 [Sessions](../../Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs) 下的 `SessionManager`、`PlayerSession`、`AoiSession`、`SceneContentSession`；`EntitySession` 取消 `sealed`，作为三种角色会话的公共基类。
- `SessionManager` 持有常驻 `PlayerSession`；按服务器实例 ID 创建/查询/关闭 `AoiSession`，按场景/区块 key 创建/查询/关闭 `SceneContentSession`；`TryGetEntity` 跨会话按全局 ID 查找；`Close` 先场景、再 AOI、最后玩家，幂等。只引用宿主共享的 `ResourceManager` 和 `RecycleFactory`，不关闭它们。
- `AoiSession` 对应服务器 AOI 生命周期，`SceneContentSession` 只管理客户端场景内容实体，`PlayerSession` 跨场景常驻。
- [AppMain](../../Assets/Game/Runtime/Bootstrap/AppMain.cs) 已接入：初始化资源服务后创建 `SessionManager` 并暴露 `Sessions` 属性；释放时先关闭会话，再释放资源、池和回收工厂。`SceneManager`、`AoiRouter` 仍未实现，场景加载和 AOI 消息由后续逻辑接入。
- 新增 `SessionManagerTests` 4 项：scope 重复拒绝、跨会话 ID 查找、关闭场景会话不影响玩家/AOI、`Close` 幂等。
- 隔离托管测试 **46/46 通过**（42 + 4），证据：`/Users/dl/.cache/agent-standards/codebuddy/entity-session-scopes-20261209/`（`test.log`、`session-scopes.trx`）。Unity EditMode 定向 **47/47 通过**（`SessionManagerTests` 4、`QualityResourceConfigTests` 9、`EntityFactoryTests` 15、`EntitySessionLifecycleTests` 7、`ViewFactoryTests` 12），0 失败、0 跳过；证据：`/Users/dl/.cache/agent-standards/codebuddy/entity-session-appmain-20261209/` 下 `unity-*.json`。
- 详细的类型职责、接入点和 agent 接手顺序见 [会话分层设计与交接](session-architecture.md)。

## 2026-12-08 实体释放钩子改名与生产区测试污染清理

- `Entity` 的立即业务结束钩子改为 `protected abstract void OnRelease`（原为空实现的 `protected virtual`）；`End`/`Release`、`isEnded`、`IsInUse`、退役顺序和帧末不重复清理均未改变。`OnCreate` 与 `ViewObject.OnEnd` 未改名。
- 同步 EditMode/PlayMode 派生测试、Entity 注释与本文。抽象基类要求具体实体提供或从基类继承实现，不要求每一层都重写。
- 生产区测试污染审查：删除 `ResourceManager.LiveInstanceCount` 公开探针（内部 `ResourceRuntime.LiveInstanceCount` 仍供生产清理）；`LGameFramework.Runtime.Core` 的 `InternalsVisibleTo` 就地标记为测试专用，供 Editor 测试通过 internal 后端接口与构造注入替身。其余候选与分类见下方「生产区测试污染审查」。
- 复用 `job-tj_bv8v3` 证据工程定向运行 `EntityFactoryTests` 与 `EntitySessionLifecycleTests`：22/22 通过，0 失败、0 跳过；覆盖退役立即执行一次、帧末不重复、初始化失败清理、异常清理不回池、复借后再次释放和多层派生。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/entity-onrelease-audit-test.log`、`TestResults/entity-onrelease-audit.trx`。
- 本次未启动 Unity；PlayMode 测试文件有改动但未经过 Unity 编译或运行。

## 2026-12-08 验收返工：删除 View 测试观测接口

- 删除 `PrefabResourceView.HasInstance`、`PrefabResourceUsage.HasInstance` 和 `ViewFactory.ActiveCount`。三者没有生产读取，属于仅测试观察出口；内部 `hasInstance` 字段与 `activeViews` 集合仍是生产状态，未删除。
- 仓库 EditMode/PlayMode 与外部 `ReviewTests` 改用测试派生 View 重写既有 `OnInstanceReady`/`OnInstanceReleasing` 观察实例交付和归还；私有 `activeViews`、`currentUsage` 只在测试文件使用局部反射辅助读取，不新增 Runtime 公共或内部入口。
- 保留 `ViewObject.IsEnded`（`PrefabResourceView`、`EntityModelView` 生产调用）、`EntityFactory.ActiveCount`（`EntitySession.Close` 租借快照使用）、`EntityView` 身份/绑定（组件业务输入输出契约）和 `ResourceManager` 配置只读属性。`ResourceService(IResourceBackend)` 有生产无参构造器调用，不属于仅测试入口；`IResourceBackend` 有生产实现。
- 复用证据工程定向运行 `ViewFactoryTests` 与 `ReviewTests`：20/20 通过（12 + 8），0 失败、0 跳过。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/view-observe-cleanup-test.log`、`TestResults/view-observe-cleanup.trx`。
- PlayMode 仅做调用与派生类的静态核对，未经过 Unity 编译或运行；本次未启动 Unity、未跑全量。

## 2026-12-07 测试接口清理补充

- 删除仅供测试使用的 `Entity.IsEnded`，实体测试改查身份清除、活动索引及测试派生类已有的结束计数；没有新增 Runtime 测试接口。
- 私有 `isEnded` 仍保证立即结束、重入及帧末 `Release` 不会重复执行 `OnRelease`；`IsInUse` 由回收工厂在提交归还时维护，二者转换时机不同。
- 复用既有 `ReviewManagedTests.csproj`，按 `EntityFactoryTests` 与 `EntitySessionLifecycleTests` 筛选：22/22 托管测试通过，0 失败、0 跳过。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/TestResults/entity-test-api-removal.trx`。
- 此次未运行 Unity 编译、PlayMode、Addressables 或 Player 验收。以下 44 项结果仍是历史证据，不代表本次全量复跑。

## 接手摘要

| 项目 | 当前交付状态 |
| --- | --- |
| 实现 | 已完成抽象实体/泛型工厂、外部 ID、租借关闭快照、通用托管 View、具体 View 自行加载、资源凭证接管，以及实体主模型协调。正式玩法尚未装配。 |
| 最近源码审阅 | `job-tj_bv8v3 review-1` 的六项返工及后续“登记被拒绝时显式失败”已核对；44 项验收对应当时源码；后续测试接口清理、2026-12-08 释放钩子改名、View 测试观测接口删除及 2026-12-09 生命周期表面简化与回收命名统一见下方更新，当前源码已不再与该历史快照一致。 |
| 最新可执行证据 | 2026-12-09 Unity EditMode 定向 **47/47 通过**（`SessionManagerTests` 4、`QualityResourceConfigTests` 9、`EntityFactoryTests` 15、`EntitySessionLifecycleTests` 7、`ViewFactoryTests` 12，已真实编译）；隔离托管测试 46/46（含 `ReviewTests`）。 |
| 未完成验收 | **16 项 PlayMode 用例尚未经过 Unity 编译或运行**；真实 Prefab、Addressables、Bundle、Player 均未在本次交付中验证。整体集成验收仍未完成。 |
| 已知环境阻塞 | 先前 Unity 报 `No valid Unity Editor license found`；隔离验收工程还存在旧资源测试的 CS 编译错误。本次未获得新的恢复证据，未重启该失败路径。 |
| 本次交接工作 | 2026-12-09 执行生命周期表面简化、回收 API 命名统一，新增 `SessionManager` / `PlayerSession` / `AoiSession` / `SceneContentSession` 会话骨架，并接入 `AppMain.Sessions`；隔离托管 46/46、Unity EditMode 47/47 通过。未运行 PlayMode、未处理许可证、未跑全量。 |

## 源码基线与工作区

- 目标工程：`/Users/dl/unity/Project3D`。当前 Git HEAD 为 `5bd4b7c84d91ddf24471532f88e73e40b3fcfc6a`，**实际交付还包含当前未提交工作区，不能只凭该提交复现本模块**。
- 实体、Views、相关测试与交接文档中存在未跟踪文件。换机器或 checkout 接手时，需要一并取得这些源码及 `.meta`；仅切换分支或拉取 HEAD 不足以取得本次实现。不要使用清理/重置命令丢弃它们。
- 工作区另有资源请求模块、资源设计文档、规范入口、README 和静态检查工具等既有修改及删除项；不要将它们误认成本次交接可以回退的文件。
- Unity 版本以 `ProjectSettings/ProjectVersion.txt` 为准：当前记录 `2022.3.62f3c1`，修订 `1623fc0bbb97`；包版本仍以 manifest 与锁文件为准，接手不自动升级。
- Stars 对照提交为 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`，本机 checkout 为 `/Users/dl/Code/WorkSpace/Stars`；其他机器按自己的 checkout 定位。Stars 本身有既有工作区修改，分析前也需检查状态。
- 先读本项目 AGENTS.md 和 `Docs/Standards/` 中工程、C# 与资源规范，再读本文、[Stars 分析引导](../Stars/entity-and-view-analysis.md)和实际源码。根 README 已链接本文，无需另建交接入口。


## 当前实现

实体模块已具备单个业务会话内的创建、查询、主模型表现和退役。`EntitySession` 目前由测试装配，正式启动场景尚未接入实体玩法。服务器实体、AOI、网络同步和角色玩法待设计。

2026-12-09 已迁入 M4 移动仲裁原型核心：纯 C# 的 [Motion](../../Assets/Game/Runtime/Features/Entities/Motion)（`EntityMotion`、`MovementController`、`PathFollower`、`ServerCorrectionBuffer`、`Vec3`、地形接口、`Diagnostics`）、[Views/Motion](../../Assets/Game/Runtime/Features/Views/Motion)（`ViewSync`）和 [Bullets](../../Assets/Game/Runtime/Features/Bullets)。19 个场景测试在 [Tests/EditMode/MovementArbitration](../../Assets/Game/Tests/EditMode/MovementArbitration)。2026-12-09 18:24:23 在打开 Editor 内通过 `Tools/run_unity_tests.sh`：NUnit pass=1、fail=0，单用例内部 19 个场景全过（含 PathFollower 重规划前方守卫与 index 目标语义 S16–S19）。index 结论：`index` 是服务器当前目标点，`index+1` 是下一点；首次进入落在服务器坐标后走向 `points[index]`；路径先到只缓存，index 到达再应用；`index=-1` 停止。移动/同步的完整设计、实现和接手顺序见 [移动同步设计与实现交接](movement-sync.md)；记录见 [Unity EditMode 测试报告](unity-test-report.md)。尚未接入 `EntitySession` / `AppMain`，未运行 PlayMode、真实 Prefab/Addressables、网络/AOI 或性能验收。原 `Compare/` 四个参考实现已移到工程外备份 `/Users/dl/unity/Project3D-backups/entity-view-driving-v1-20261209/`，不参与 Unity 编译、不进入 git；M4 优化接手入口见 [实体与表现驱动交接](entity-view-driving-handoff.md)。

创建入口显式接收最终 ID：正数来自服务器，负数由客户端本地分配，`0` 表示未初始化或已清理。工厂不自增 ID；`ClientEntityIdAllocator` 由业务宿主创建并持有，同一实体索引的全部本地创建共享同一实例。

`Entity` 已改为抽象基类。具体实体通过 `OnCreate` 建立自己的业务状态，通过抽象 `OnEnd` 立即停止本次借出的活动和订阅；`OnEnd` 执行期间仍能读取本次 `EntityId` 和 `Position`（活动索引已先摘除），结束后再清除基础字段。`EntityFactory.Create<TEntity>` 按具体类型借出对象，写入基础 ID 和位置、调用 `OnCreate` 后才登记；初始化失败不会留下索引。会话在创建返回前复核关闭状态：若 `OnCreate` 内关闭了会话，已借出对象会回滚退役，外层创建失败。退役时先摘除索引并调用 `OnEnd`，再结束关联主模型 View，最后提交托管对象回收。子类清理失败的对象视为脏对象，不归还库存。帧末 `IRecycle.OnRecycle` 只完成剩余托管清理，与退役时的立即业务停止分开。

`ViewObject` 与 `ViewFactory` 是不依赖实体、资源模块的纯托管通用层，可在任何资源加载前创建 View，并按具体类型复用。资源凭证的登记和注销都携带发起请求时捕获的生命周期版本；View 释放并复借后，旧版本登记会被拒绝并立即结束来迟凭证。`PrefabResourceView` 是使用宿主传入 `ResourceManager` 的具体 View：自行发起加载、持有资源凭证并转交工厂；每次重载先通过实例结束钩子解绑并归还上次实例，再请求新地址，旧请求结果不会覆盖新请求。`EntityModelView` 在此基础上对接原 `EntityView` 组件，按 `EntityViewBinding` 绑定和解绑，并只在即将归还的实例上执行一次解绑。通用工厂不知道这个派生类型。

```text
外部最终 ID   EntitySession.Create<具体实体> → EntityFactory 校验 ID → 基类写入 ID/位置
              → 具体实体 OnCreate → 按 ID 登记

请求主表现    EntitySession.RequestView → ViewFactory.Create<EntityModelView>
              → 具体 View 发起加载并登记资源凭证 → 有效回调装配/绑定

结束主表现    ViewFactory.Release → 摘活动记录、生命周期失效 → OnEnd 解绑
              → 结束全部资源凭证 → 帧末托管回收；逻辑实体仍可保留

重载具体实例  PrefabResourceView.Load → 旧凭证 Release → OnInstanceReleasing 解绑
              → 归还旧实例 → 登记新请求凭证并发起新请求

退役实体      EntityFactory 摘索引 → Entity.OnEnd 读取本次身份并停止业务
              → 结束主 View → 托管回收；Close 用 ArrayPool 快照批量退役
```

| 入口 | 现有职责与契约 |
| --- | --- |
| [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) | 持有实体工厂和通用 View 工厂，维护实体 ID 与主模型 `EntityModelView` 的关系。提供泛型 `Create`、`TryGet`、`RequestView`、`ReleaseView`、`Retire` 和 `Close`。`RequestView` 只服务当前主模型；`ReleaseView` 结束表现但保留逻辑实体，之后可对同一 ID 再次请求。`Close` 使用 `ArrayPool<long>.Shared` 租借 ID 快照，先复制再退役，按有效数量处理并在 `finally` 归还，重复调用幂等；创建返回前若发现会话已在 `OnCreate` 内关闭，会回滚新实体并抛出关闭异常。 |
| [SessionManager](../../Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs) · [PlayerSession](../../Assets/Game/Runtime/Features/Entities/Sessions/PlayerSession.cs) · [AoiSession](../../Assets/Game/Runtime/Features/Entities/Sessions/AoiSession.cs) · [SceneContentSession](../../Assets/Game/Runtime/Features/Entities/Sessions/SceneContentSession.cs) | 会话注册与作用域管理。`SessionManager` 持有常驻 `PlayerSession`，按 `InstanceId` 管理 `AoiSession`，按 `SceneKey` 管理 `SceneContentSession`；提供创建、查询、关闭和跨会话 `TryGetEntity`。只引用宿主共享的 `ResourceManager` 和 `RecycleFactory`，不关闭它们；实体 ID 由调用方保证全局唯一。暂未接入 `AppMain`、`SceneManager` 和 `AoiRouter`。 |
| [EntityFactory](../../Assets/Game/Runtime/Features/Entities/EntityFactory.cs) · [Entity](../../Assets/Game/Runtime/Features/Entities/Entity.cs) | 按 `Dictionary<long, Entity>` 维护一张会话内的活动索引。`Create<TEntity>` 要求具体类型和公开无参构造；初始化失败或登记失败时结束并归还对象，清理失败则丢弃。`Retire` 先摘索引、再执行实体清理、再通知表现退出、最后归还托管对象；`OnEnd` 期间保留本次 ID/位置，结束后或异常路径在 `finally` 清除。任何一步失败都会继续处理其余对象并重新抛出首个异常。`0` 与重复活动 ID 在借出前拒绝，正负 ID 保持原样。 |
| [ClientEntityIdAllocator](../../Assets/Game/Runtime/Features/Entities/ClientEntityIdAllocator.cs) | 只负责 `Allocate()` 从 `-1` 连续递减分配本地 ID，耗尽时抛出异常且不回绕为 `0` 或正数；不提供重置、回收、接口或全局静态入口。正式玩法暂未接入，由测试宿主按会话共享装配。 |
| [ViewObject](../../Assets/Game/Runtime/Features/Views/ViewObject.cs) · [ViewFactory](../../Assets/Game/Runtime/Features/Views/ViewFactory.cs) · [IViewResource](../../Assets/Game/Runtime/Features/Views/IViewResource.cs) | 纯托管通用层，不引用实体类型、`ResourceManager`、Addressables、`RequestHandle` 或 `SpawnedInstance`。工厂按具体类型借出、登记、结束和复用 View；每次借出递增生命周期版本，登记/注销凭证必须携带并核对捕获版本。结束顺序为：摘活动记录并使生命周期失效 → 子类 `OnEnd` → 结束全部登记凭证 → 提交托管回收。`Close` 的 View 快照使用 `ArrayPool<ViewObject>` 并在归还时清除引用；凭证登记表摘除后直接消耗，不再逐 View 复制。凭证去重、单个失败不跳过其他凭证；清理中重入登记会被拒绝并立即结束新凭证。 |
| [PrefabResourceView](../../Assets/Game/Runtime/Features/Views/PrefabResourceView.cs) | 具体 Prefab View，允许无 Entity、无 `EntityView` 组件的普通 Prefab。使用 `SetResources` 传入的当前资源服务；发起请求前先登记本次凭证。处理同步完成、回调内释放、返回句柄后不能复活已结束状态，以及旧请求/迟到结果回收。每次 `Load` 先通过 `OnInstanceReleasing` 让子类解绑，再归还旧实例并请求新地址；登记被拒绝时清空 `CurrentAddress` 并抛出异常，避免调用方误以为请求已发起。成功交付但 `GameObject` 为空时也按协议归还一次并交由子类反馈失败。不包含距离、精度、LOD 或过渡策略。 |
| [EntityModelView](../../Assets/Game/Runtime/Features/Views/EntityModelView.cs) · [EntityView](../../Assets/Game/Runtime/Features/Entities/EntityView.cs) · [EntityViewBinding](../../Assets/Game/Runtime/Features/Entities/EntityViewBinding.cs) | 托管实体模型 View 按绑定数据加载 Prefab，查找并绑定 `EntityView`；实例归还前只对当前实例解绑一次，结束本次借出时再清理引用；重载成功后不会把带旧绑定的组件放回池。Prefab 缺少组件、绑定失败或交付空实例时归还实例并记录装配异常；资源加载失败已由资源模块报告时不重复记录。逻辑实体保持活动，可再次请求。`EntityView` 与 `EntityViewBinding` 的类型、文件和 GUID 保留。 |
| [RecycleFactory](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs) · [资源模块设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#3-请求合并与交付) | 托管对象按具体类型复用，帧末只处理本轮待回收队列；调用对象被动的 `IRecycle.OnRecycle()` 清理后按类型入池，回收失败不入池并继续处理其余对象。资源请求凭证独立于交付结果，取消后静默，有效请求失败时报告异常并交付空值。View 工厂不关闭宿主资源服务，也不建立第二套 GameObject 池。资源与 View 操作在 Unity 主线程执行。 |

## 关系总览（2026-12-08 补充）

本节只画类型与调用关系；契约细节以下文「当前实现」和「所有权与不可误读的边界」为准。

### 对象持有关系

```text
业务宿主（Bootstrap / 测试装配）
├─ RecycleFactory            共享托管对象池，帧末统一回收 Entity 和 View
├─ ResourceManager           共享资源服务，负责 Prefab 加载与实例归还
├─ ClientEntityIdAllocator   只产本地负数 ID（-1、-2…），不在 Session 内
└─ EntitySession             唯一把「逻辑实体」和「表现」关联起来的地方
   ├─ EntityFactory          activeEntities: long → Entity
   ├─ ViewFactory            activeViews: ViewObject → List<IViewResource>
   └─ mainViews: long → EntityModelView
```

`Entity` 与 `EntityModelView` 互不引用，只通过同一个 `long` ID 对齐：

```text
EntityFactory.activeEntities[id] ──┐
                                   ├── 同一个 long id
EntitySession.mainViews[id] ───────┘
```

### 类型层次

```text
IRecycle
├─ Entity (abstract)                EntityFactory 按具体类型池化
│    └─ 具体实体 : Entity
└─ ViewObject (abstract)            ViewFactory 按具体类型池化
     └─ PrefabResourceView                 自行发起加载并持有资源凭证
          └─ EntityModelView        绑定 Prefab 上的 EntityView

IViewResource
└─ PrefabResourceView.PrefabResourceUsage   private 嵌套，持有请求与实例

MonoBehaviour
└─ EntityView                       Prefab 组件，保存实体身份与绑定状态

EntityViewBinding (readonly struct)  纯数据：EntityId + Address + Position
```

### 实体创建

```text
业务 → Session.Create<TEntity>(id, position)
  ├─ EnsureOpen()
  ├─ EntityFactory.Create<TEntity>
  │    ├─ 校验 id != 0 且未被占用
  │    ├─ RecycleFactory.Create<TEntity>()      借出（池空则 new）
  │    ├─ Entity.Initialize(id, position) → OnCreate()
  │    ├─ activeEntities.Add(id, entity)        登记在 OnCreate 之后
  │    └─ 任一步失败 → 结束并归还；清理失败则丢弃
  ├─ 复核 isClosed（OnCreate 内可能已关会话）
  │    └─ 已关闭 → Retire 回滚并抛出异常
  └─ 返回实体
```

### 请求主模型

```text
Session.RequestView(id, address)
  ├─ entities.TryGet(id) → 读取 entity.Position
  ├─ mainViews 查重（已有请求或绑定则失败）
  ├─ views.Create<EntityModelView>()            通用工厂按具体类型借出
  ├─ mainViews[id] = view
  ├─ view.SetResources(resources)
  ├─ view.SetFailureHandler(Session.HandleMainViewFailed)
  └─ view.Load(new EntityViewBinding(id, address, position))
       └─ PrefabResourceView.Load(address)
            ├─ EndCurrentUsage()                重载时先结束上一次
            │    └─ 旧凭证 Release → OnInstanceReleasing(旧实例)
            │         → EntityView.Unbind() → 归还旧实例
            ├─ 创建 PrefabResourceUsage（捕获当前 LifecycleVersion）
            ├─ TrackResource(usage, version)    → ViewFactory 登记凭证
            ├─ usage.Start(address)             → ResourceManager 异步加载
            └─ OnSpawned 回调
                 ├─ 凭证失效或版本过期？→ 迟到结果直接回收
                 └─ IsCurrentUsage? → OnInstanceReady(instance)
                      ├─ GetComponent<EntityView>()（缺失 → 归还并报失败）
                      └─ EntityView.Bind(binding)
```

绑定数据流向：`EntitySession` 构造 `EntityViewBinding` → `EntityModelView.Load` → `EntityView.Bind`。

### 两个结束入口

```text
ReleaseView(id)：只结束表现，逻辑实体保留
  mainViews.Remove(id)
  → ViewFactory.Release(view)
       ├─ 摘活动记录，LifecycleVersion 失效
       ├─ OnEnd：EntityModelView 解绑 EntityView、清空引用
       ├─ 结束全部 IViewResource（取消请求或归还实例）
       └─ 提交 RecycleFactory，帧末回收 View

Retire(id)：连逻辑实体一起结束
  EntityFactory 摘除 activeEntities
  → Entity.End() / OnEnd()          此时仍可读本次 EntityId/Position
  → onRemoved(id) → ReleaseView(id) 结束主表现
  → EntityId/Position 清零（finally）
  → RecycleFactory.Recycle(entity)
```

`Close()` 使用 `ArrayPool<long>` 复制活动 ID 快照，逐个 `Retire`，在 `finally` 中 `views.Close()`；重复调用幂等。

### 帧末回收

```text
RecycleFactory.ProcessPendingRecycles（宿主每帧末调用）
  ├─ Entity.Release()     → End()（幂等，业务清理已提前完成）
  └─ ViewObject.Release() → End()（幂等）并清空 owner
```

### 关系边界

| 关系 | 事实 |
| --- | --- |
| 实体与表现 | 两边互不引用，只在 `EntitySession.mainViews` 中按 `long` ID 对应 |
| 通用层与业务层 | `ViewFactory`/`ViewObject` 不知道 Entity 和地址；`PrefabResourceView` 才依赖 `ResourceManager`，`EntityModelView` 才依赖 `EntityView` |
| 生命周期版本 | `LifecycleVersion` 区分 View 的每次借出，不是每次重载；一次借出内的新旧请求由 `PrefabResourceUsage` 身份区分 |

### Mermaid 版本

```mermaid
classDiagram
    class EntitySession
    class EntityFactory
    class ViewFactory
    class Entity
    class ViewObject
    class PrefabResourceView
    class EntityModelView
    class EntityView
    class EntityViewBinding
    class IViewResource
    class PrefabResourceUsage
    class IRecycle
    class RecycleFactory
    class ResourceManager

    EntitySession o-- EntityFactory
    EntitySession o-- ViewFactory
    EntitySession "1" o-- "0..*" EntityModelView : mainViews[id]
    EntityFactory o-- RecycleFactory
    ViewFactory o-- RecycleFactory
    PrefabResourceView --> ResourceManager
    PrefabResourceView *-- PrefabResourceUsage
    PrefabResourceUsage ..|> IViewResource
    EntityModelView --> EntityView : Bind / Unbind
    EntityModelView --> EntityViewBinding : 持有 binding
    Entity ..|> IRecycle
    ViewObject ..|> IRecycle
    PrefabResourceView --|> ViewObject
    EntityModelView --|> PrefabResourceView
```

## 所有权与不可误读的边界

- 业务宿主持有会话和本地 ID 分配器；实体与 View 工厂使用宿主已初始化的共享 `RecycleFactory`，不关闭其他模块共享的服务。资源服务在实体/View 全部结束后再由其宿主关闭。
- 取得工厂对象的业务方在退役前解除长期引用，退役后停止访问。派生类清理自己创建的状态和订阅；不直接调用 `IRecycle.OnRecycle` 绕过工厂的活动索引与资源清理。
- `Entity.OnEnd` 是立即业务结束入口；它执行时实体已从索引移除，但仍可读取本次 ID/位置。结束后基础字段清除，帧末才允许托管对象再次借出。清理失败对象不作为正常库存复用。
- `ViewFactory` 只知道通用生命周期与 `IViewResource`，不选地址、不加载模型。`PrefabResourceView` 和 `EntityModelView` 才依赖具体资源或实体表现类型；不要把 ResourceManager/Entity 参数重新放回通用核心。
- 已登记凭证的最终结束责任归 View 工厂；具体适配凭证负责取消请求或归还结果。不要由业务方再次 `Recycle`/`Destroy` 同一份已交托管的实例，也不在 View 工厂另建 GameObject 池。
- `LifecycleVersion` 区分的是 **View 对象的每次借出**，不是每次重载。一次借出内的旧/新加载还要以当前资源使用凭证的身份区分；登记/注销传入发起方捕获的借出版本，不能临时读取复借后的当前版本冒充旧请求。
- `ReleaseView(id)` 只结束主模型，逻辑实体与 ID 保留；`Retire(id)` 才同时结束逻辑生命周期。服务器 AOI 离开、客户端暂时不可见、具体模型精度切换不能混为同一操作。
- `EntityViewBinding` 仍是 readonly struct；请求记录池化和全链零 GC 尚未决定。关闭快照采用数组租借不代表整条创建/释放链路没有分配，也没有完成性能验收。

## 生产区测试污染审查（2026-12-08）

审查范围：`Assets/Game/Runtime`、`Assets/LGameFramework/Runtime`、`Assets/LGameFramework/Editor`、`Assets/LGameFramework/AddressableResources-Source`，以及程序集定义和构建边界。按调用方证据判断，不只看 `Test` 关键字。

| 候选 | 证据与分类 | 处理 |
| --- | --- | --- |
| `ResourceManager.LiveInstanceCount`（public） | 只被 PlayMode 用例读取；内部 `ResourceRuntime.LiveInstanceCount` 仍被 `Release` 与预算扫描使用 | 删除公开观察探针；PlayMode 用例改为断言服务释放后交付凭证的 `GameObject` 已不可访问 |
| `LGameFramework.Runtime.Core` 的 `InternalsVisibleTo` | Editor 测试使用 `internal IResourceBackend` 与 `ResourceService(IResourceBackend)` 注入替身后端，跨程序集无法移除 | 在 `AssemblyInfo.cs` 就地标记测试专用，写明用途、隔离和保留原因 |
| `PrefabResourceView.HasInstance`、`PrefabResourceUsage.HasInstance`、`ViewFactory.ActiveCount` | 无生产读取，仅测试观察实例交付和活动 View 数量；内部 `hasInstance` 字段与 `activeViews` 集合仍是生产状态 | 删除公开观测出口；测试改用派生 View 的既有钩子和测试文件局部反射，不新增 Runtime 入口 |
| `ViewObject.IsEnded` | `PrefabResourceView`、`EntityModelView` 生产调用 | 保留，不重复前轮误删 |
| `EntityFactory.ActiveCount` | `EntitySession.Close` 按活动实体数量租借 ID 快照 | 保留，生产实际使用 |
| `EntityView.EntityId` / `IsBound` | `EntityModelView` 通过 `Bind`/`Unbind` 驱动；组件为 Prefab 提供当前绑定身份和状态，属于表现组件的业务输入输出契约 | 保留；PlayMode 只消费该状态，不作为保留依据 |
| `ResourceManager` 配置只读属性 | `Initialize` 写入启动配置，是资源服务配置的可观察契约 | 保留，不视为测试探针 |
| `ResourceService(IResourceBackend)`（internal） | public 无参构造器在生产路径委托该构造创建 `AddressablesResourceBackend`；`IResourceBackend` 有生产实现 | 不属于仅测试入口，不另加测试专用标记；测试访问由已标记的 `InternalsVisibleTo` 隔离 |
| `Entity.IsEnded` | 前轮已删除 | 无残留，不重复处理 |

- 测试观察方式：View 成功交付/归还由测试派生类重写既有 `OnInstanceReady`/`OnInstanceReleasing` 记录；测试确需检查 `ViewFactory.activeViews` 或 `PrefabResourceView.currentUsage` 时，只在测试文件使用局部反射辅助，不新增 Runtime 公共或内部入口。
- 测试属性、断言、假数据与替身：生产目录未发现 `[Test]`、NUnit、`UnityEngine.TestTools` 或测试替身；替身只在 `Assets/*/Tests` 与外部证据工程。
- 条件编译：生产 Runtime/Editor/AddressableResources 未发现 `UNITY_INCLUDE_TESTS`、`UNITY_EDITOR` 等测试条件；PlayMode 测试自身的 `#if UNITY_EDITOR` 属测试文件。
- 测试目录：`Assets/Game/Tests`、`Assets/LGameFramework/Tests` 保留在测试程序集，不视为生产污染。
- Samples：`Assets/LGameFramework/Samples` 与 Editor 的 `ResourceDemoBuilder` 属示例及其编辑器支持，非测试替身。
- 模板/第三方：`Assets/TutorialInfo`、`Assets/ThirdParty`、URP Settings 未改动；`Packages` 按包锁管理，不在本轮范围。

## 与 Stars 的取舍

| 维度 | Stars | Project3D 当前取舍 |
| --- | --- | --- |
| 实体创建 | `InstanceEntity<T>` 按具体类型借出，调用方做初始化并建业务索引。已用于多种本地与远程实体。 | 采用按具体类型借出的泛型入口，但仍用 `long` 活动索引查询；ID 由外部最终决定，服务器和本地共用同一索引。业务参数由具体实体自己的类型化入口接收，不引入万能上下文。 |
| 退役和回收 | `ReleaseInFactory` 当场执行子类清理，逻辑帧末扫描登记列表，再把已释放对象回池。`Recycler` 空闲库存为静态字段，构造时重建。 | 退役立即摘索引并执行 `OnEnd`，再结束主 View，最后提交托管归还；清理失败对象不进入库存。`Close` 用共享数组池复制 ID，重复调用安全。 |
| View 加载 | `CreateViewAsync` 接收实体对象。未命中池时，在加载回调中实例化 Prefab，再读取该对象的 `IsReleased`。`InstanceInFactory` 会重置该标记，因此同一个对象被再次借出后，旧回调可能把 View 绑定到下一次使用。 | 通用 View 的生命周期版本独立于实体 ID；具体资源凭证记录请求和实例，回调先校验凭证归属。旧请求被取消或结束后，迟到结果直接回收，不会改变已复借的 View。通用工厂不接收地址，也不执行加载。 |

骨骼挂点的结论：Stars 在导入阶段把骨骼下的 `*_D` 空节点烘进模型 Prefab 的 `ModelOffLineData.BindDummyPos`（`Dictionary<string, Transform>`），运行时 `GetTransformByKey` 只查引用再 `SetParent`。挂点能跟随骨骼，是因为这些节点本身是骨骼的子节点；`Animator` 更新父骨骼后，Unity 逐级更新子节点的世界变换，不需要每帧查找骨头。Project3D 当前没有模型挂点数据；换装或武器挂接需要新增模型侧的挂点组件，并在新模型绑定后按 key 重新挂接。

Stars 的具体类、方法和调用入口见 [Stars 设计参考](../Stars/README.md#实体工厂与-view-分离) 和 [分析引导](../Stars/entity-and-view-analysis.md)。二者记录参考源码与讨论方向；当前交付状态和验证边界统一以本文为准。

## 本轮已实施的授权范围（2026-12-07）

- 保留外部最终 ID、正负范围、`0` 与重复活动 ID 校验，保留 `RecycleFactory` 与 `ObjectPool` 的职责和组合关系。`Entity` 已抽象化，实体工厂按具体派生类型创建和复用，已用测试覆盖两层和多层派生；产品源码没有新增空角色或空实体。
- 创建成功且子类初始化完成后才登记；初始化失败不留下索引，清理失败对象不回到库存。创建返回前复核会话是否在 `OnCreate` 内关闭，关闭则回滚并失败。退役立即摘索引、在 `OnEnd` 期间保留本次身份、结束后清理字段，再结束关联主 View 并处理托管归还。`Close` 使用 `ArrayPool<long>` 快照，只处理有效数量，并在 `finally` 归还。
- 新增纯托管 `ViewObject`/`ViewFactory` 和最小 `IViewResource`。工厂接管登记凭证的最终清理；支持无实体 View、按具体类型复用、生命周期版本隔离和清理重入拒绝。登记/注销必须携带发起请求时捕获的版本，复借后旧版本登记会被拒绝并结束来迟凭证。
- `PrefabResourceView` 自行使用宿主传入的资源服务并发起后续不同地址加载，每次重载先通过实例结束钩子解绑并归还上次使用；凭证登记被拒绝时显式失败并清空地址，成功交付但实例为空时也归还凭证。`EntityModelView` 对接原 `EntityView`，只在即将归还的当前实例上解绑一次；`EntitySession` 维护 ID 与主模型 View，提供 `ReleaseView` 保留实体的入口。
- 旧 `EntityViewFactory` 已移除，没有保留纯转发兼容层。原 `EntityView` 与 `EntityViewBinding` 的类型、文件和 GUID 未改变。
- 未实施：AOI/服务器同步基类、具体角色共性、Hero/Monster/Npc/Effect/Icon 空层、网络接入、距离与 LOD 策略、Pending/Bound 池化和全链零 GC 优化。`EntityViewBinding` 改 class、池化与零 GC 仍为暂定事项。

## 后续分析（本轮不实施）

- 服务器 AOI 同步、具体角色共性、技能/移动等玩法归属：按 [Stars 分析交接](../Stars/entity-and-view-analysis.md) 的源码入口继续核对，不建立没有实际规则的继承层。
- 表现加载约定：请求先用烘焙的地址清单校验；主地址和保底地址都不存在时同步抛异常、不创建 View，逻辑实体保留。地址清单、预检查和保底尚未实现。
- 客户端距离与可见性策略、模型精度选择及具体切换体验：当前只提供生命周期和子类自主加载能力，不实现调度策略。
- 子实体所有权、多业务作用域、Prefab 激活前绑定契约、请求记录池化和整体分配预算，按实际调用需求另行明确。
- 正式启动场景对 `AppMain`、`EntitySession` 和资源服务的装配，以及真实 Prefab/Addressables 集成，仍待接入和验收。
- 逻辑驱动表现的文档入口：
  - [实体与表现驱动设计](entity-view-driving-design.md)：规则、Stars 分析、移动/技能/子弹设计。
  - [实现计划](entity-view-driving-implementation-plan.md)：阶段、文件、测试矩阵和审查检查点。
  - [交接计划](entity-view-driving-handoff.md)：当前状态、未决问题和接手顺序。
  三者均为设计/计划，未实施。

上述内容是分析方向，不代表已实现或已经通过运行验收。

## 验证记录

以下区分历史记录与本次改动。切换模型后先核对当前工作区与验证范围。

| 验收 | 结果和证据 |
| --- | --- |
| [EntityFactoryTests](../../Assets/Game/Tests/EditMode/EntityFactoryTests.cs) · EditMode（历史） | 旧版本 4/4 通过，NUnit `entity-editmode-results.xml`。历史记录未保留绝对路径。 |
| [EntitySessionTests](../../Assets/Game/Tests/PlayMode/EntitySessionTests.cs) · PlayMode（历史） | DSF `job-sedjl0ih` 隔离工程定向复跑 11/11，0 失败，NUnit `playmode-2.xml`。覆盖真实 Prefab 绑定回收、在途退役、迟到结果、共享取消、失败、旧请求凭证跨复用和回调内关闭。 |
| 上一轮 EditMode（历史） | 工厂 6、分配器 2，共 8/8 通过，0 失败。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-yo2ey6if/evidence/unity-editmode-2/results.xml`。 |
| 上一轮 PlayMode（历史） | 未执行。12 个用例迁移到显式 ID 后，Unity 批处理在启动测试前因本机授权不可用退出，未生成结果 XML。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-yo2ey6if/evidence/unity-playmode-1/`、`unity-playmode-2/`、`unity-playmode-3/`。 |
| 首轮真实产品源码局部托管测试（历史） | 38/38 通过，0 失败。仓库 EditMode 测试文件共 33 个用例：`EntityFactoryTests` 14、`ViewFactoryTests` 11、`EntitySessionLifecycleTests` 6、`ClientEntityIdAllocatorTests` 2；另有 5 个证据专用 `PrefabResourceView` 同步、迟到结果和缺失组件用例。使用 .NET 10.0.404 + NUnit 3.13.3；完整命令、源文件清单、替身范围与 TRX 见 `/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/impl-20261207-1/`（`dotnet-test-final.log`、`TestResults/managed-tests.trx`、`compiled-sources.txt`、`UnityStubs.cs`、`ResourceStubs.cs`）。该结果是隔离引擎的托管测试，不是 Unity 编译或运行验收。 |
| review-1 真实产品源码局部托管测试（历史阶段） | 43/43 通过，0 失败（仓库 EditMode 36：`EntityFactoryTests` 15、`ViewFactoryTests` 12、`EntitySessionLifecycleTests` 7、`ClientEntityIdAllocatorTests` 2；证据专用 `ReviewTests` 7）。覆盖 OnCreate 内关闭会话回滚、OnRelease 读取原身份、旧生命周期版本复借拒绝、View 重载前解绑、空实例归还和关闭清理。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/`（`review-1-test.log`、`TestResults/review-1.trx`、`compiled-sources-review.txt`）。该结果仍是隔离引擎的托管测试，不是 Unity 编译或运行验收。 |
| review-1 follow-up 托管测试（历史） | 44/44 通过，0 失败（在 review-1 的 43 个用例上新增 `Load` 登记被拒绝的受控用例）。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/review-1-followup-test.log`、`TestResults/review-1-followup.trx`。Unity 仍未编译或运行。 |
| 2026-12-08 OnRelease 与测试污染清理（前序） | 22/22 通过，0 失败、0 跳过（`EntityFactoryTests` 15、`EntitySessionLifecycleTests` 7）。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/entity-onrelease-audit-test.log`、`TestResults/entity-onrelease-audit.trx`。仅隔离引擎托管测试，不是 Unity 验收；PlayMode 修改未编译运行。 |
| 2026-12-08 View 测试观测接口删除（本轮） | 20/20 通过，0 失败、0 跳过（`ViewFactoryTests` 12、`ReviewTests` 8）。覆盖 View 加载/重用、重载前解绑、旧生命周期拒绝、清理失败继续处理和无泄漏断言。证据：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/evidence/review-1/view-observe-cleanup-test.log`、`TestResults/view-observe-cleanup.trx`。仅隔离引擎托管测试，不是 Unity 验收。 |
| 静态与仓库检查 | `python3 Tools/validate_framework.py` 通过：123 个唯一 Unity GUID、8 个程序集、包锁定与运行时边界检查通过。新增/修改文件均为 UTF-8 无 BOM、LF、末尾换行；新增文件有 `.meta`；原实体与 `EntityView` 系 GUID 保留；基线对照未发现允许范围外的改动。 |
| [EntitySessionTests](../../Assets/Game/Tests/PlayMode/EntitySessionTests.cs) · PlayMode（本轮） | 未执行。16 个用例已迁移/新增：原 12 个验证意图保留，新增无 Entity 的普通 Prefab、`ReleaseView` 保留实体并允许同 ID 再请求、同一 View 重载时旧结果不覆盖新结果、成功绑定后重载前解绑。Unity 集成仍受前序任务记录的授权不可用与隔离工程旧测试编译错误阻塞；本轮按派发要求没有启动 Editor、没有隔离或删除旧测试、没有尝试修复授权。因此 PlayMode 代码未经过 Unity 编译或运行，真实 Prefab/Addressables 集成仍属未验证。 |
| 先前 Unity 阻塞（历史） | 前序 `job-yo2ey6if` 的 PlayMode 因 `No valid Unity Editor license found` 失败；隔离工程另有旧 `LocalPlayModeTests` 的 CS 编译错误。本轮没有新的环境恢复证据，未重新启动这些路径。 |

托管测试的替身范围仅用于隔离引擎和资源后端：`UnityEngine` 的 `Vector3`、`Object`、`Component`、`MonoBehaviour`、`Transform`、`GameObject`、`Debug`、`LogType`、`LogAssert`；`AddressableResources` 的 `RequestHandle`、`Result<T>`、`SpawnedInstance`、`ResourceManager` 最小签名。证据专用 `PrefabResourceView` 用例用可控 `ResourceManager` 派生替身模拟同步交付、取消和迟到回调，不重写产品逻辑，也不能替代真实 Addressables 行为。

## 关键场景与验收证据

以下列出容易被误解的硬约束，不能只以测试总数替代逐项核对。仓库测试位于 `Assets/Game/Tests/EditMode/`；`ReviewTests` 位于下节的本机证据目录，使用引擎和资源替身。

| 场景 | 预期结果 | 已有证据与边界 |
| --- | --- | --- |
| 已成功绑定的主模型再重载 | 旧组件先解绑再回池，同一实例再次借出可绑定新实体 | `ReviewTests.ReloadAfterBoundInstanceUnbindsBeforeRecyclingAndRebindsSamePrefab`；真实 Prefab 对应用例已准备但未运行。 |
| 实体 `OnCreate` 内关闭会话 | 外层创建失败，不残留索引，`OnEnd` 恰好一次 | `EntitySessionLifecycleTests.CreateRollsBackWhenOnCreateClosesTheSession`。 |
| View 已释放、帧末回收并复借，旧版本再登记凭证 | 拒绝登记并结束旧凭证，不影响新生命周期与新凭证 | `ViewFactoryTests.OldLifecycleVersionCannotRegisterIntoReborrowedView`。 |
| Close 中发生重入或一个对象清理失败 | 其余对象仍被处理；只遍历快照有效数量，数组在 finally 归还 | `CloseEndsAllViewsContinuesAfterFailureAndIsIdempotent`、`CloseContinuesWhenEntityCleanupReentersClosedSession` 等；数组归还与引用清除由源码检查确认，没有零 GC 性能证明。 |
| 实体执行 `OnEnd` | 索引已摘除，钩子仍读到原 ID/位置，钩子后基础字段清除 | `EntityFactoryTests.EndSeesOriginalIdentityAfterIndexRemoval`，含异常清理路径检查。 |
| 资源成功交付但 GameObject 不可用 | 交付凭证仍归还一次，重复释放不双归还，并反馈失败 | `ReviewTests.SuccessfulDeliveryWithNullGameObjectIsRecycledOnceAndReported`；真实后端时序未验证。 |
| 重载归还旧实例期间 View 被结束，后续登记被拒绝 | 清空地址并抛 `InvalidOperationException`，无活动 View 残留，旧实例只归还一次 | `ReviewTests.ReloadRejectedDuringInstanceReleaseThrowsAndClearsAddress`；本轮 20/20 TRX 中结果为 Passed。 |

## 本机证据与复现入口

证据根目录：`/Users/dl/.cache/agent-standards/codebuddy/job-tj_bv8v3/`。下表路径相对于该目录。这些是本机证据，不随仓库自动同步；换机器接手时若未取得证据，不得把结果写成自己重新运行通过。

| 材料 | 路径 |
| --- | --- |
| 本轮 20 项 View 定向测试日志与 TRX | `evidence/review-1/view-observe-cleanup-test.log`、`evidence/review-1/TestResults/view-observe-cleanup.trx` |
| 前序 22 项 OnRelease 定向测试日志与 TRX | `evidence/review-1/entity-onrelease-audit-test.log`、`evidence/review-1/TestResults/entity-onrelease-audit.trx` |
| 历史 44 项测试日志与 TRX | `evidence/review-1/review-1-followup-test.log`、`evidence/review-1/TestResults/review-1-followup.trx` |
| 编译与测试工程 | `evidence/review-1/ReviewManagedTests.csproj`、`compiled-sources-review.txt` |
| 替身与证据专用回归 | `evidence/review-1/UnityStubs.cs`、`ResourceStubs.cs`、`ReviewTests.cs`；原替身说明见 `evidence/impl-20261207-1/stub-scope.md` |
| 当前实现快照及哈希 | `evidence/review-1/final-source/`、`evidence/review-1/checks/final-source-hashes.txt` |
| 主线程最新核对记录 | `root-review-1-followup-acceptance.json`：包含最新源码/测试哈希与 Unity 未验证状态。本文后续编辑会改变文档自身哈希，核对产品基线时分别处理文档与源码。 |
| 六项返工报告 | `review-1-report.md`；原 `report.md` 和首轮 38/38 仅作历史，不能代替最新结果。 |

本机复现入口（仅在存在新增验收任务时）：在上述 `evidence/review-1/` 中执行 `dotnet test ReviewManagedTests.csproj --nologo --verbosity minimal --filter "FullyQualifiedName~ViewFactoryTests|FullyQualifiedName~ReviewTests" --logger "trx;LogFileName=view-observe-cleanup.trx"`；Entity 定向使用 `--filter "FullyQualifiedName~EntityFactoryTests|FullyQualifiedName~EntitySessionLifecycleTests"` 和新的 TRX 文件名。复跑时给日志/TRX 使用新的文件名，保留现有证据。既有记录使用 .NET 10.0.404、NUnit 3.13.3，产品源文件按 C# 9 语法编译。该工程直接引用本机原工程源码路径；换机器先核对并调整路径。2026-12-08 已执行 Entity 与 View 两组定向测试，结果见验证记录；不要为复述通过结果而无理由重复运行。

## 下一模型接手顺序

1. **先核对状态。** 读规则、本文与实际源码；检查 `git status`、HEAD 和当前 Assets 文件，不只看历史提交。对照最新验收哈希判断源码是否已变化；若变化，明确旧证据覆盖的版本与未验证差异，避免覆盖用户现有工作。
2. **选择已授权的后续任务。** 当前实现可作为继续分析的基线，尚无新的角色/网络/LOD 实施授权。若继续 Stars 分析，先核对对应源码职责和实际调用，再提出最小分层；不要因为图中出现 AoiEntity/CharacterEntity 就创建空类。
3. **如需补 Unity 集成，先处理环境前提。** 前序许可证失败与隔离工程旧测试编译错误仍没有恢复证据。未经新的明确安排，不重试已失败的路径、不激活授权、不排除旧测试来换取通过。获准开展环境处理后，先查实际验收工程锁、保留现有 Editor；候选隔离工程为 `/private/tmp/project3d-addressables-playmode.NVzC34`，它保留的是旧验收布局，不应假设已同步本次 Views/测试。使用前备份并核对源码、测试、程序集与包版本，结束后恢复原有内容。
4. **前提具备后只跑定向验收。** 先确认改动范围的局部单元测试通过，再运行 `LGame.Game.Tests.EntitySessionTests` 对应的 16 项 PlayMode；不默认启动 Editor 全局或全量测试。环境、基线、超时或原因不明的失败停止该路径；产品失败才按项目修复次数上限处理，同一失败不因交接或换模型清零。
5. **最终证据统一收尾。** 集中完成相关修改和验证后再统一生成快照、日志与清单；明确记录每个关键场景的测试/检查证据及未验证原因，不能只更新总数或只写“全部通过”。继续维护本文，不另建新的 PLAN/RESULT/交接副本。

本次 DSF 实现任务 `job-tj_bv8v3` 已回传终态，主线程已核对 review-1 及 follow-up；相关自动进度检查已取消。2026-12-08 的 `job-c1nmcswp` 已完成释放钩子改名、生产区测试污染清理和 22/22 定向托管测试；`job-dyvwdeyx` 继续删除 View 测试观测接口并完成 20/20 定向托管测试，均已回传；CLI 会话保留不代表任务仍在执行。下一次派工前重新检查窗口、草稿、当前任务和权限，不重复派发或再次发送旧 finish；旧任务回传按任务 ID 与阶段去重。

可直接给下一模型的接手说明：

> 请从项目 AGENTS.md、Docs/Entities/README.md 和 [会话分层设计与交接](session-architecture.md) 接手实体、View 与会话模块，先核对当前工作区及源码。2026-12-09 的定向结果是 Unity EditMode 47/47、隔离托管 46/46；实体释放钩子当前为 `OnEnd`，业务侧只能通过 `IRecycle` 接口触达池清理。16 项 PlayMode 尚未经过 Unity 编译或运行。Stars 文档只作分析引导，细节以具体源码为准。保留未提交和未跟踪内容，不自动接入角色、网络或 LOD，也不重试已知失败的 Unity 环境路径；按用户下一项明确任务继续工作。

## 未验证项与风险

- PlayMode 的 16 个用例未实际运行，也未经过 Unity 编译；真实 Prefab 绑定、Addressables 同步/异步时序、Bundle 与 Player 未验收。2026-12-08 修改了 PlayMode 文件（`SessionTestEntity` 的结束钩子，当时名 `OnRelease`；`TrackingPrefabResourceView`、`ActiveViewCount` 反射辅助和旧观测调用），仅完成静态核对，未经 Unity 编译。
- 本轮删除 `ResourceManager.LiveInstanceCount` 公开属性并同步仓库 PlayMode 断言，未经 Unity 编译；若其他分支仍有调用，需要按交付凭证或内部 `ResourceRuntime` 状态替代。
- 本轮的托管测试只覆盖逻辑与 View 状态机。真实资源模块的取消语义、实例回收和 `RequestHandle` 行为仍以资源模块自己的测试与 Unity 集成为准。
- `ArrayPool` 的“只按有效数量处理”通过 `Close` 行为覆盖；数组归还本身由代码审查确认，没有为测试新增产品级数组池观察接口。View 关闭快照同样使用租借数组，空工厂不再分配列表。
- 正式场景尚无实体玩法装配；服务器 ID 唯一性仍由协议保证。客户端分配器耗尽只通过反射边界测试，未做真实长跑。
- 已验证 `OnCreate` 内关闭会话的创建回滚，以及 `Close` 中 `OnEnd` 再次创建实体时拒绝创建并继续清理；不能由此概括所有钩子重入均安全。更复杂的重入应针对实际调用路径补充验收。

## 更新本文

- 开始前读项目规则、本文和相关源码，检查 `git status`。当前工作区可能有尚未跟踪的实体文件，保留现有改动。
- 模块契约变化时更新「当前实现」和调用链。已落地的方案移入当前实现，剩余提案保留在「后续分析」。保留尚未确定的决策和它约束的调用点。
- 交接时更新源码基线、实际执行的测试、证据位置和未验证项。保留可在仓库内追溯的文件或符号，完整日志和临时文件留在本地。维护此入口，专题计划仍放在相应主题下并互相链接。
