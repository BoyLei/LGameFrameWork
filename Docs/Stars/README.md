# Stars 设计参考

这里记录 Stars 中值得评估或已经迁入 Project3D 的设计。接手时先从索引找到主题，再按源码入口核对现状。Stars 的实际行为、Project3D 已落地行为、待审阅的迁移方案分别记录。

> 本目录的分析记录只用于接手和分析引导，不能替代具体源码。细节必须重新核对实现、调用方、依赖和工作区，不能把分析建议或简化图当成已实现、已验证的契约。

源码基线为 Stars `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`，本机 checkout 在 `/Users/dl/Code/WorkSpace/Stars`。下文 `Assets/Scripts/...` 路径相对于 Stars 根目录。其他机器使用各自的 Stars checkout，按提交和文件内符号定位。Project3D 对照基于 `5bd4b7c` 的运行时代码。

## 主题索引

| 主题 | Stars 入口 | Project3D 状态 |
| --- | --- | --- |
| [实体与 View 分析交接](entity-and-view-analysis.md) | 实体继承、NPCEntityBase 职责、View 类别、资源与生命周期边界 | 分析引导；已确认方向和暂定事项分别记录，实施状态见实体模块交接 |
| [模块和单例服务](#模块和单例服务) | `Module`、`ServiceModule<T>` | 已落地，按项目启动约定使用 |
| [实体工厂与 View 分离](#实体工厂与-view-分离) | `EntityFactory`、`EntityObject`、`ViewFactory`、`ViewObject` | 基础通用化已实现；最新验证、工作区基线和下一模型接手步骤见[实体模块交接](../Entities/README.md)；Unity 集成尚未验收 |

## 模块和单例服务

Stars 的 `Module` 提供 `Release()`，`ServiceModule<T>` 在首次访问 `Instance` 时创建实例。`CheckSingleton()` 只检查静态实例是否为空。Project3D 已适配这两个基类，全局服务由 `AppMain` 装配和驱动，服务释放内部状态，实例可供下一次初始化复用。

Stars 源码入口是 `Assets/Scripts/StarFramework/Module/Framework/Module.cs` 和同目录的 `ServiceModule.cs`。Project3D 的实现与先前验收记录见 [ServiceModule.cs](../../Assets/LGameFramework/Runtime/Core/ServiceModule.cs) 和 [资源系统交接](../ResourceSystem/next-round.md)。

## 实体工厂与 View 分离

### Stars 的运行方式

`EntityFactory.InstanceEntity<T>()` 按具体类型的全名从 `Recycler` 借出对象，池空时 `new T()`。工厂把对象标记为在用并登记，具体的业务初始化由调用方完成。例如 `GameManager` 为本地召唤物调用 `Create(...)`，再按实体 ID 登记到业务索引。

`ReleaseEntity()` 当场调用具体实体的清理方法，并在清理结束后设置 `IsReleased`。`GameManager.EnterFixLaterFrame()` 先回收实体，再回收简单数据。实体工厂倒序扫描登记列表，把已释放对象移入池。整体关闭时，工厂利用登记列表处理仍在用的对象，并释放空闲库存。

`ViewFactory` 维护实体引用到 `ViewObject` 的映射，按资源路径复用 View。池未命中时异步加载并实例化 Prefab，再建立绑定。解除绑定时立即移除映射、执行 View 清理并隐藏回池。逻辑对象和 View 因此可以分别创建和结束使用，具体实体仍可能直接调用 `ViewFactory`。`SimpleDataFactory` 也采用帧末回池，`DynamicDataFactory` 另外维护动态数据的队列，分别看待这两类数据的生命周期。

| 核对内容 | Stars 源码入口 |
| --- | --- |
| 实体借出、退役、帧末回收和整体关闭 | `Assets/Scripts/StarGame/Game/Entity/Factory/EntityFactory.cs` 的 `InstanceEntity<T>`、`ReleaseEntity`、`ClearReleasedObjects`、`Release` |
| 实体标记、子对象清理 | 同目录 `EntityObject.cs` 的 `InstanceInFactory`、`ReleaseInFactory`、`Release` |
| View 异步加载、绑定与回收 | 同目录 `ViewFactory.cs` 的 `CreateViewAsync`、`SetView`、`ReleaseView`，以及 `ViewObject.cs` |
| 空闲库存实际归属 | 同目录 `Recycler.cs` 的构造函数和 `m_poolIdleObject` 字段 |
| 召唤物创建、逻辑帧末、业务关闭 | `Assets/Scripts/StarGame/Game/GameManager.cs` 的 `CreateLocalEntity` 内召唤物分支、`EnterFixLaterFrame`、`ReleaseGame` |
| 怪物持有特效子实体 | `Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/MonsterEntityBase.cs` 的 `AddFxTriggerForPersion` |

### 适合借鉴的地方

- 逻辑实体可以先参与游戏，再异步获得表现。逻辑件按类型复用，表现按 Prefab 地址复用，适合两边不同的创建和回收成本。
- 可以当场结束业务使用，等当前处理阶段结束才允许托管实例重新借出。这样同一轮尚未退出的代码不会见到对象突然变成另一只怪物。
- 通用借还由工厂负责。普通字段、订阅、技能控制器等业务状态由具体实体或其业务所有者清理。业务确实需要按 ID 查找、退出时批量退役时，才维护当前活动实体索引。

### 源实现的风险

| 源码行为 | 后果和迁移约束 |
| --- | --- |
| `Recycler` 的库存字段是 `static`，每次构造 `Recycler` 都重建同一张表 | 各工厂的空闲库存互相影响。Project3D 沿用现有托管回收工厂和 Prefab 池，各业务只操作自身持有的借出对象。 |
| `EntityObject.Release()` 直接调用子实体的 `Release()` | 通过父实体这条路径清理的子对象没有设置 `IsReleased`，工厂帧末无法识别。若以后引入子实体，每个独立借出的对象都要由所有者走完整归还流程。 |
| 异步 View 回调捕获可复用的实体引用，只检查 `IsReleased` | 旧请求跨帧完成时，实例可能已被借给新实体。Project3D 在退出时取消资源请求，View 回调按待交付记录判断绑定归属。 |
| `InstanceInFactory()` 只复位释放标记，`ClearReleasedObjects()` 每轮扫描全部登记对象 | 具体对象需要明确初始化和清理哪些字段。常规归还利用 Project3D 已有的待归还队列，业务索引按业务需要维护。 |

### Project3D 的接入点

Project3D 的 `RecycleFactory` 按具体 `Type` 复用托管对象；提交归还后由现有 `LateUpdate` 驱动帧末清理及入池。`EntityFactory` 按外部 ID 创建具体派生实体，退役先摘索引并立即执行业务清理，再结束关联表现和处理托管回收。

通用 `ViewObject` 与 `ViewFactory` 是不依赖实体或资源模块的托管生命周期层。具体 `PrefabView` 自行调用资源服务，以资源模块无关的 `IViewResource` 凭证交给工厂统一结束；具体适配方处理 `RequestHandle`、`SpawnedInstance` 与归还，通用工厂不执行资源加载。登记/注销携带借出版本，防止旧生命周期操作污染复借对象。`EntityModelView` 对接 Prefab 上原 `EntityView` 组件，`EntitySession` 只管理实体与主模型的关系；通用 View 可以没有 Entity。

2026-12-07 的 `job-tj_bv8v3` 已完成六项返工及后续登记拒绝分支的源码核对。最新托管测试记录、实际源码基线、关键场景证据和下一模型接手步骤统一维护在 [实体模块交接](../Entities/README.md)；Unity 集成仍未编译/运行。此处不重复维护最新测试计数，避免与模块入口冲突。[首轮迁移记录](entity-view-migration-plan.md#首轮落地与验收)仅保留为历史，不代表当前验证。

## 补充规则

新增设计时先加索引，再按主题记录 Stars 的源码入口与调用链、适用场景、缺陷或限制、Project3D 的取舍与状态。注明实读源码的提交，状态可写「已评估」「待审阅」「已批准待实现」「已落地」「暂缓」。落地后补 Project3D 的实际入口、已完成验收及仍未验证的内容。需要独立评审或派工时，把具体计划放在同目录并链接到对应主题。
