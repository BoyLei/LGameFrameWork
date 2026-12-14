# 实体模块交接

最近交接核对：2026-12-14。本文是实体与通用 View 模块的持续交接入口，后续模型维护同一份文档。[项目协作规则](../../AGENTS.md)

> 此处按本地设计稿整理，未同步运行时代码。Stars 分析文档只用于分析引导；具体细节仍须核对代码、调用方及当前工作区。**托管测试通过不代表 Unity 编译、PlayMode 或真实 Addressables 集成通过。**

## 2026-12-14 视野与实体表现：本轮确定的边界

- **视野外**：只创建逻辑实体，不查询模型地址，不借出 `EntityView` 或 `PrefabView`。逻辑可继续变化。
- **进入视野**：调用 `session.RequestView(entityId)`。会话确认实体活动，通过 `EntityFactory` 按需借出 `EntityView` 并登记。二者共用同一个 ID；每个活动实体同时关联 **0 或 1 个** 表现协调对象。已有在途或已绑定表现时拒绝重复请求。
- **表现选址**：`EntityView` 通过装配时注入的 `EntityViewAddressResolver` 按 ID **同步读取此刻** 的完整模型地址，然后从 `ViewFactory` 借出一个 `PrefabView`、异步装配。地址是本次加载的输入，不是身份。逻辑实体不存资源路径；Session 不传地址，也不判断类型、等级或形态。地址清单和按类型保底可选，不能代替实例选址。
- **退出视野**：`ReleaseView(id)` 先摘关联，再交回工厂，取消在途请求、解绑并归还模型；逻辑实体保留。重新进入时重新查询地址，不复用上次的选择。实体退役用 `TryRelease(id)`。
- **后续**：实体如何驱动已显示的表现、技能变身、事件与订阅等另行设计。本轮不增加这些接口，也不预建全部候选模型。旧版带地址的会话接口不是当前契约。

示例：同一只怪物在视野外从 10 级红色哥布林变成 20 级屎壳郎黄金骷髅怪，进视野时直接加载当前模型。装配示意（`getCurrentAddress` 由表现侧提供，类型为 `Func<long, string>`）：

```csharp
var resolver = new EntityViewAddressResolver(getCurrentAddress);
var sessions = new SessionManager(resources, recycleFactory, resolver);
var aoi = sessions.CreateAoiSession(instanceId);
// 实体已由所属业务创建。进视野才读当前外观。
aoi.RequestView(entityId);
aoi.ReleaseView(entityId); // 只移除表现
aoi.RequestView(entityId); // 重进，再读一次
```

生产场景尚无正式怪物、等级表或模型源。无解析器时允许纯逻辑会话，首次请求表现明确报错，不猜地址。同步选址失败不退役实体；异步失败释放失败的模型，允许重试。

## 2026-12-13 Prefab 根组件改名

`ViewComponent` 改为 [ViewMonoComponent](../../Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs)，脚本 GUID 不变。下方历史记录保留当时名称。`PrefabView.Load` 仍允许无组件的普通 Prefab；`LoadBound` 和地址清单生成器只检查根节点。

## 2026-12-13 工厂接口与业务状态

下一轮接口收敛以[已确认的工厂设计](factory-lifecycle.md#已确认的下一轮设计工厂只暴露创建和释放)为准；下面是现有实现记录。

`FactoryBase.Borrow<T>()` 只向子工厂提供无参借出并将 `IsEnded` 置 false。实体带 ID 和位置创建，由 `EntityFactory` 调用 `Initialize`，成功后登记；没有公开的裸实体借出入口。`ViewFactory` 实现 `IFactory<ViewObject>` 的无参 `Create<T>()`，登记后调用 `Begin`。两个工厂对外都只用 `Release` 归还。会话调用 `TryRelease(id)`，先摘下旧表现，再由 `EntityFactory.Release(entity)` 核实归属并摘索引，调用 `FactoryBase.ReleaseAndRecycle`，最后关闭旧表现。实体清理成功进入正常待回收队列；实体或 View 自身清理抛错则进入原池的隔离队列，View 仍继续释放凭证。两种情况下借用权都已结束（`IsInUse = false`）；只有正常对象帧末校验成功才可复借。基类不接受清理回调、不写异常上下文。详见[创建和释放接口](factory-lifecycle.md#创建和释放接口)。

## 2026-12-13 退役与创建重入

业务不在实体 `OnCreate` / `OnRelease` 里创建实体，配置查询不受影响，[P3D003](recycle-lint.md) 负责静态检查。底层防御测试通过外部回调模拟同 ID 重建，确保新实体只接管自己的表现。View 在创建时自释放，正常重建会得到另一个对象；测试强制复借同一对象时，外层创建也不得返回或回滚下一次借用。顺序与异常边界见[工厂生命周期](factory-lifecycle.md#回调重入)。回归入口：[实体退役 PlayMode](../../Assets/Game/Tests/PlayMode/EntitySessionTests.Retirement.cs) 和 [View 工厂 EditMode](../../Assets/Game/Tests/EditMode/ViewFactoryTests.cs) 中的 `CreateCannotReturnOrRollBackAReborrowedView`。

## 2026-12-12 实体与表现工厂借还状态

当前释放顺序和类图见[工厂生命周期](factory-lifecycle.md)。[Recyclable](../../Assets/LGameFramework/Runtime/Core/Recyclable.cs) 统一保存借用状态，只有回收工厂能写，程序集内部写入权限由 [Roslyn 提交检查](recycle-lint.md) 约束。`IRecycle.IsInUse` 对外只读，默认 false，`Create` 借出时置 true，`Recycle` 提交时立即置 false。业务结束、提交回收和帧末复用是三个不同的时点。

## 2026-12-12 异常上报与 View 凭证边界

- [ExceptionService](../../Assets/LGameFramework/Runtime/Core/ExceptionService.cs) 属于 Framework。宿主在 Unity 主线程最先 `Init()`、最后 `Release()`。默认写入 Unity 日志；启动时可指定一个出口，不附带远程 SDK。上报回调重入不会再次转发，关闭后断开旧回调。服务不改变业务异常传播规则。
- `AppMain` 管理上报、回收、对象池、资源和会话的启动与逆序关闭。初始化失败仍逆序清理并保留原异常。托管回收由框架内部 `RecycleFrameDriver.LateUpdate()` 驱动，游戏程序集不能主动排空 `PendingRecycle`。
- `ViewFactory` 不提供通用池访问器。只有继承 `Recyclable` 并实现 `IViewResource` 的凭证可通过内部 `BorrowResource<T>()` / `RecycleResource<T>()` 借还。`PrefabResourceUsage` 记住原 View 工厂，回调退出后清空引用并归还原池；不另取全局单例。关闭后拒绝借出，允许收尾归还。

## 2026-12-12 业务工厂统一释放契约

- [FactoryBase](../../Assets/LGameFramework/Runtime/Core/FactoryBase.cs) 只管理继承 `FactoryObject` 的对象。`FactoryObject` 继承 `Recyclable` 并实现 [IFactoryObject](../../Assets/LGameFramework/Runtime/Core/IFactoryObject.cs)；接口继承 `IRecycle`，反向不成立。`PrefabResourceUsage` 和 `PrefabRecord` 也继承 `Recyclable`，但不实现 `IFactoryObject`。Prefab 实例与 Mono 组件仍由 ResourceManager 管理。
- **对象清自己的字段。** 具体工厂先摘活动记录，工厂基类将 `IsEnded` 置 true 后调用一次显式接口 `ReleaseInFactory()`。对象再调子类 `OnRelease()`。无论子类是否抛错，`Entity` 在自己的 `finally` 清 ID 和位置，`ViewObject` 在自己的 `finally` 清 `Owner`。详见[回收对象提交检查](recycle-lint.md)。
- **清理失败不阻断后续释放。** 实体清理失败仍关闭退役前摘下的旧表现，不再按 ID 查询；View 清理失败仍尝试所有凭证。只有本对象清理成功才提交回收，关联对象失败不连带丢弃本对象。提交后，帧末 `IRecycle.OnRecycle()` 校验成功才允许复借。
- **同步工厂先收尾，再重抛首个异常。** `EntitySession.TryRelease`、`ViewFactory.Release` 和 `ViewFactory.Close` 保留首个异常的原始堆栈，次级错误交给 `ExceptionService.Instance.Report`。创建失败仍抛原创建异常，回滚错误只报告。会话批量关闭时逐个捕获并记录，不打断其余实体退出。
- **表现与逻辑分开。** `RequestView` 同步失败向业务调用方抛出，调用方在单次表现请求处捕获即可继续处理其他实体。异步失败用回调释放失败的 View，不退役逻辑实体；替换失败保留旧模型，替换成功后旧 View 释放异常只报告，不撤销新绑定。关闭表现时，待替换 View 释放失败也会尝试释放当前 View。

## 2026-12-12 简化 Prefab 表现层

- `PrefabResourceView` 与 `ViewInstance` 合并为 [PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs)，直接继承 `ViewObject`。`EntityView` 保留实体 ID 和换模，`ViewComponent` 保留原 GUID。
- 纯表现调用方通过 `ViewFactory.Create<PrefabView>()`、`SetResources`、`Load` 加载普通 Prefab，并决定何时 `ViewFactory.Release`。实体主模型通过 `LoadBound` 在根节点绑定 `ViewComponent`。
- 绑定位置和完成回调属于单次资源凭证。重载与退出在归还实例前解绑；过期请求的结果由原凭证处理。
- `PrefabResourceUsage` 由现有 `RecycleFactory` 按类型复用。解除绑定、归还实例或取消请求后，凭证等加载入口和交付回调退出才提交帧尾回收。取消后的交付由 `ResourceManager` 的请求版本和取消状态屏蔽。

## 当前实现

实体模块已具备单个业务会话内的创建、查询、主模型表现和退役。`EntitySession` 目前由测试装配，正式启动场景尚未接入实体玩法。服务器实体、AOI、网络同步和角色玩法待设计。

创建入口显式接收最终 ID：正数来自服务器，负数由客户端本地分配，`0` 表示未初始化或已清理。工厂不自增 ID；`ClientEntityIdAllocator` 由业务宿主创建并持有，同一实体索引的全部本地创建共享同一实例。

`Entity` 已改为抽象基类。具体实体通过 `OnCreate` 建立自己的业务状态，通过抽象 `OnRelease` 立即停止本次借出的活动和订阅；`OnRelease` 执行期间仍能读取本次 `EntityId` 和 `Position`（活动索引已先摘除），结束后再清除基础字段。`EntityFactory.Create<TEntity>` 按具体类型借出对象，写入基础 ID 和位置、调用 `OnCreate` 后才登记；初始化失败不会留下索引。会话在创建返回前复核关闭状态：若 `OnCreate` 内关闭了会话，已借出对象会回滚退役，外层创建失败。退役时先摘下旧表现，工厂摘除实体索引并调用 `OnRelease`，基类按清理结果提交回收或隔离异常对象，会话再结束原主模型 View。子类清理失败的实体不归还库存。帧末 `IRecycle.OnRecycle` 只完成剩余托管清理，与退役时的立即业务停止分开。

`ViewObject` 与 `ViewFactory` 提供托管生命周期和凭证管理，按具体类型复用 View。`PrefabView` 使用宿主传入的 `ResourceManager`，登记本次请求凭证，然后发起加载。`Load` 交付普通 Prefab，`LoadBound` 先绑定根节点的 `ViewMonoComponent` 再通知调用方。重载时旧凭证先解绑并归还实例，随后发起新请求。每次借出的生命周期版本和当前凭证身份共同校验回调归属。

```text
外部最终 ID   EntitySession.Create<具体实体> → EntityFactory 校验 ID → 基类写入 ID/位置
              → 具体实体 OnCreate → 按 ID 登记

请求主表现    EntitySession.RequestView(id) → 按需经 EntityFactory 借出 EntityView
              → EntityView.RequestModel → 按 ID 查询此刻地址 → ViewFactory.Create<PrefabView>
              → SetResources → LoadBound → 登记凭证并加载 → 绑定 ViewMonoComponent

请求纯表现    ViewFactory.Create<PrefabView> → SetResources → Load → 交付 GameObject
              → 调用方决定何时 ViewFactory.Release

结束主表现    EntitySession.ReleaseView → EntityFactory.Release(entityView) → EntityView.ReleaseInFactory
              → ViewFactory.Release → 摘活动记录 → ReleaseInFactory → OnRelease 解绑
              → 结束全部资源凭证 → 帧末托管回收；逻辑实体仍可保留

重载具体实例  PrefabView.Load 或 LoadBound → 登记新凭证 → 旧凭证解绑并归还实例
              → 核对新凭证仍有效 → 发起新请求

退役实体      EntityFactory 摘索引 → ReleaseInFactory → Entity.OnRelease 读取本次身份并停止业务
              → 结束主 View → 托管回收；Close 用 ArrayPool 快照批量退役
```

| 入口 | 现有职责与契约 |
| --- | --- |
| [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) | 持有实体工厂、通用 View 工厂和可选地址解析器，维护实体 ID 与 `EntityView` 的关系。提供泛型 `Create`、`TryGet`、`RequestView`、`TryGetView`、`ReleaseView`、`TryRelease` 和 `Close`。`RequestView(id)` 只请求唯一主表现，业务不向会话传地址；`ReleaseView` 结束当前和待替换表现但保留逻辑实体。`Close` 使用 `ArrayPool<long>.Shared` 租借 ID 快照，先复制再退役，按有效数量处理并在 `finally` 归还，重复调用幂等；创建返回前若发现会话已在 `OnCreate` 内关闭，会回滚新实体并抛出关闭异常。 |
| [EntityView](../../Assets/Game/Runtime/Features/Entities/EntityView.cs) · [EntityViewAddressCatalog](../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressCatalog.cs) · [EntityViewFallbackTable](../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewFallbackTable.cs) · [EntityViewAddressResolver](../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressResolver.cs) | `EntityView` 持有单个实体的当前与待替换 View，负责无缝替换、失败保留旧实例和关闭清理。`EntityViewAddressCatalog` 提供可开关的同步地址查询，`EntityViewFallbackTable` 按实体具体类型登记保底地址。`EntityViewAddressResolver` 在进视野时按实例 ID 读取当前主地址并执行可选校验和保底。地址清单由编辑器生成，配置表接入前为空。 |
| [SessionManager](../../Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs) · [PlayerSession](../../Assets/Game/Runtime/Features/Entities/Sessions/PlayerSession.cs) · [AoiSession](../../Assets/Game/Runtime/Features/Entities/Sessions/AoiSession.cs) · [SceneContentSession](../../Assets/Game/Runtime/Features/Entities/Sessions/SceneContentSession.cs) | 会话注册与作用域管理。`SessionManager` 持有常驻 `PlayerSession`，按 `InstanceId` 管理 `AoiSession`，按 `SceneKey` 管理 `SceneContentSession`；提供创建、查询、关闭和跨会话 `TryGetEntity`。只引用宿主共享的 `ResourceManager` 和 `RecycleFactory`，不关闭它们；实体 ID 由调用方保证全局唯一。`AppMain` 已负责装配与关闭，`SceneManager` 和 `AoiRouter` 尚未接入。 |
| [EntityFactory](../../Assets/Game/Runtime/Features/Entities/EntityFactory.cs) · [Entity](../../Assets/Game/Runtime/Features/Entities/Entity.cs) | 按 `Dictionary<long, Entity>` 维护一张会话内的活动索引。`Create<TEntity>` 要求具体类型和公开无参构造；初始化失败或登记失败时由基类结束对象，清理失败则隔离到帧末或关停。`Release` 核实 ID 与引用，摘索引、执行实体清理、成功才提交回收；`OnRelease` 期间保留本次 ID/位置，结束后或异常路径在 `finally` 清除。旧表现由会话独立关闭，工厂不保存其引用。`0` 与重复活动 ID 在借出前拒绝，正负 ID 保持原样。 |
| [ClientEntityIdAllocator](../../Assets/Game/Runtime/Features/Entities/ClientEntityIdAllocator.cs) | 只负责 `Allocate()` 从 `-1` 连续递减分配本地 ID，耗尽时抛出异常且不回绕为 `0` 或正数；不提供重置、回收、接口或全局静态入口。正式玩法暂未接入，由测试宿主按会话共享装配。 |
| [ViewObject](../../Assets/Game/Runtime/Features/Views/ViewObject.cs) · [ViewFactory](../../Assets/Game/Runtime/Features/Views/ViewFactory.cs) · [IViewResource](../../Assets/Game/Runtime/Features/Views/IViewResource.cs) | 纯托管通用层，不引用实体类型、`ResourceManager`、Addressables、`RequestHandle` 或 `SpawnedInstance`。工厂按具体类型借出、登记、结束和复用 View；每次借出递增生命周期版本，登记/注销凭证必须携带并核对捕获版本。结束顺序为：摘活动记录 → `ReleaseInFactory` 使本次借出失效并调用子类 `OnRelease` → 结束全部登记凭证 → 仅在本对象清理成功时提交回收。`Close` 的 View 快照使用 `ArrayPool<ViewObject>` 并在归还时清除引用；凭证登记表摘除后直接消耗，不再逐 View 复制。凭证去重、单个失败不跳过其他凭证；清理中重入登记会被拒绝并立即结束新凭证。 |
| [PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs) | `Load` 支持不挂 `ViewMonoComponent` 的普通 Prefab，`LoadBound` 要求根节点组件并绑定位置。每次请求登记独立凭证，处理同步交付、回调内释放、取消、迟到结果和归还。绑定失败或成功交付空实例时归还凭证并反馈失败。 |
| [ViewMonoComponent](../../Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs) | 挂在 Prefab 上的 MonoBehaviour，由 `PrefabView` 绑定和解绑。保留原脚本 GUID，只处理表现位置和本地绑定状态。 |
| [RecycleFactory](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs) · [资源模块设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#3-请求合并与交付) | 正常托管对象按具体类型复用；自身清理失败的实体和 View 由原池隔离至对应回收批次或关停，清掉队列引用，不尝试复用。正常队列调用对象被动的 `IRecycle.OnRecycle()` 清理后按类型入池，回收失败不入池并继续处理其余对象。资源请求凭证独立于交付结果，取消后静默，有效请求失败时报告异常并交付空值。View 工厂不关闭宿主资源服务，也不建立第二套 GameObject 池。资源与 View 操作在 Unity 主线程执行。 |

## 关系总览

本节图示按 2026-12-12 工作区源码核对。移动同步原型见 [M4 架构图与类图](movement-sync.md#m4-架构图)，目前由 EditMode 场景测试单独装配。

[表现地址与生命周期](entity-view-address-and-swap-handoff.md) · [会话分层](session-architecture.md) · [移动同步](movement-sync.md)

### 运行时架构图

```mermaid
flowchart TD
    Entry["UnityAppEntry"] --> App["AppMain"]
    App -->|"最先启动，最后关闭"| Reports["ExceptionService"]
    App --> SM["SessionManager"]
    App -->|"由 LateUpdate 驱动帧末回收"| RF["RecycleFactory<br/>共享托管对象池"]

    SM --> S["EntitySession<br/>玩家 / AOI / 场景内容"]
    S --> EF["EntityFactory<br/>按 ID 管理活动实体"]
    EF --> E["Entity<br/>逻辑对象"]
    EF --> FB["FactoryBase<br/>通用借出、结束自身和提交回收"]
    FB -->|"借出 / 正常回收 / 异常隔离"| RF

    S -->|"每个实体 ID 关联 0..1"| VS["EntityView<br/>current / pending"]
    EF -->|"按需借还"| VS
    S -->|"每会话一个"| VF["ViewFactory<br/>管理活动 View 和资源凭证"]
    VS -->|"创建和释放"| VF
    VF --> FB

    VS -->|"LoadBound，装配和换模"| EV["PrefabView<br/>纯 C# 表现对象"]
    FX["纯表现发起方"] -->|"借出和释放"| VF
    FX -->|"Load"| EV
    EV -->|"加载与归还"| RM["ResourceManager"]
    RM -->|"交付实例"| GO["Prefab 实例 / GameObject"]
    GO -->|"可挂载"| VC["ViewMonoComponent"]
    EV -->|"绑定、解绑"| VC
```

会话按同一个 `long` ID 对齐 `EntityFactory.activeEntities` 与 `EntitySession.entityViewsById`。`ReleaseView` 只结束表现，`TryRelease` 同时结束实体及其表现。换模时，`pending` 绑定成功后才接管 `current`。

### 核心类图

[实体与表现工厂类图、生命周期流程图](factory-diagrams/factory-diagrams.md) 使用同一份 Mermaid 图源。会话管理、实体与 View 的边界和回调重入约束见[工厂生命周期](factory-lifecycle.md)。

`PrefabResourceUsage` 是 `PrefabView` 的私有嵌套类，持有本次请求、回调和实例，结束后按类型归还共享托管池。`EntityView` 持有实体 ID。`ViewMonoComponent` 接收表现位置并维护本地绑定状态。

### 实体创建

```text
业务 → Session.Create<TEntity>(id, position)
  ├─ EnsureOpen()
  ├─ EntityFactory.Create<TEntity>(id, position)
  │    ├─ 校验 id != 0 且未被占用
  │    ├─ Borrow<TEntity>() → RecycleFactory.Borrow<TEntity>() 借出（池空则 new）
  │    ├─ Entity.Initialize(id, position) → OnCreate()
  │    ├─ activeEntities.Add(id, entity)        登记在 OnCreate 之后
  │    └─ 借出后失败 → 回滚，清理成功才提交回收
  ├─ 复核 isClosed（OnCreate 内可能已关会话）
  │    └─ 已关闭 → EntityFactory.Release 回滚并抛出异常
  └─ 返回实体
```

### 请求主模型

```text
Session.RequestView(id)
  ├─ 检查会话、活动实体及重复请求，读取 entity.Position
  ├─ entityViewsById 查找；首次通过 EntityFactory.Create(entity, ...) 借出并按同一 ID 登记
  ├─ EntityView.RequestModel(position)
  │    ├─ EntityViewAddressResolver.Resolve(entityId, entityType) → 调用当前地址来源，类型仅保底
  │    ├─ ViewFactory.Create<PrefabView>()，先登记 pending
  │    └─ SetResources / LoadBound → 绑定成功才由 HandleBound 把 pending 提升为 current
  └─ PrefabView.LoadBound(address, position, ...)
       ├─ 借出 PrefabResourceUsage（捕获当前 LifecycleVersion）
       ├─ TrackResource(usage, version)    → ViewFactory 登记凭证
       ├─ 重载时解绑并归还上一次实例
       ├─ usage.Start(address)             → ResourceManager 异步加载
       └─ OnSpawned 回调
            ├─ 凭证失效或版本过期？→ 迟到结果直接回收
            └─ 当前凭证装配实例
                 ├─ GetComponent<ViewMonoComponent>()（缺失 → 归还并报失败）
                 └─ ViewMonoComponent.Bind(position) → HandleBound
```

位置由 `EntitySession` 读出，经 `EntityView` 传给 `PrefabView.LoadBound`，由当前凭证交给 `ViewMonoComponent.Bind`。

### 两个结束入口

```text
ReleaseView(id)：只结束表现，逻辑实体保留
  entityViewsById.Remove(id)
  → EntityFactory.Release(entityView) → EntityView.ReleaseInFactory：先释放 pending，再释放 current
  → ViewFactory.Release(view)
       ├─ ViewFactory 核对 Owner 并摘活动记录 → IsEnded = true → ViewObject.ReleaseInFactory
       ├─ OnRelease：PrefabView 解绑 ViewMonoComponent、清空引用
       ├─ ViewObject 在 finally 清除 Owner
       ├─ 逐个尝试释放全部 IViewResource（取消请求或归还实例）
       └─ View 自身清理成功才 Submit；自身清理抛错时已隔离，仍处理凭证

TryRelease(id)：连逻辑实体一起结束，找不到时返回 false
  EntitySession 先摘下旧 EntityView（若有）
  → EntityFactory.Release(entity) 按 ID 和引用摘除实体
  → FactoryBase.ReleaseObject(entity) 置 IsEnded = true
  → Entity.ReleaseInFactory() → OnRelease()，此时仍可读本次 EntityId/Position
  → Entity 在 finally 清零 EntityId/Position
  → 基类按实体清理结果分流：正常 Submit / 异常 Quarantine，均由原池置 IsInUse = false
  → EntitySession 将已摘下的旧表现交回 EntityFactory.Release，不再按 ID 二次查询；实体清理或提交失败也继续
```

`Close()` 使用 `ArrayPool<long>` 复制活动 ID 快照，逐个 `TryRelease`，在 `finally` 中 `views.Close()`；重复调用幂等。

### 帧末回收

```text
RecycleFactory.ProcessPendingRecycles → 异常队列只清除引用，不重试、不复借
正常队列 → Recyclable 显式实现的 IRecycle.OnRecycle()
  ├─ FactoryObject.OnRecycle()       → Entity 和 View 共用已结束校验
  ├─ PrefabResourceUsage.OnRecycle() → 校验已结束且回调已退出后入池
  └─ PrefabRecord.OnRecycle()        → 清空登记和句柄等托管状态
```

View 已结束并断开工厂后，迟到的凭证仍会立即尝试释放，登记返回 `false`。释放异常记录到 Unity 日志。

### 关系边界

| 关系 | 事实 |
| --- | --- |
| 实体与表现 | `EntitySession.entityViewsById` 按 `long` ID 对应，`EntityView` 持有当前与待替换 `PrefabView` |
| 通用层与业务层 | `ViewFactory`／`ViewObject` 管理生命周期。`PrefabView` 依赖 `ResourceManager` 和可选的 `ViewMonoComponent`，实体业务通过 `LoadBound` 发起绑定。 |
| 生命周期版本 | `LifecycleVersion` 区分 View 的每次借出。同一次 View 借出内通过当前 `PrefabResourceUsage` 判断归属；凭证复借后的旧请求交付由 `ResourceManager` 的请求版本和取消状态屏蔽。 |

## 所有权与不可误读的边界

- 业务宿主持有会话和本地 ID 分配器；实体与 View 工厂使用宿主已初始化的共享 `RecycleFactory`，不关闭其他模块共享的服务。资源服务在实体/View 全部结束后再由其宿主关闭。
- 取得工厂对象的业务方在退役前解除长期引用，退役后停止访问。派生类清理自己创建的状态和订阅；不直接调用 `FactoryObject.ReleaseInFactory` 或 `IRecycle.OnRecycle` 绕过工厂的活动索引与资源清理。
- `Entity.OnRelease` 是由 `ReleaseInFactory` 调用的抽象业务钩子；它执行时实体已从索引移除，但仍可读取本次 ID/位置。结束后基础字段清除，帧末才允许托管对象再次借出。实体自己的释放或入池回调失败时不复用该实体；关联 View 仍按自己的释放流程处理。
- `ViewFactory` 管理托管生命周期和 `IViewResource`。`EntityView` 解析主模型地址，`PrefabView` 通过 `ResourceManager` 加载并归还实例。
- 已登记凭证的最终结束责任归 View 工厂；具体适配凭证负责取消请求或归还结果。不要由业务方再次 `Recycle`/`Destroy` 同一份已交托管的实例，也不在 View 工厂另建 GameObject 池。
- `LifecycleVersion` 区分的是 **View 对象的每次借出**，不是每次重载。一次借出内的旧/新加载还要以当前资源使用凭证的身份区分；登记/注销传入发起方捕获的借出版本，不能临时读取复借后的当前版本冒充旧请求。
- `ReleaseView(id)` 只结束主模型，逻辑实体与 ID 保留；`TryRelease(id)` 才同时结束逻辑生命周期。服务器 AOI 离开、客户端暂时不可见、具体模型精度切换不能混为同一操作。
- View 的 Prefab 资源凭证可复用。全链分配尚未做性能验收。

## 与 Stars 的取舍

| 维度 | Stars | Project3D 当前取舍 |
| --- | --- | --- |
| 实体创建 | `InstanceEntity<T>` 按具体类型借出，调用方做初始化并建业务索引。已用于多种本地与远程实体。 | 采用按具体类型借出的泛型入口，但仍用 `long` 活动索引查询；ID 由外部最终决定，服务器和本地共用同一索引。业务参数由具体实体自己的类型化入口接收，不引入万能上下文。 |
| 退役和回收 | `ReleaseInFactory` 当场执行子类清理，逻辑帧末扫描登记列表，再把已释放对象回池。`Recycler` 空闲库存为静态字段，构造时重建。 | 退役立即摘索引并执行 `OnRelease`，清理成功即提交托管归还，再结束旧主 View；清理失败对象不进入库存。`Close` 用共享数组池复制 ID，重复调用安全。 |
| View 加载 | `CreateViewAsync` 接收实体对象。未命中池时，在加载回调中实例化 Prefab，再读取该对象的 `IsReleased`。`InstanceInFactory` 会重置该标记，因此同一个对象被再次借出后，旧回调可能把 View 绑定到下一次使用。 | 通用 View 的生命周期版本独立于实体 ID；具体资源凭证记录请求和实例，回调先校验凭证归属。旧请求被取消或结束后，迟到结果直接回收，不会改变已复借的 View。通用工厂不接收地址，也不执行加载。 |

骨骼挂点的结论：Stars 在导入阶段把骨骼下的 `*_D` 空节点烘进模型 Prefab 的 `ModelOffLineData.BindDummyPos`（`Dictionary<string, Transform>`），运行时 `GetTransformByKey` 只查引用再 `SetParent`。挂点能跟随骨骼，是因为这些节点本身是骨骼的子节点；`Animator` 更新父骨骼后，Unity 逐级更新子节点的世界变换，不需要每帧查找骨头。Project3D 当前没有模型挂点数据；换装或武器挂接需要新增模型侧的挂点组件，并在新模型绑定后按 key 重新挂接。

Stars 的具体类、方法和调用入口见 [Stars 设计参考](../Stars/README.md#实体工厂与-view-分离) 和 [分析引导](../Stars/entity-and-view-analysis.md)。二者记录参考源码与讨论方向；当前交付状态和验证边界统一以本文为准。

## 后续分析（本轮不实施）

- 服务器 AOI 同步、具体角色共性、技能/移动等玩法归属：按 [Stars 分析交接](../Stars/entity-and-view-analysis.md) 的源码入口继续核对，不建立没有实际规则的继承层。
- 表现加载约定：请求先用地址清单校验；主地址和保底地址都不存在时同步抛异常、不创建 View，逻辑实体保留。清单生成器、解析器、按类型保底结构和 `EntityView` 按实例选址已实现；配置开关未接 `AppMain`，配置表和 JSON→二进制清单未实现。
- 客户端距离与可见性策略、模型精度选择及具体切换体验：当前只提供生命周期和自主加载能力；全局 View 调度是已确认的后续需求，但 `EntityViewScheduler` 仍是空骨架，优先级、依赖、每帧预算和取消策略尚未实现。
- 子实体所有权、多业务作用域、Prefab 激活前绑定契约、请求记录池化和整体分配预算，按实际调用需求另行明确。
- 正式启动场景对 `AppMain`、`EntitySession` 和资源服务的装配，以及真实 Prefab/Addressables 集成，仍待接入和验收。
- 逻辑驱动表现的文档入口：
  - [实体与表现驱动设计](entity-view-driving-design.md)：规则、Stars 分析、移动/技能/子弹设计。
  - [实现计划](entity-view-driving-implementation-plan.md)：阶段、文件、测试矩阵和审查检查点。
  - [交接计划](entity-view-driving-handoff.md)：已确认的方向和未决问题。
  三者均为设计/计划，未实施。

上述内容是分析方向，不代表已实现或已经通过运行验收。
