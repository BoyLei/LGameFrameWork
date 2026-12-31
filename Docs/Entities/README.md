# 实体模块交接

最近交接核对：2026-12-14。本文是实体与通用 View 模块的持续交接入口，后续模型维护同一份文档。[项目协作规则](../../AGENTS.md)

> 本文记录实际源码入口、已确认契约和现有验证证据。Stars 分析文档只用于分析引导；具体细节仍须核对代码、调用方及当前工作区。**托管测试通过不代表 Unity 编译、PlayMode 或真实 Addressables 集成通过。**

## 2026-12-14 视野与实体表现：本轮确定的边界

- **视野外**：只创建逻辑实体，不查询模型地址，不借出 `EntityView` 或 `PrefabView`。逻辑可继续变化。
- **进入视野**：调用 `session.RequestView(entityId)`。`EntityFactory` 确认实体活动，按需借出 `EntityView` 并用同一个 ID 登记到 `viewsById`。二者共用同一个 ID；每个活动实体同时关联 **0 或 1 个** 表现协调对象。已有在途或已绑定表现时拒绝重复请求。
- **表现选址**：`EntityView` 通过装配时注入的 `EntityViewAddressResolver` 按 ID **同步读取此刻** 的完整模型地址，然后从 `ViewFactory` 借出一个 `PrefabView`、异步装配。地址是本次加载的输入，不是身份。逻辑实体不存资源路径；Session 不传地址，也不判断类型、等级或形态。地址清单和按类型保底可选，不能代替实例选址。
- **退出视野**：`ReleaseView(id)` 由工厂先从 `viewsById` 摘下旧表现，再取消在途请求、解绑并归还模型；逻辑实体保留。重新进入时重新查询地址，不复用上次的选择。实体退役用 `TryRelease(id)`。
- **后续**：实体如何驱动已显示的表现、技能变身、事件与订阅等另行设计。不预建全部候选模型；已确认的模型双槽与挂件契约见下节。下方历史记录中的带地址会话接口不是当前契约。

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

## 主模型双槽、换模与挂件

- Session 只提供 `RequestView(entityId)` 首次显形和生命周期入口。实体 ID 与两张工厂索引不变；已建立的 `EntityView` 通过内部 `RequestModel(position)` 按 ID 读实例此刻的模型地址。变身技能或实体消息如何触发该入口，另行接入。
- 主模型只有 `current` 和 `standby` 两槽，地址仅用于匹配这两个槽。命中当前只更新目标；命中在途备用沿用请求；命中已就绪备用迁挂件并交换两槽。全未命中只在备用槽为空时借 `PrefabView`；否则让该对象原地换地址，由它自行结束旧资源凭证。A → B → A 不重载；请求回 A 后迟到的 B 可留作隐藏备用，不自动切上去。由凭证、当前槽引用和最新目标共同校验回调。新模型真正加载或绑定失败保留当前。
- 主模型在实例交付回调中先隐藏，再在实例根节点获取或添加 `ViewMonoComponent` 并绑定，普通 `PrefabView.Load` 不强制添加。不会修改源 Prefab。 `IsBound` 仅表示位置已绑定，不表示模型正在显示或挂件已经就绪。资源服务当前交付前会激活实例；同一交付回调将备用模型隐藏，不改变资源 API，也不承诺阻止实例脚本短暂收到 `OnEnable`。
- `EntityView` 只持有两个主模型，切换和回收时同步通知表现装配。`EntityPresentation` 独占借用已准备好的武器；共享 `FxPlayer` 持有唯一 FX 表，仅登记实际需要跟随的 FX。模型根可用 `ViewSocketMap` 把稳定的槽点 ID 映射到实际 Transform。模型缺槽点时挂到实例根并按本次装配告警，含实体 ID、模型地址、槽点 ID，不阻止换模。迁挂件后隐藏旧模型，旧模型仍持有资源凭证；切回可重新激活。退出视野或退役先归还挂件，再归还两个主模型。
- 本轮验收边界：两槽命中、A/B/A 缓存、在途回切、失败保留当前、自动补运行时组件、迁同一挂件和根节点回退；不接入技能驱动、视野调度或真实怪物配置。共享 FX 与装配拆分后，五个相关程序集隔离编译通过，四个会话托管用例和二十条模型／FX 替身断言通过。PlayMode 用例只编译，未在 Unity Editor 或真实 Addressables 下运行。

## 2026-12-13 Prefab 根组件改名

`ViewComponent` 改为 [ViewMonoComponent](../../Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs)，脚本 GUID 不变。下方历史记录保留当时名称。`PrefabView.Load` 仍允许无组件的普通 Prefab；`LoadBound` 和地址清单生成器只检查根节点。

## 2026-12-13 工厂接口与业务状态

下一轮接口收敛以[已确认的工厂设计](factory-lifecycle.md#已确认的下一轮设计工厂只暴露创建和释放)为准；下面是现有实现记录。

`FactoryBase.Borrow<T>()` 只向子工厂提供无参借出并将 `IsEnded` 置 false。实体带 ID 和位置创建，由 `EntityFactory` 调用 `Initialize`，成功后登记；没有公开的裸实体借出入口。`ViewFactory` 实现 `IFactory<ViewObject>` 的无参 `Create<T>()`，登记后调用 `Begin`。两个工厂对外都只用 `Release` 归还。会话调用 `TryRelease(id)`，先摘下旧表现，再由 `EntityFactory.Release(entity)` 核实归属并摘索引，调用 `FactoryBase.ReleaseAndRecycle`，最后关闭旧表现。实体清理成功进入正常待回收队列；实体或 View 自身清理抛错则进入原池的隔离队列，View 仍继续释放凭证。两种情况下借用权都已结束（`IsInUse = false`）；只有正常对象帧末校验成功才可复借。基类不接受清理回调、不写异常上下文。详见[创建和释放接口](factory-lifecycle.md#创建和释放接口)。

本次实体异常隔离已静态编译框架、Game 和两个 Game 测试程序集，独立 Mono 下直接运行 17 个定向用例通过；未启动 Unity Editor，待运行 Unity EditMode / PlayMode。上轮的 81/81 和 18/18 是简化前的结果，不能替代本轮行为验收。重点回归：关闭旧表现时实体已提交但不能复借、实体与旧表现同时失败、创建回滚、自释放和同 ID 重建。

## 2026-12-13 退役与创建重入

业务不在实体 `OnCreate` / `OnRelease` 里创建实体，配置查询不受影响，[P3D003](recycle-lint.md#实体钩子创建限制) 负责静态检查。底层防御测试通过外部回调模拟同 ID 重建，确保新实体只接管自己的表现。View 在创建时自释放，正常重建会得到另一个对象；测试强制复借同一对象时，外层创建也不得返回或回滚下一次借用。顺序与异常边界见[工厂生命周期](factory-lifecycle.md#回调重入)。回归入口：[实体退役 PlayMode](../../Assets/Game/Tests/PlayMode/EntitySessionTests.Retirement.cs) 和 [View 工厂 EditMode](../../Assets/Game/Tests/EditMode/ViewFactoryTests.cs) 中的 `CreateCannotReturnOrRollBackAReborrowedView`。

## 2026-12-12 实体与表现工厂借还状态

当前释放顺序和类图见[工厂生命周期](factory-lifecycle.md)。[Recyclable](../../Assets/LGameFramework/Runtime/Core/Recyclable.cs) 统一保存借用状态，只有回收工厂能写，程序集内部写入权限由 [Roslyn 提交检查](recycle-lint.md) 约束。`IRecycle.IsInUse` 对外只读，默认 false，`Create` 借出时置 true，`Recycle` 提交时立即置 false。业务结束、提交回收和帧末复用是三个不同的时点。

## 2026-12-12 异常上报与 View 凭证边界

- [ExceptionService](../../Assets/LGameFramework/Runtime/Core/ExceptionService.cs) 属于 Framework。宿主在 Unity 主线程最先 `Init()`、最后 `Release()`。默认写入 Unity 日志；启动时可指定一个出口，不附带远程 SDK。上报回调重入不会再次转发，关闭后断开旧回调。服务不改变业务异常传播规则。
- `AppMain` 管理上报、回收、对象池、资源和会话的启动与逆序关闭。初始化失败仍逆序清理并保留原异常。托管回收由框架内部 `RecycleFrameDriver.LateUpdate()` 驱动，游戏程序集不能主动排空 `PendingRecycle`。
- `ViewFactory` 不提供通用池访问器。只有继承 `Recyclable` 并实现 `IViewResource` 的凭证可通过内部 `BorrowResource<T>()` / `RecycleResource<T>()` 借还。`PrefabResourceUsage` 记住原 View 工厂，回调退出后清空引用并归还原池；不另取全局单例。关闭后拒绝借出，允许收尾归还。
- 19:41 编辑器复验：7 组 EditMode 共 66/66 通过（异常服务 4、启动与配置 10、实体工厂 17、View 工厂 19、实体会话 8、会话管理 4、地址解析 4），无失败或跳过。覆盖帧末和关闭期间上报、回调重入和失败、两个池的借还隔离。PlayMode 测试程序集编译通过，未运行 PlayMode 或 Player。

## 2026-12-12 业务工厂统一释放契约

- [FactoryBase](../../Assets/LGameFramework/Runtime/Core/FactoryBase.cs) 只管理继承 `FactoryObject` 的对象。`FactoryObject` 继承 `Recyclable` 并实现 [IFactoryObject](../../Assets/LGameFramework/Runtime/Core/IFactoryObject.cs)；接口继承 `IRecycle`，反向不成立。`PrefabResourceUsage` 和 `PrefabRecord` 也继承 `Recyclable`，但不实现 `IFactoryObject`。Prefab 实例与 Mono 组件仍由 ResourceManager 管理。
- **对象清自己的字段。** 具体工厂先摘活动记录，工厂基类将 `IsEnded` 置 true 后调用一次显式接口 `ReleaseInFactory()`。对象再调子类 `OnRelease()`。无论子类是否抛错，`Entity` 在自己的 `finally` 清 ID 和位置，`ViewObject` 在自己的 `finally` 清 `Owner`。详见[回收对象提交检查](recycle-lint.md)。
- **清理失败不阻断后续释放。** 实体清理失败仍关闭退役前摘下的旧表现，不再按 ID 查询；View 清理失败仍尝试所有凭证。只有本对象清理成功才提交回收，关联对象失败不连带丢弃本对象。提交后，帧末 `IRecycle.OnRecycle()` 校验成功才允许复借。
- **同步工厂先收尾，再重抛首个异常。** `EntitySession.TryRelease`、`ViewFactory.Release` 和 `ViewFactory.Close` 保留首个异常的原始堆栈，次级错误交给 `ExceptionService.Instance.Report`。创建失败仍抛原创建异常，回滚错误只报告。会话批量关闭时逐个捕获并记录，不打断其余实体退出。
- **表现与逻辑分开。** `RequestView` 同步失败向业务调用方抛出，调用方在单次表现请求处捕获即可继续处理其他实体。异步失败用回调释放失败的 View，不退役逻辑实体；替换失败保留旧模型，替换成功后旧 View 释放异常只报告，不撤销新绑定。关闭表现时，待替换 View 释放失败也会尝试释放当前 View。

### 本轮验收（2026-12-12 19:23，Unity 2022.3.62f3c1）

- 已打开的 Project3D 编辑器重新编译后，通过 `Tools/run_unity_tests.sh LGame.Game.Tests.<测试类>` 顺序运行 5 组 EditMode，50/50 通过，无失败或跳过。请求 ID：`EntityFactoryTests` 17 项（1797074590-64330），`ViewFactoryTests` 17 项（1797074592-64363），`EntitySessionLifecycleTests` 8 项（1797074593-64381），`SessionManagerTests` 4 项（1797074596-64402），`EntityViewAddressTests` 4 项（1797074597-64421）。
- 回收规则检查 5 类、36 个成员项，32 项检查、4 项保留原例外，0 诊断、0 自动修改。执行 `python3 Tools/RecycleLint/test_recycle_lint.py` 后，生产源码副本中 10 处人为漏清全部被拒绝。
- 另用隔离托管环境复跑上述 50 项，追加 4 项可控回调测试，合计 54/54。追加场景：首次加载失败重试、替换失败保留旧表现、旧实例归还异常不撤销新绑定、待替换与当前实例双失败仍完成两次清理。此处使用 Unity 和资源替身，不等同于实际 PlayMode。本轮未运行真实 Addressables、PlayMode 或 Player 测试。

## 2026-12-12 简化 Prefab 表现层

- `PrefabResourceView` 与 `ViewInstance` 合并为 [PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs)，直接继承 `ViewObject`。`EntityView` 保留实体 ID 和换模，`ViewComponent` 保留原 GUID。
- 纯表现调用方通过 `ViewFactory.Create<PrefabView>()`、`SetResources`、`Load` 加载普通 Prefab，并决定何时 `ViewFactory.Release`。实体主模型通过 `LoadBound` 在根节点绑定 `ViewComponent`。
- 绑定位置和完成回调属于单次资源凭证。重载与退出在归还实例前解绑；过期请求的结果由原凭证处理。
- `PrefabResourceUsage` 由现有 `RecycleFactory` 按类型复用。解除绑定、归还实例或取消请求后，凭证等加载入口和交付回调退出才提交帧尾回收。取消后的交付由 `ResourceManager` 的请求版本和取消状态屏蔽。
- HYF 定向验证：合并表现类时 EditMode 25 项通过。凭证池化后 `ViewFactoryTests` 13 项、`EntitySessionTests` PlayMode 21 项通过，覆盖凭证复借后的旧加载，以及就绪回调内释放并重入帧尾回收。

## 2026-12-12 命名调整：EntityViewSet → EntityView；纯 C# EntityView → ViewInstance

- `EntityViewSet` 改名为 [EntityView](../../Assets/Game/Runtime/Features/Entities/EntityView.cs)，继续作为单实体表现集合（current/pending），与 `Entity` 形成逻辑/表现配对。
- 当时的纯 C# `EntityView` 改名为 `ViewInstance`，后来合并进 `PrefabView`。
- `EntityViewBinding`、`EntityViewAddressCatalog` / `FallbackTable` / `Resolver`、`EntityViewScheduler` 名称未变。
- 仅改名：`EntitySession`、PlayMode 测试和文档引用同步更新，未改变加载、换装、失败保留和资源所有权语义。

## 2026-12-11 EntityView 与通用 Prefab 组件分离

- `EntityViewInstance` 改名为纯 C# `EntityView`（2026-12-12 起改名 `ViewInstance`），仍继承 `PrefabResourceView`；`EntityId`、`EntityViewBinding` 和绑定回调保留在控制器内。
- MonoBehaviour `EntityView` 移到 [Views/ViewMonoComponent.cs](../../Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs) 并改名为通用 `ViewComponent`；原 GUID `2c38bb5a131e4b7f8d5a9805c62a17e6` 仍属于该 MonoBehaviour。组件只保留 `Bind(Vector3 position)`、`Unbind()` 和本地 `IsBound`，不持有实体 ID、`EntityViewBinding` 或 `OwnerId`。
- 调用链保持 `EntitySession → EntityViewSet → ViewFactory.Create<EntityView> → PrefabResourceView → EntityView.OnInstanceReady → instance.GetComponent<ViewComponent>()`；`ViewObject`、`ViewFactory`、`SetResources` 和资源凭证语义未变。
- 本次未启动 Unity、未运行 EditMode/PlayMode；由 HYF 单独执行。历史章节中的旧类型名保留为当时记录。

## 2026-12-10 地址清单、无缝替换与命名调整

- `EntityModelView` 改名为 `EntityViewInstance`；新增 `EntityViewSet`（2026-12-12 起改名 `EntityView`）作为单实体的表现集合。`EntitySession` 的私有 `mainViews` 改为 `viewSets`，Session 只维护实体 ID 到集合的关系，换装由集合处理。
- 新增 `ReplaceView` 与 `TryGetView`。`ReplaceView` 先加载新实例，新实例完成绑定后才解绑并归还旧实例；新实例失败时保留旧实例。`RequestView` 仍保持“只能创建一次”的语义。
- 新增地址清单与保底结构：`EntityViewAddressCatalog`、`EntityViewFallbackTable`、`EntityViewAddressResolver`。地址清单由编辑器生成 C# 静态集合（菜单 `Tools/Entities/Rebuild View Address Catalog`），后续再改 JSON → 二进制；保底地址按实体具体类型登记，后续由配置表填充。
- 解析器为 null 时关闭地址校验；主地址和保底地址都不可用时，在创建 View 之前同步抛异常，逻辑实体保留。当前 Addressables 设置不存在时生成空清单，`AppMain` 尚未接校验开关。
- 未实现：配置表、JSON/二进制清单、武器/骨骼挂接、调度器。新增的无缝替换 PlayMode 用例尚未运行；本机 EditMode 定向 `EntityViewAddressTests` 4/4、`SessionManagerTests` 4/4、`EntitySessionLifecycleTests` 8/8、`ViewFactoryTests` 12/12 通过，0 失败、0 跳过。
- 方向确认：AOI 实体生命周期由服务器控制，不随 Unity 场景；SceneManager 只关闭 `SceneContentSession`；Player/AOI 的 View 使用常驻根节点，SceneContent 使用场景根。根节点、层级切换和 `DontDestroyOnLoad` 尚未实现。
- 2026-12-10 20:22 修正 `LGame.Game.Tests.PlayMode.asmdef` 的 `includePlatforms`（`Editor` → 空），Unity 编译通过；hyf 正在隔离工程重跑 PlayMode `EntitySessionTests`，结果待回传。
- 详细接手入口：[实体表现地址与换装交接](entity-view-address-and-swap-handoff.md)。

## 2026-12-09 生命周期表面简化与回收命名统一

- `Entity.OnRelease` 改名为 `Entity.OnEnd`，与 `ViewObject.OnEnd` 对齐；`End`、退役顺序、幂等和帧末回收均未改变。
- `Entity` 与 `ViewObject` 的池清理方法改为显式接口实现 `void IRecycle.OnRecycle()`，业务侧不再可见或可直接调用；`RecycleFactory` 仍通过 `IRecycle` 调用。已核对生产代码与测试没有直接调用该接口方法。
- 回收链路区分主动与被动：`RecycleFactory.Recycle(item)` 是工厂主动提交入口，`ProcessPendingRecycles` 在帧末调用工厂内部 `RecycleItem` 主动回收，对象只收到被动的 `IRecycle.OnRecycle()` 清理回调；`RecycleFactory.Release()`（服务关闭）和业务侧 `ViewFactory.Release` / `EntitySession.ReleaseView` 保持不变。
- 当时工厂的内部退役入口已于 2026-12-13 并入 `EntityFactory.Release(Entity)`，业务通过会话的 `TryRelease(id)` 一并关闭旧表现。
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
- 保留 `ViewObject.IsEnded`（`PrefabResourceView`、`EntityViewInstance` 生产调用）、`EntityFactory.ActiveCount`（`EntitySession.Close` 租借快照使用）、`EntityView` 身份/绑定（组件业务输入输出契约）和 `ResourceManager` 配置只读属性。`ResourceService(IResourceBackend)` 有生产无参构造器调用，不属于仅测试入口；`IResourceBackend` 有生产实现。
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

结束主表现    EntitySession.ReleaseView → EntityFactory.ReleaseView(id) → EntityView.ReleaseInFactory
              → ViewFactory.Release → 摘活动记录 → ReleaseInFactory → OnRelease 解绑
              → 结束全部资源凭证 → 帧末托管回收；逻辑实体仍可保留

重载具体实例  PrefabView.Load 或 LoadBound → 登记新凭证 → 旧凭证解绑并归还实例
              → 核对新凭证仍有效 → 发起新请求

退役实体      EntityFactory 摘索引 → ReleaseInFactory → Entity.OnRelease 读取本次身份并停止业务
              → 结束主 View → 托管回收；Close 用 ArrayPool 快照批量退役
```

| 入口 | 现有职责与契约 |
| --- | --- |
| [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) | 持有实体工厂、通用 View 工厂和可选地址解析器，负责请求和结束入口；ID 与 `EntityView` 的关系由实体工厂维护。提供泛型 `Create`、`TryGet`、`RequestView`、`TryGetView`、`ReleaseView`、`TryRelease` 和 `Close`。`RequestView(id)` 只请求唯一主表现，业务不向会话传地址；`ReleaseView` 结束当前和待替换表现但保留逻辑实体。`Close` 使用 `ArrayPool<long>.Shared` 租借 ID 快照，先复制再退役，按有效数量处理并在 `finally` 归还，重复调用幂等；创建返回前若发现会话已在 `OnCreate` 内关闭，会回滚新实体并抛出关闭异常。 |
| [EntityView](../../Assets/Game/Runtime/Features/Entities/EntityView.cs) · [EntityViewAddressCatalog](../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressCatalog.cs) · [EntityViewFallbackTable](../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewFallbackTable.cs) · [EntityViewAddressResolver](../../Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressResolver.cs) | `EntityView` 持有单个实体的当前与待替换 View，负责无缝替换、失败保留旧实例和关闭清理。`EntityViewAddressCatalog` 提供可开关的同步地址查询，`EntityViewFallbackTable` 按实体具体类型登记保底地址。`EntityViewAddressResolver` 在进视野时按实例 ID 读取当前主地址并执行可选校验和保底。地址清单由编辑器生成，配置表接入前为空。 |
| [SessionManager](../../Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs) · [PlayerSession](../../Assets/Game/Runtime/Features/Entities/Sessions/PlayerSession.cs) · [AoiSession](../../Assets/Game/Runtime/Features/Entities/Sessions/AoiSession.cs) · [SceneContentSession](../../Assets/Game/Runtime/Features/Entities/Sessions/SceneContentSession.cs) | 会话注册与作用域管理。`SessionManager` 持有常驻 `PlayerSession`，按 `InstanceId` 管理 `AoiSession`，按 `SceneKey` 管理 `SceneContentSession`；提供创建、查询、关闭和跨会话 `TryGetEntity`。只引用宿主共享的 `ResourceManager` 和 `RecycleFactory`，不关闭它们；实体 ID 由调用方保证全局唯一。`AppMain` 已负责装配与关闭，`SceneManager` 和 `AoiRouter` 尚未接入。 |
| [EntityFactory](../../Assets/Game/Runtime/Features/Entities/EntityFactory.cs) · [Entity](../../Assets/Game/Runtime/Features/Entities/Entity.cs) | 按 `Dictionary<long, Entity>` 维护一张会话内的活动索引。`Create<TEntity>` 要求具体类型和公开无参构造；初始化失败或登记失败时由基类结束对象，清理失败则隔离到帧末或关停。`Release` 核实 ID 与引用，摘索引、执行实体清理、成功才提交回收；`OnRelease` 期间保留本次 ID/位置，结束后或异常路径在 `finally` 清除。旧表现由会话独立关闭，工厂不保存其引用。`0` 与重复活动 ID 在借出前拒绝，正负 ID 保持原样。 |
| [ClientEntityIdAllocator](../../Assets/Game/Runtime/Features/Entities/ClientEntityIdAllocator.cs) | 只负责 `Allocate()` 从 `-1` 连续递减分配本地 ID，耗尽时抛出异常且不回绕为 `0` 或正数；不提供重置、回收、接口或全局静态入口。正式玩法暂未接入，由测试宿主按会话共享装配。 |
| [ViewObject](../../Assets/Game/Runtime/Features/Views/ViewObject.cs) · [ViewFactory](../../Assets/Game/Runtime/Features/Views/ViewFactory.cs) · [IViewResource](../../Assets/Game/Runtime/Features/Views/IViewResource.cs) | 纯托管通用层，不引用实体类型、`ResourceManager`、Addressables、`RequestHandle` 或 `SpawnedInstance`。工厂按具体类型借出、登记、结束和复用 View；每次借出递增生命周期版本，登记/注销凭证必须携带并核对捕获版本。结束顺序为：摘活动记录 → `ReleaseInFactory` 使本次借出失效并调用子类 `OnRelease` → 结束全部登记凭证 → 仅在本对象清理成功时提交回收。`Close` 的 View 快照使用 `ArrayPool<ViewObject>` 并在归还时清除引用；凭证登记表摘除后直接消耗，不再逐 View 复制。凭证去重、单个失败不跳过其他凭证；清理中重入登记会被拒绝并立即结束新凭证。 |
| [PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs) | `Load` 支持不挂 `ViewMonoComponent` 的普通 Prefab，`LoadBound` 在实例根获取或添加组件并绑定位置。每次请求登记独立凭证，处理同步交付、回调内释放、取消、迟到结果和归还。绑定失败或成功交付空实例时归还凭证并反馈失败。 |
| [ViewMonoComponent](../../Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs) | 挂在 Prefab 上的 MonoBehaviour，由 `PrefabView` 绑定和解绑。保留原脚本 GUID，只处理表现位置和本地绑定状态。 |
| [RecycleFactory](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs) · [资源模块设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md#3-请求合并与交付) | 正常托管对象按具体类型复用；自身清理失败的实体和 View 由原池隔离至对应回收批次或关停，清掉队列引用，不尝试复用。正常队列调用对象被动的 `IRecycle.OnRecycle()` 清理后按类型入池，回收失败不入池并继续处理其余对象。资源请求凭证独立于交付结果，取消后静默，有效请求失败时报告异常并交付空值。View 工厂不关闭宿主资源服务，也不建立第二套 GameObject 池。资源与 View 操作在 Unity 主线程执行。 |

## 关系总览

本节图示描述统一工厂活动登记。移动同步原型见 [M4 架构图与类图](movement-sync.md#m4-架构图)，目前由 EditMode 场景测试单独装配。

### 运行时架构图

```mermaid
flowchart TD
    Entry["UnityAppEntry"] --> App["AppMain"]
    App -->|"最先启动，最后关闭"| Reports["ExceptionService"]
    App --> SM["SessionManager"]
    App -->|"由 LateUpdate 驱动帧末回收"| RF["RecycleFactory<br/>共享托管对象池"]

    SM --> S["EntitySession<br/>玩家 / AOI / 场景内容"]
    S --> EF["EntityFactory"]
    EF -->|"entitiesById：每 ID 一个"| E["Entity<br/>逻辑对象"]
    EF --> FB["FactoryBase<br/>通用借出、结束自身和提交回收"]
    FB -->|"借出 / 正常回收 / 异常隔离"| RF

    EF -->|"viewsById：每 ID 0..1，按需借还"| VS["EntityView<br/>current / standby"]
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

`EntityFactory` 在 `entitiesById`、`viewsById` 两张私有表按同一 `long` ID 分别登记；Session 不持有表现表。`ReleaseView` 只结束表现，`TryRelease` 同时结束实体及其表现。换模时，只有已绑定且匹配最新目标的 `standby` 才接管显示，旧 `current` 隐藏后成为备用。

### 核心类图

[装备与跟随 FX 设计流程及类图](factory-diagrams/factory-diagrams.md#装备跟随特效与换模流程)：同一运行上下文共享一个播放器，区分跟随宿主和施法者，挂点迁移不转移资源所有权。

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
  │    ├─ entitiesById.Add(id, entity)         登记在 OnCreate 之后
  │    └─ 借出后失败 → 回滚，清理成功才提交回收
  ├─ 复核 isClosed（OnCreate 内可能已关会话）
  │    └─ 已关闭 → EntityFactory.Release 回滚并抛出异常
  └─ 返回实体
```

### 请求主模型

```text
Session.RequestView(id)
  ├─ 检查会话，通过 EntityFactory 确认实体活动并获取唯一 EntityView
  ├─ 首次请求才在 viewsById 中登记 EntityView；拒绝重复请求，读取 entity.Position
  ├─ EntityView.RequestModel(position)
  │    ├─ EntityViewAddressResolver.Resolve(entityId, entityType) → 调用当前地址来源，类型仅保底
  │    ├─ ViewFactory.Create<PrefabView>()，先登记 standby
  │    └─ SetResources / LoadBound → 绑定成功才检查目标路径，迁挂件并交换两槽
  └─ PrefabView.LoadBound(address, position, ...)
       ├─ 借出 PrefabResourceUsage（捕获当前 LifecycleVersion）
       ├─ TrackResource(usage, version)    → ViewFactory 登记凭证
       ├─ 重载时解绑并归还上一次实例
       ├─ usage.Start(address)             → ResourceManager 异步加载
       └─ OnSpawned 回调
            ├─ 凭证失效或版本过期？→ 迟到结果直接回收
            └─ 当前凭证装配实例
                 ├─ GetComponent 或 AddComponent<ViewMonoComponent>()（仅实例）
                 └─ ViewMonoComponent.Bind(position) → HandleBound
```

位置由 `EntitySession` 读出，经 `EntityView` 传给 `PrefabView.LoadBound`，由当前凭证交给 `ViewMonoComponent.Bind`。

### 两个结束入口

```text
ReleaseView(id)：只结束表现，逻辑实体保留
  EntityFactory.ReleaseView(id) 从 viewsById 摘下旧表现
  → EntityView.ReleaseInFactory：先释放挂件，再释放 standby 与 current
  → ViewFactory.Release(view)
       ├─ ViewFactory 核对 Owner 并摘活动记录 → IsEnded = true → ViewObject.ReleaseInFactory
       ├─ OnRelease：PrefabView 解绑 ViewMonoComponent、清空引用
       ├─ ViewObject 在 finally 清除 Owner
       ├─ 逐个尝试释放全部 IViewResource（取消请求或归还实例）
       └─ View 自身清理成功才 Submit；自身清理抛错时已隔离，仍处理凭证

TryRelease(id)：连逻辑实体一起结束，找不到时返回 false
  EntityFactory.Release(entity) 按 ID 和引用摘下两张表的旧记录
  → FactoryBase.ReleaseObject(entity) 置 IsEnded = true
  → Entity.ReleaseInFactory() → OnRelease()，此时仍可读本次 EntityId/Position
  → Entity 在 finally 清零 EntityId/Position
  → 基类按实体清理结果分流：正常 Submit / 异常 Quarantine，均由原池置 IsInUse = false
  → 工厂按已摘下的旧引用关闭表现，不再按 ID 二次查询；实体清理或提交失败也继续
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
| 实体与表现 | 由 `EntityFactory` 的两张私有表按同一个 `long` ID 分别登记，`EntityView` 只持有当前和备用主模型；武器归表现装配，特效归共享 FxPlayer |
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

## 生产区测试污染审查（2026-12-08）

审查范围：`Assets/Game/Runtime`、`Assets/LGameFramework/Runtime`、`Assets/LGameFramework/Editor`、`Assets/LGameFramework/AddressableResources-Source`，以及程序集定义和构建边界。按调用方证据判断，不只看 `Test` 关键字。

本节为当时记录。当前 PlayMode 用普通 Prefab 的就绪回调和资源池复借验证交付与归还，组件状态由测试侧读取。

| 候选 | 证据与分类 | 处理 |
| --- | --- | --- |
| `ResourceManager.LiveInstanceCount`（public） | 只被 PlayMode 用例读取；内部 `ResourceRuntime.LiveInstanceCount` 仍被 `Release` 与预算扫描使用 | 删除公开观察探针；PlayMode 用例改为断言服务释放后交付凭证的 `GameObject` 已不可访问 |
| `LGameFramework.Runtime.Core` 的 `InternalsVisibleTo` | Editor 测试使用 `internal IResourceBackend` 与 `ResourceService(IResourceBackend)` 注入替身后端，跨程序集无法移除 | 在 `AssemblyInfo.cs` 就地标记测试专用，写明用途、隔离和保留原因 |
| `PrefabResourceView.HasInstance`、`PrefabResourceUsage.HasInstance`、`ViewFactory.ActiveCount` | 无生产读取，仅测试观察实例交付和活动 View 数量；内部 `hasInstance` 字段与 `activeViews` 集合仍是生产状态 | 删除公开观测出口；测试改用派生 View 的既有钩子和测试文件局部反射，不新增 Runtime 入口 |
| `ViewObject.IsEnded` | `PrefabResourceView`、`ViewInstance` 生产调用 | 保留，不重复前轮误删 |
| `EntityFactory.ActiveCount` | `EntitySession.Close` 按活动实体数量租借 ID 快照 | 保留，生产实际使用 |
| `ViewComponent.IsBound` | `ViewInstance` 通过 `Bind`/`Unbind` 驱动；组件只提供本地绑定状态，实体身份保留在纯 C# `ViewInstance` | 保留；PlayMode 测试通过测试侧重反射观察，不作为新增 Runtime 入口 |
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
| 退役和回收 | `ReleaseInFactory` 当场执行子类清理，逻辑帧末扫描登记列表，再把已释放对象回池。`Recycler` 空闲库存为静态字段，构造时重建。 | 退役立即摘索引并执行 `OnRelease`，清理成功即提交托管归还，再结束旧主 View；清理失败对象不进入库存。`Close` 用共享数组池复制 ID，重复调用安全。 |
| View 加载 | `CreateViewAsync` 接收实体对象。未命中池时，在加载回调中实例化 Prefab，再读取该对象的 `IsReleased`。`InstanceInFactory` 会重置该标记，因此同一个对象被再次借出后，旧回调可能把 View 绑定到下一次使用。 | 通用 View 的生命周期版本独立于实体 ID；具体资源凭证记录请求和实例，回调先校验凭证归属。旧请求被取消或结束后，迟到结果直接回收，不会改变已复借的 View。通用工厂不接收地址，也不执行加载。 |

骨骼挂点的结论：Stars 在导入阶段把骨骼下的 `*_D` 空节点烘进模型 Prefab 的 `ModelOffLineData.BindDummyPos`（`Dictionary<string, Transform>`），运行时 `GetTransformByKey` 只查引用再 `SetParent`。挂点能跟随骨骼，是因为这些节点本身是骨骼的子节点；`Animator` 更新父骨骼后，Unity 逐级更新子节点的世界变换，不需要每帧查找骨头。Project3D 的 `ViewSocketMap` 提供同类映射；正式模型与配装数据尚未接入。

Stars 的具体类、方法和调用入口见 [Stars 设计参考](../Stars/README.md#实体工厂与-view-分离) 和 [分析引导](../Stars/entity-and-view-analysis.md)。二者记录参考源码与讨论方向；当前交付状态和验证边界统一以本文为准。

## 本轮已实施的授权范围（2026-12-07）

- 保留外部最终 ID、正负范围、`0` 与重复活动 ID 校验，保留 `RecycleFactory` 与 `ObjectPool` 的职责和组合关系。`Entity` 已抽象化，实体工厂按具体派生类型创建和复用，已用测试覆盖两层和多层派生；产品源码没有新增空角色或空实体。
- 创建成功且子类初始化完成后才登记；初始化失败不留下索引，清理失败对象不回到库存。创建返回前复核会话是否在 `OnCreate` 内关闭，关闭则回滚并失败。退役立即摘索引、在 `OnRelease` 期间保留本次身份、结束后清理字段，再结束关联主 View 并处理托管归还。`Close` 使用 `ArrayPool<long>` 快照，只处理有效数量，并在 `finally` 归还。
- 新增纯托管 `ViewObject`/`ViewFactory` 和最小 `IViewResource`。工厂接管登记凭证的最终清理；支持无实体 View、按具体类型复用、生命周期版本隔离和清理重入拒绝。登记/注销必须携带发起请求时捕获的版本，复借后旧版本登记会被拒绝并结束来迟凭证。
- `PrefabResourceView` 自行使用宿主传入的资源服务并发起后续不同地址加载，每次重载先通过实例结束钩子解绑并归还上次使用；凭证登记被拒绝时显式失败并清空地址，成功交付但实例为空时也归还凭证。`ViewInstance` 对接通用 `ViewComponent`，只在即将归还的当前实例上解绑一次；`EntitySession` 维护 ID 与主模型 View，提供 `ReleaseView` 保留实体的入口。
- 旧 `EntityViewFactory` 已移除，没有保留纯转发兼容层。原 `EntityView` 与 `EntityViewBinding` 的类型、文件和 GUID 未改变。
- 未实施：AOI/服务器同步基类、具体角色共性、Hero/Monster/Npc/Effect/Icon 空层、网络接入、距离与 LOD 策略、Pending/Bound 池化和全链零 GC 优化。`EntityViewBinding` 目前保持 readonly struct；Appearance/可变外观快照方案暂不引入，只有后续确实需要持续推送运行时状态时再单独评估，不把绑定结构改为 class 作为当前待办。

## 后续分析（本轮不实施）

- 服务器 AOI 同步、具体角色共性、技能/移动等玩法归属：按 [Stars 分析交接](../Stars/entity-and-view-analysis.md) 的源码入口继续核对，不建立没有实际规则的继承层。
- 表现加载约定：请求先用地址清单校验；主地址和保底地址都不存在时同步抛异常、不创建 View，逻辑实体保留。清单生成器、解析器、按类型保底结构和 `EntityView` 按实例选址已实现；配置开关未接 `AppMain`，配置表和 JSON→二进制清单未实现。
- 客户端距离与可见性策略、模型精度选择及具体切换体验：当前只提供生命周期和自主加载能力；全局 View 调度是已确认的后续需求，但 `EntityViewScheduler` 仍是空骨架，优先级、依赖、每帧预算和取消策略尚未实现。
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
| 实体 `OnCreate` 内关闭会话 | 外层创建失败，不残留索引，`OnRelease` 恰好一次 | `EntitySessionLifecycleTests.CreateRollsBackWhenOnCreateClosesTheSession`。 |
| View 已释放、帧末回收并复借，旧版本再登记凭证 | 拒绝登记并结束旧凭证，不影响新生命周期与新凭证 | `ViewFactoryTests.OldLifecycleVersionCannotRegisterIntoReborrowedView`。 |
| Close 中发生重入或一个对象清理失败 | 其余对象仍被处理；只遍历快照有效数量，数组在 finally 归还 | `CloseEndsAllViewsContinuesAfterFailureAndIsIdempotent`、`CloseContinuesWhenEntityCleanupReentersClosedSession` 等；数组归还与引用清除由源码检查确认，没有零 GC 性能证明。 |
| 实体执行 `OnRelease` | 索引已摘除，钩子仍读到原 ID/位置，钩子后基础字段清除 | `EntityFactoryTests.EndSeesOriginalIdentityAfterIndexRemoval`，含异常清理路径检查。 |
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

> 请从项目 AGENTS.md、Docs/Entities/README.md 和 [会话分层设计与交接](session-architecture.md) 接手实体、View 与会话模块，先核对当前工作区及源码。2026-12-09 的定向结果是 Unity EditMode 47/47、隔离托管 46/46；实体释放钩子当前为 `OnRelease`，业务侧只能通过 `IRecycle` 接口触达池清理。16 项 PlayMode 尚未经过 Unity 编译或运行。Stars 文档只作分析引导，细节以具体源码为准。保留未提交和未跟踪内容，不自动接入角色、网络或 LOD，也不重试已知失败的 Unity 环境路径；按用户下一项明确任务继续工作。

## 未验证项与风险

- PlayMode 的 16 个用例未实际运行，也未经过 Unity 编译；真实 Prefab 绑定、Addressables 同步/异步时序、Bundle 与 Player 未验收。2026-12-08 修改了 PlayMode 文件（`SessionTestEntity` 的结束钩子，当时名 `OnRelease`；`TrackingPrefabResourceView`、`ActiveViewCount` 反射辅助和旧观测调用），仅完成静态核对，未经 Unity 编译。
- 本轮删除 `ResourceManager.LiveInstanceCount` 公开属性并同步仓库 PlayMode 断言，未经 Unity 编译；若其他分支仍有调用，需要按交付凭证或内部 `ResourceRuntime` 状态替代。
- 本轮的托管测试只覆盖逻辑与 View 状态机。真实资源模块的取消语义、实例回收和 `RequestHandle` 行为仍以资源模块自己的测试与 Unity 集成为准。
- `ArrayPool` 的“只按有效数量处理”通过 `Close` 行为覆盖；数组归还本身由代码审查确认，没有为测试新增产品级数组池观察接口。View 关闭快照同样使用租借数组，空工厂不再分配列表。
- 正式场景尚无实体玩法装配；服务器 ID 唯一性仍由协议保证。客户端分配器耗尽只通过反射边界测试，未做真实长跑。
- 已验证 `OnCreate` 内关闭会话的创建回滚，以及 `Close` 中 `OnRelease` 再次创建实体时拒绝创建并继续清理；不能由此概括所有钩子重入均安全。更复杂的重入应针对实际调用路径补充验收。

## 更新本文

- 开始前读项目规则、本文和相关源码，检查 `git status`。当前工作区可能有尚未跟踪的实体文件，保留现有改动。
- 模块契约变化时更新「当前实现」和调用链。已落地的方案移入当前实现，剩余提案保留在「后续分析」。保留尚未确定的决策和它约束的调用点。
- 交接时更新源码基线、实际执行的测试、证据位置和未验证项。保留可在仓库内追溯的文件或符号，完整日志和临时文件留在本地。维护此入口，专题计划仍放在相应主题下并互相链接。

## FxPlayer 评审

- [FxPlayer 设计评审草案：Project3D 方案与 Stars 原版对照](fx-player-design.md)
