# Project3D 实体工厂与 View 分离迁移计划

状态：首轮实现和定向 Unity 验收已完成。设计来源见 [Stars 设计参考](README.md#实体工厂与-view-分离)。

本文保留首轮方案与验收记录。继续开发时以 [当前实体模块交接](../Entities/README.md) 为入口。

建议先做一个本地实体，能在没有 View 时创建、按 ID 查询和退出。需要表现时按地址异步绑定一个 Prefab。业务退出能够取消未交付的 View，归还已交付的实例，并提交逻辑对象回收。用独立验证入口走这条链路，常驻应用入口和全局服务沿用现有装配。

## 最短调用链

```text
创建   → EntityFactory 借出并初始化逻辑实体 → 登记本次实体 ID
有表现 → EntityViewFactory 按 ID 请求 Spawn → 校验请求 → 绑定 View
退出   → 从活动实体索引移除 → 按 ID 解绑或取消 View → 提交托管对象归还
帧末   → 现有 RecycleFactory 清理逻辑对象并入池
```

## 职责与位置

建议放在 `Assets/Game/Runtime/Features/Entities`，沿用 `LGame.Game` 程序集。以下类型名用于审阅和划分任务，具体参数在开工前一次对齐。

| 类型或现有服务 | 本轮职责 |
| --- | --- |
| `Entity` | 首轮的具体 C# 逻辑对象，保存运行时 ID、位置和托管回收所需的在用标记。由逻辑工厂借出并完整初始化，由 `IRecycle.OnRecycle()` 清理自身字段。 |
| `EntityFactory` | 由这一批实体的业务入口持有。通过现有 `RecycleFactory` 借还逻辑对象，分配 ID，维护按 ID 查找和退出所需的活动索引。 |
| `EntityView` | 验证 Prefab 上的表现组件。接收明确的绑定数据，设置表现位置，解绑时清除绑定状态。实体规则与实体对象引用留在逻辑侧。 |
| `EntityViewFactory` | 同一业务入口持有。以实体 ID 管理一份待绑定或已绑定记录，前者持有 `RequestHandle`，后者持有 `SpawnedInstance`。调用 `ResourceManager.Spawn` 和 `Recycle`，所有场景对象操作在 Unity 主线程完成。 |
| 业务入口 | 创建并持有一对工厂，按顺序协调创建、可选挂载 View 和退役。首轮可由验证宿主承担，后续由实际玩法入口使用。 |

当前复用基线为 [回收工厂](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs)、[资源服务](../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs) 和 [资源生命周期设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)。本轮迁移范围为一个本地实体和单 View。网络、AOI、Stars 的数据工厂、实体继承树、子实体托管、多 View 和业务切换时的空闲资源淘汰另行讨论。

## 先对齐的契约

1. **实体身份。** 每次创建分配新的运行时 ID。复用 C# 对象时重新初始化 ID 和位置。同一业务实例内 ID 单调分配，异步回调只捕获 ID 和当次请求的身份。View 工厂只接收 ID、Prefab 地址和所需的位置数据，每个 ID 同时最多一个请求或一个已绑定 View。
2. **交付。** 先登记待绑定记录，再调用 `Spawn`。回调先确认记录仍是当前请求。过期回调若已经拿到成功凭证，立即交还该凭证。有效回调检查 Prefab 上的 `EntityView` 并完成绑定。加载失败、组件缺失或绑定失败时撤掉待绑定记录，已经交付的实例归还一次，逻辑实体继续有效。`Spawn` 会先激活 GameObject，显式绑定发生在交付后，所以首轮 View 的 `OnEnable` 不依赖绑定数据。
3. **退出。** 业务入口协调退役，由逻辑工厂先将实体移出活动索引，交还逻辑对象前解除业务引用。View 侧先移除自己的记录，再取消待交付请求，或清理表现状态并归还已有实例。批量关闭使用同一退役流程，在资源服务关闭或验证宿主销毁前完成。清理失败也要保住对应的归还路径。
4. **回收。** 托管回收仍由现有 `LateUpdate` 驱动。Prefab 归还后由资源服务继续维护库存、缓存和销毁。业务退出调用的是两边的归还流程，资源服务继续运行。

## 派工方案

先由主线程确认 ID 类型、创建和退役签名、View 请求参数及所有权约定。确认后 A、B 可并行，分开修改各自文件。公共目录和对应 `.meta` 由主线程统一准备。

| 工作 | 交付范围 | 前置与验收 |
| --- | --- | --- |
| A 逻辑实体与工厂 | `Entity.cs`、`EntityFactory.cs` 和针对实体逻辑的 EditMode 用例 | 按已确认的 ID 和退出契约实现。覆盖创建、查询、退出后的立即不可查询，以及帧末前不可复用、帧末后复用时 ID 更新且旧状态清空。 |
| B View 与绑定工厂 | `EntityView.cs`、`EntityViewFactory.cs`，对接现有 `ResourceManager` | 只依赖先约定的 ID 和绑定数据。交付请求取消、解绑回收、失败和迟到结果处理。把测试资产与验收所需入口交给 C 对接。 |
| C 接线与验收 | 业务侧验证宿主、所需的测试 Prefab 或工程配置，以及局部 PlayMode 验收 | A、B 完成后接入。先核对 A 的定向 EditMode 结果，尚未运行时补跑，再验收正常和异常链路。普通情况下由主线程完成，若需要单独准备 Unity 工程，可另外派只做验收的模型。 |

如果不派工，可以按 A → B → C 顺序完成。局部验收固定为以下场景：逻辑对象无 View 也可正常使用；View 成功绑定及退役时归还；退役发生在加载完成前；旧请求跨过实体回收和再次借出；加载失败或 Prefab 缺组件后没有残余绑定；批量退出同时清掉待加载和已绑定的 View。迟到结果应使用可控的完成顺序验证，不能只靠手速。在可运行 Unity 的工程中再验证真实 Prefab 的一次 `Spawn/Recycle`，本轮无需扩到全量、Bundle 或 Player 验收。

开始 Unity 验收前检查 Project3D 是否已有 Editor 实例，按现有协作约定处理占用和失败。当前 Git 未跟踪 Addressables 设置，PlayMode 验收需要约定测试地址如何准备。优先使用测试设置或明确的本地准备步骤。新增正式 Group 或改写项目设置需要另行确认。验收结果应注明实际使用的工程、模式、用例通过或失败及未验证项。

## 首轮落地与验收

业务入口为 [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs)。业务用 `AppMain.Instance.Resources` 和共享回收工厂创建会话，用实体 ID 请求 View 和退役实体，并在业务退出、资源服务关闭之前调用 `Close()`。关闭会话只归还本会话持有的逻辑对象和 Prefab。验证宿主在测试内装配实际服务，项目启动场景尚未接入实体玩法。

在现有 Project3D 工程上使用 Unity `2022.3.62f3c1` 验收。DSF 的 [EntityFactoryTests](../../Assets/Game/Tests/EditMode/EntityFactoryTests.cs) EditMode 为 4/4 通过。主线程的 [EntitySessionTests](../../Assets/Game/Tests/PlayMode/EntitySessionTests.cs) PlayMode 定向复跑为 4/4 通过，覆盖真实 Prefab 绑定与复借、退役后旧加载完成、Prefab 缺组件后归还与重试，以及退出时同时清理已绑定和待交付的 View。

PlayMode 使用临时 Prefab 和 Addressables 设置，用例结束后删除。验证覆盖 Editor 下走 Asset Database 的 Prefab `Spawn/Recycle`，真实 Bundle、远端内容及 Player 尚未验收。
