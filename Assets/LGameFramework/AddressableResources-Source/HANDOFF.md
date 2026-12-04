# Addressable Resources 接手与迁移

这是 Addressable Resources 0.3.0 的源码交接。当前版本已将实例生命周期追踪集中到资源运行层，GameObject 池负责空闲库存。

接手时先读本文的「迁入目标工程」和「对象池与清理」，再从 [DESIGN.md](DESIGN.md) 核对现有契约。

Project3D 新窗口续谈入口见 [资源管理设计交接](../../../Docs/ResourceSystem/next-round.md)。用户已确认本模块的 `ResourceManager`（resManager）用于后续资源管理。Project3D 已在 `AppMain` 装配并驱动该服务，配置维护方式见 [全局品质与资源配置](../../../Docs/ResourceSystem/resource-config.md)。本文下方的测试结果记录此前的验证。

## 迁入目标工程

1. 将 `AddressableResources-Source` 目录连同对应的 `.meta` 放进目标工程的 `Assets`，例如 `Assets/Framework/AddressableResources`。该目录包含资源运行时、设计和交接文档。移植时保留现有 `.meta` 和 GUID。ResourceManager 由宿主在运行时创建，旧版本若在场景上挂有该组件，应改为宿主装配并迁入原配置。 [Unity 资产元数据文档](https://docs.unity3d.com/2022.3/Documentation/Manual/AssetMetadata.html)
2. 确认目标工程已安装 Addressables，并核对 `ProjectSettings/ProjectVersion.txt` 与 `Packages/packages-lock.json`。原验证使用 Unity 2022.3.62f3c1 和 Addressables 1.22.3。保留目标工程已有配置，一次只导入一份运行时代码。独立工程的测试范围见下方记录。
3. [运行时 asmdef](Runtime/AddressableResources.Runtime.asmdef) 引用 `LGameFramework.Runtime`、`Unity.Addressables` 和 `Unity.ResourceManager`。独立导入时使用目标工程现有的框架程序集，或一并导入提供下表所列 Core 对象池和回收工厂的 `LGameFramework.Runtime` 程序集。目标业务 asmdef 引用 `AddressableResources.Runtime`，直接使用 Core 类型时也需引用 `LGameFramework.Runtime`。 [Unity 程序集定义文档](https://docs.unity3d.com/2022.3/Documentation/Manual/ScriptCompilationAssemblyDefinitionFiles.html)
4. 接入前先查目标工程已有的资源服务和启动入口。Project3D 已由 `UnityAppEntry` 通过 `AppMain` 启动资源服务并调度回收。独立验证时，由测试场景的宿主传入持久节点和 `ResourceConfiguration` 创建 `ResourceManager`，在主线程逐帧调用 `Tick`，帧末调用 `RecycleFactory.Shared.ProcessPendingReleases(Debug.LogException)`。给一个真实 Prefab 配置 Addressables 地址，并试跑 `Spawn → Recycle → TrySpawn`。退出时调用 `Shutdown`，驱动至 `IsShutdownComplete`。Group、Bundle、Catalog 和内容构建由目标工程维护。

## 当前实现

| 部分 | 职责与定位 |
| --- | --- |
| [ResourceManager.cs](Runtime/ResourceManager.cs) / [ResourceManager.Operations.cs](Runtime/ResourceManager.Operations.cs) | 由宿主持有的 C# 服务，使用 Addressables 加载，并编排实例化、借还、完成回调和缓存释放。 |
| [ResourceRuntime.cs](Runtime/ResourceRuntime.cs) | 维护 Prefab 加载条目、句柄与真实实例的映射，登记和移除实例，维护 Prefab 实例引用数。 |
| [InstanceRecord.cs](Runtime/InstanceRecord.cs) / [PrefabEntry.cs](Runtime/PrefabEntry.cs) | 每次真实 Instantiate 登记实例标识、实例对象、Prefab 条目、当前状态与空闲起点，跨借还复用同一记录。Prefab 条目负责底层加载操作、实例引用数和归零后的空闲计时。 |
| [RecycleFactory.cs](../Runtime/Core/RecycleFactory.cs) / [IRecycle.cs](../Runtime/Core/IRecycle.cs) | 框架 Core 提供的托管回收工厂。ResourceManager 和其他程序集通过 `RecycleFactory.Shared` 共用工厂。资源模块目前复用实例记录和 Prefab 条目，归还前解除追踪，提交后由宿主调度工厂在帧末清理和入池。 |
| [GameObjectPool.cs](Runtime/GameObjectPool.cs) | 按资源地址保存空闲 GameObject。借出移除节点，归还完成后重新入池。 |
| [ObjectPoolManager.cs](Runtime/ObjectPoolManager.cs) | 按唯一键注册和查找池，应用地址配置并调度分帧或立即清理。 |
| [IObjectPool.cs](../Runtime/Core/IObjectPool.cs) / [ObjectPool.cs](../Runtime/Core/ObjectPool.cs) | 框架 Core 中 `LGameFramework.Core` 命名空间下的公开接口和普通 C# 泛型池。泛型池按后进先出保存空闲对象，资源地址、超时与销毁由资源模块管理。 |
| [RequestHandle.cs](Runtime/RequestHandle.cs) | 单次请求的取消标记。加载由 Addressables 完成回调推进，请求保护持续到业务回调结束。 |
| [IResourceReference.cs](Runtime/IResourceReference.cs) | 缓存清理使用的引用数与底层句柄释放接口。Prefab 与普通资源各自持有 Addressables 句柄。 |

### 改动时应保持的契约

- Prefab 的 `RefCount` 随真实实例创建增加，随确认销毁减少。池命中、归还、请求等待和提交 Destroy 均不改变该计数。Prefab 引用归零后才开始缓存空闲计时。加载、预热及交付中的请求仍提供保护。保留对 never-active 实例、外部销毁和场景卸载的轮转扫描。
- 所有 Unity 操作在主线程。空闲实例回到持久化池根，借出时显式移入业务活动场景。关闭时先停用业务，调用 `Shutdown` 后保持组件启用，待 `IsShutdownComplete` 再销毁服务。
- 同资源异步请求共享底层加载，成功、失败和缓存命中通过 Addressables 完成事件交付。预热完成事件到达后按帧创建实例。Owner 仅检查未交付请求是否有效，`RequestHandle` 只取消原始请求。业务负责已交付对象。Scope、OwnerRecord 和公开 Lease 已从设计中移除，业务继续使用回调式入口。
- 普通资源采用独立的 `Load / Release` 配对。需要 Sprite 时可直接 `Load<Sprite>`；显式 `Load<SpriteAtlas>` 时，业务负责 `GetSprite` 克隆的生命周期，全部用完后再 Release 图集。Bundle 依赖由 Addressables 管理。

## 对象池与清理

- 实例在初始化完成后入池。池的 Count 表示空闲条目数，借出时取最近入池的对象并移除节点。资源层用托管引用身份查 InstanceRecord，按记录的 Prefab.Key 寻找原池。已被外部销毁的条目会在借出、清理或轮转确认时摘除。
- 容量只计算存活的空闲库存。启动时按品质配置，手动切换可调用 ConfigurePool。调小容量后在清理时淘汰超量空闲对象。调大容量后使用新限制，原有空闲计时继续累计。容量为零时仍可 Spawn，归还时直接提交销毁。
- 调用方根据内存情况选择 ReleaseExpiredPools 或 ReleaseExpiredPoolsImmediately。分帧模式按预算轮转各池，清理时选最早入池且超量或过期的对象。立即模式按同一条件在调用当帧提交销毁。尚未摘除的对象仍可借出。
- ReleasePool 和 ReleaseAllPools 当场摘除各自范围内的空闲库存，资源层按预算提交销毁。关闭时也继续处理已摘除的对象。ResourceManager 确认实例已销毁后通知 ResourceRuntime 注销，后者扣减 Prefab 引用。
- `SpawnedInstance` 代表一次借出。归还后旧值的 GameObject 返回 null，再次归还会被拒绝。需要比较两次借出的 Unity 对象时，在第一次归还之前读取 GameObject。

## 验证基线与验收重点

原维护目录使用 Unity **2022.3.62f3c1** 和 Addressables **1.22.3**，曾通过 8 项 PlayMode 测试。本轮以目标版本 Unity **2022.3.62f3c1**、Addressables **1.21.21** 编译模块。在工作区外的临时 Unity 工程用真实 Addressables 和 Asset Database Fast Mode 运行 5 项 PlayMode 测试，覆盖 Spawn 与归还复用、共享加载中的单次取消、普通资源在回调中归还、逐帧预热和带未交付请求的关闭。5 项全部通过。完整目标工程编译、打包后的 Addressables 内容、远程加载和原生内存释放仍待验证。

回收工厂接入后在同一个独立工程复跑已有用例并补充 4 项回归，9 项全部通过。新增验证覆盖工厂归属校验和清理失败、实例记录及链表节点复用、外部销毁与待提交队列交错、Prefab 条目跨地址复用和句柄单次归还、零实例引用时的回调保护。既有借还用例还检查了旧凭证失效。

回收工厂移入框架 Core 后，在同一工程中以独立测试程序集调用公开的 `RecycleFactory.Shared`、`IRecycle`、创建和归还入口，确认实际复用以及 `ResourceManager` 使用同一实例。上述回归一并通过，共 10 项。

旧版使用独立帧末驱动时，在同一独立工程筛选运行 11 项资源模块回归及 1 项无 ResourceManager 的驱动用例，全部通过。覆盖提交后等待 `LateUpdate`、重复归还拒绝、清理异常隔离、清理期间新提交的对象下一轮处理，以及原资源生命周期契约。

通用对象池迁入框架 Core 后，在独立测试程序集运行 3 项 EditMode 用例，验证后进先出、空池、计数、清空及参数校验，全部通过。同一独立工程的 12 项 PlayMode 回归也全部通过。

| 后续验证 | 检查点 |
| --- | --- |
| 创建和归还 | 预热不激活，归还后复用同一个对象，永不激活的对象被外部销毁后也能确认。 |
| 容量 | 按存活的空闲库存判断，外部销毁的节点跳过，保留摘除前的借出机会。 |
| 清理 | 单实例 TTL 到期后清理，分帧入口按预算处理，单帧入口当帧提交，销毁确认后才扣 Prefab 引用。 |
| Unity 生命周期 | 空闲池对象跨场景存活，已借出对象跟随业务场景，验证激活时取消与回调内关闭。 |
