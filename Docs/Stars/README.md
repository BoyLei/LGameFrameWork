# Stars 设计参考

这里记录 Stars 中值得评估或已经迁入 Project3D 的设计。接手时先从索引找到主题，再按源码入口核对现状。Stars 的实际行为、Project3D 已落地行为、待审阅的迁移方案分别记录。

> 本目录的分析记录只用于接手和分析引导，不能替代具体源码。细节必须重新核对实现、调用方、依赖和工作区，不能把分析建议或简化图当成已实现、已验证的契约。

源码基线为 Stars `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`，本机 checkout 在 `/Users/dl/Code/WorkSpace/Stars`。下文 `Assets/Scripts/...` 路径相对于 Stars 根目录。其他机器使用各自的 Stars checkout，按提交和文件内符号定位。Project3D 对照基于 `5bd4b7c` 的运行时代码。

## 主题索引

| 主题 | Stars 入口 | Project3D 状态 |
| --- | --- | --- |
| [实体与 View 分析交接](entity-and-view-analysis.md) | 实体继承、NPCEntityBase 职责、View 类别、资源与生命周期边界 | 分析引导；已确认方向和暂定事项分别记录，实施状态见实体模块交接 |
| [资源路径清单与回退](#资源路径清单与回退) | `AssetsToDefine`、`IsPathContains`、`GetReadPath`、`ViewFactory` 保底参数 | 已核对；Project3D 已有清单/解析器骨架，配置开关和配置表未接 |
| [模型挂点与动态跟随](#模型挂点与动态跟随) | `ModelOffLineData`、`BindDummyPos`、编辑器烘焙 | 已核对；Project3D 未实现 |
| [View 根节点](#view-根节点) | `EntityRoot.RemoveRoot` / `DotRemoveRoot`、`ViewFactory.Init` | 已核对；Project3D 未实现 |
| [模块和单例服务](#模块和单例服务) | `Module`、`ServiceModule<T>` | 已落地，按项目启动约定使用 |
| [实体工厂与 View 分离](#实体工厂与-view-分离) | `EntityFactory`、`EntityObject`、`ViewFactory`、`ViewObject` | 基础通用化已实现；最新验证、工作区基线和下一模型接手步骤见[实体模块交接](../Entities/README.md)；Unity 集成尚未验收 |
| [业务释放与入池](#业务释放与入池) | `IRecyclableObject`、`ReleaseInFactory`、`Recycler.Push` / `Release` | 已核对 Stars 源码；Project3D 的 `OnRecycle` 职责待确认 |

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

`ViewObject` 和 `ViewFactory` 管理托管生命周期。`PrefabView` 调用资源服务，通过 `IViewResource` 向工厂登记凭证，实现请求取消和实例归还。登记和注销核对借出版本。`EntityView` 协调实体主模型和换模，`PrefabView.LoadBound` 绑定通用 `ViewMono`。纯表现可直接借出 `PrefabView` 并调用 `Load`。

2026-12-07 的 `job-tj_bv8v3` 已完成六项返工及后续登记拒绝分支的源码核对。最新托管测试记录、实际源码基线、关键场景证据和下一模型接手步骤统一维护在 [实体模块交接](../Entities/README.md)；Unity 集成仍未编译/运行。此处不重复维护最新测试计数，避免与模块入口冲突。[首轮迁移记录](entity-view-migration-plan.md#首轮落地与验收)仅保留为历史，不代表当前验证。

## 业务释放与入池

Stars `766727b` 的 `IRecyclableObject` 定义在 `Assets/Scripts/StarGame/Game/Entity/Factory/Recycler.cs`，只有 `GetRecycleType()` 和 `Dispose()`。普通 `Recycler.Push()` 读取分组键并入栈。`Recycler.Release()` 清空库存时才对库存对象调用 `Dispose()`，其中 `EntityObject.Dispose()` 为空，`ViewObject.Dispose()` 销毁其 GameObject。具体工厂关闭时也会对仍在用的对象执行最终销毁流程。

- 逻辑实体：`EntityFactory.ReleaseEntity()` → `EntityObject.ReleaseInFactory()` → 子类 `Release()`，成功后标记 `IsReleased`。`AOIEntityObject.Release()` 在此时注销属性监听并清除业务回调。随后 `GameManager.EnterFixLaterFrame()` 调用 `EntityFactory.ClearReleasedObjects()`，把已标记的实体从工厂列表移入库存。
- 表现对象：`ViewFactory.ReleaseView()` 当场摘除实体与 View 的映射，调用子类 `Release()`，停用 GameObject 后直接 `Push()`。`ViewModel.Release()` 在此时归还其持有的模型并清除回调。

Project3D 的 `IRecycle.OnRecycle()` 是额外的入池前回调。`RecycleFactory` 在帧尾处理待回收队列时调用它，关闭时也处理当前队列。Stars 可借鉴的是业务清理和常规入池的职责划分，具体的 Project3D 子类约定仍待确认。

## 资源路径清单与回退

### 全局路径清单

- 编辑器把可加载地址烘成 `AssetsToDefine`，MessagePack 文件位于 `Config/AssetsDefine/AssetsDefine`；字段为 `AnimationPathList`、`RolePathList`、`EffectPathList`，均为 `HashSet<string>`。
- 运行时 `ResourceFormalManager.LoadAssetsDefine()` 同步读取并反序列化；`IsPathContains(path, type)` 把路径转小写后做精确集合查询。未加载时第一次查询会触发加载。
- 因此可以在发起加载前同步判断地址是否存在，查不到时不必进入 Addressables。

### 回退查找

`ResourcesUtli.GetReadPath(path, type, contains)`：

- 先查 `PathMap[type]` 缓存，键是输入路径的哈希；
- 最多循环 10 次，命中即返回；未命中时调用 `GetNewPath`；
- `GetNewPath` 按 `/` 分段：
  1. 倒数第二段不是 `cm` 时，替换成 `cm`；
  2. 已经是 `cm` 时，若倒数第三段不是类型名（`Animation` / `Roles` / `Effects`），删掉该段，路径上浮一层；
  3. 无法继续时返回空串，循环结束；
- 结果写回缓存，同一输入后续不再重复查找。

示例：`Animation/Roles/Monster/PersonMonster/YiJ_XZ_ML/YiJ_XZ_YJ/cm/Idle_01` → `Animation/Roles/Monster/PersonMonster/YiJ_XZ_ML/cm/Idle_01` → `Animation/Roles/Monster/PersonMonster/cm/Idle_01` → ... → `Animation/Roles/cm/Idle_01`。

### 保底 Prefab

旧版 `ViewFactory.CreateView` / `CreateViewAddressables` 接收 `resDefaultPath`：主路径加载结果为空时，用保底路径再走一次 `RecursionLoadGameObject`；两者都为空时返回 null，调用方不创建 View，也不抛异常。当前 `CreateViewAsync` 的签名没有保底参数，保底主要留在旧链路中。Project3D 的约定不同：主地址和保底都不存在时同步抛异常、不加载 View，逻辑实体保留；清单、按类型保底表和解析器已实现，`AppMain` 尚未接校验开关。

源码入口：

- `Assets/Scripts/StarGame/AssetsToDefine.cs`（生成结果的数据结构）、`Assets/Editor/AssetsToData/AssetsToDefine.cs`（编辑器生成侧）
- `Assets/Scripts/StarGame/Service/ResourceManager/ResourceManagerExtend.cs` 的 `LoadAssetsDefine`、`IsPathContains`、`GetRecursionLoadAssetPath`、`RecursionLoadGameObject`
- `Assets/Scripts/StarGame/Utlis/ResourcesUtli.cs` 的 `GetReadPath`、`GetNewPath`
- `Assets/Scripts/StarGame/Game/Entity/Factory/ViewFactory.cs` 的 `CreateViewAddressables`、`InstanceTViewFromAddressablesPrefab`

## 模型挂点与动态跟随

### 烘焙

- 模型预制体根节点上挂 `ModelOffLineData`。编辑器工具 `ResourcePreProcessing`（以及 SkillEditor 的 `ExplorerWindow.BindDummy`）先找模型下的 `Root`，再遍历 `Root` 的子节点：名字精确匹配挂点名，或 `DeepFirstTransList` 深度优先找到第一个同名节点，写入 `BindDummyPos`（`Dictionary<string, Transform>`）。
- 固定挂点名包括：`Hurt_D`、`BackWeapon_D`、`Wing_D`、`HandWeapon_D_L/R`、`WeaponRoot_D_L/R`、`WeaponHurt_D_L/R`、`Root_D`、`Top_D`、`Foot_D_R/L`、`UnitInfo_D`、`Bip001`、`Mouth_D`、`Mouth_D02/D03`，外加 `Root`。
- 字典通过 Odin 的 `UnitySerializationUtility.SerializeUnityObject` 存进 Prefab 序列化数据，随 Prefab 实例复制。

### 运行时

- `ModelOffLineData.GetTransformByKey(key)` 只做字典查询，没有每帧搜索或跟随逻辑。
- 调用方拿到 Transform 后直接 `SetParent(point, false)`；武器、特效、名字板、Timeline 对象都走这个模式。
- 骨骼在动时挂点仍能跟随，原因不是运行时重新找骨头：这些 `*_D` 节点本身就是美术或 AutoBind 工具预先放在对应骨骼下的子节点，`Animator` 驱动父骨骼后，Unity 的 Transform 层级自动更新子节点的世界变换；挂上去的武器只是普通子物体，跟着父节点走。
- 限制：`BindDummyPos` 引用绑定在具体 Prefab 实例上；换模型后必须从新实例的 `ModelOffLineData` 重新取挂点并重新挂接。挂点名不存在时，烘焙阶段就不会写入字典，运行时要按缺失处理。

源码入口：

- `Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`
- `Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`
- `Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`
- `Assets/DevTools/SkillEditor/Scripts/Define/SkillEditorDefine.cs` 的 `HangPoint`
- `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs`、`Assets/Scripts/StarGame/Game/Entity/View/LocalDynamicEntity/Base/ViewLocal.cs`

## View 根节点

- `EntityRoot` 是场景单例，持有两个根：`RemoveRoot`（普通场景实体）和 `DotRemoveRoot`（主玩家、主玩家召唤物等跨场景对象）。
- `GameManager` 调用 `ViewFactory.Init(EntityRoot.Instance.RemoveRoot.transform)` 设置默认挂点；各 CtrlGroup 把自己的 container 挂到 `RemoveRoot` 或 `DotRemoveRoot`。
- `ViewFactory.CreateView...` 优先使用调用方传入的 `parent`，没有时才挂到 `m_viewRoot`。
- Project3D 对照：`EntitySession` 还没有 root 参数，资源服务激活实例时执行 `SetParent(null)`，View 仍是根对象；层级和常驻挂点未接入。

源码入口：`Assets/Scripts/StarGame/SupportManager/EntityRoot.cs`、`Assets/Scripts/StarGame/Game/GameManager.cs` 的 `ViewFactory.Init` 调用、`Assets/Scripts/StarGame/Game/Entity/Factory/ViewFactory.cs` 的 `CreateView...`。

## 补充规则

新增设计时先加索引，再按主题记录 Stars 的源码入口与调用链、适用场景、缺陷或限制、Project3D 的取舍与状态。注明实读源码的提交，状态可写「已评估」「待审阅」「已批准待实现」「已落地」「暂缓」。落地后补 Project3D 的实际入口、已完成验收及仍未验证的内容。需要独立评审或派工时，把具体计划放在同目录并链接到对应主题。

### Stars 查阅与记录约定

- 先读本机 checkout 的源码、调用方和 `Docs`；不要先依赖 `FrameWork/Stars` 下的生成 HTML/TSV，那些只用于快速浏览。
- Stars 自带 `Docs/` 目前只有 `NetworkLayerFlow.md`；实体、视图等细节主要在 `diagrams/` 的生成文档和源码中，读时仍以源码为准。
- 每次查到的 Stars 细节按主题补进本目录：先更新「主题索引」，再写正文；记录源码入口、调用链、限制，以及与 Project3D 的取舍和状态。
- 分析记录不能替代源码和运行验证；状态变化时同步更新，不把「已核对」写成「已落地」。
