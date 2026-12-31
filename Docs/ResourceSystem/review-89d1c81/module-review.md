# Project3D 资源管理层评审

> 版本备注：以下是 89d1c81 的原始评审，保留历史结论。R1、R2 已在后续本地工作区调整；R3、R4 的现行处理见[资源管理三图](../current-design.md)。R5、R6 未据此修改预算或增加新初始化接口。本页不是本轮测试结果。

**旺财 · 2026-12-13 · 本地 main / 89d1c81 + 工作区**　[离线图解](index.html) · [架构图](architecture.svg) · [类图](classes.svg) · [验证记录](module-tests.md) · [建议验收顺序](next-round.md)

**建议保留现有主干，先修关闭与失败重试，再收紧池入口。** 这套设计最值得保留的是把“请求还在等”“实例还活着”“业务还在用”分开记账。最危险的地方是同一实例的**库存状态与资源账本可以短暂不一致**，但关服代码假定二者已经完全一致。另一个问题是每个请求直接订阅底层完成事件，把重试和退订语义交给了 SDK。

本轮只评审，不改生产代码。以下 P1 指已复现可中断清理或在特定调用方式下阻塞主线程的路径，P2 指受调用边界或负载限制的风险，P3 指违反前置约定才触发的隐患。复现使用工作区源码和本机 SDK 的托管事件实现，**不是 Unity PlayMode 或设备实测**。位置均按工作区行号；[快照与范围](module-plan.md)。

## 先确定是哪一套代码

- **游戏路径**：[UnityAppEntry](../../../Assets/Game/Runtime/Bootstrap/UnityAppEntry.cs#L14) → [AppMain](../../../Assets/Game/Runtime/Bootstrap/AppMain.cs#L24) → [ResourceManager](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs#L16)。启动先开异常服务，再选档、启动托管回收工厂、池和资源服务，最后创建 SessionManager。Update 调池和资源 Tick，LateUpdate 处理托管回收；关闭反序，先结束会话。
- **当前 Prefab 消费点**：[EntitySession.RequestView](../../../Assets/Game/Runtime/Features/Entities/EntitySession.cs#L90) → [EntityView.Load](../../../Assets/Game/Runtime/Features/Entities/EntityView.cs#L142) → [PrefabView.LoadBound](../../../Assets/Game/Runtime/Features/Views/PrefabView.cs#L61) → 内部 PrefabResourceUsage.Start → Spawn。凭证自己保存 RequestHandle / SpawnedInstance；未交付 Cancel，已交付先解绑再 Recycle。换装用新旧两个 View，绑定成功后再释放旧 View，失败保留旧表现。这里没有把 Unity owner 当自动回收器。
- **能力不等于接入**：普通 Load、TrySpawn 和手动 Prewarm 是公开能力，本次未在 Game/Runtime 找到对应资源业务调用；当前启动配置 pools 为空。AppMain.cs:33 未传地址解析器，SessionManager.cs:32–40 默认 null；新生成地址清单为空。没有依据说正式分组、真实游戏资源或跨场景回登录清池已跑通。
- **不是主干**：[旧 ResourceService](../../../Assets/LGameFramework/Runtime/Resource/ResourceService.cs) / ResourceScope / IResourceBackend 仍用于 [ResourceDemo](../../../Assets/LGameFramework/Samples/ResourceDemo/ResourceDemo.cs#L11) 与旧测试。旧版 Task、Scope、下载依赖、InstantiateAsync / ReleaseInstance 不能算作当前 ResourceManager 的能力。当前 Prefab 使用 LoadAssetAsync + 手动 Instantiate / Destroy + 释放加载句柄。

## 评审发现（按优先级）

### R1 · P1　关闭前池中死对象已被跳过，可能中断整个资源清理

**触发**：某个已归还克隆被外部销毁。借同地址时 Get 摘掉该失效节点并跳过，但账本尚未轮扫到它，仍标为 Pooled。此时在下一次确认之前调用服务 Release。无需业务绕过资源 API；例如实例在借出期已被安排 Destroy、同帧归还，下一帧先 TrySpawn 再关闭。外部销毁正是该设计声明要容忍的场景。

**源码**：[GameObjectPool.cs:39–51](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/GameObjectPool.cs#L39) 只摘库存；[ResourceManager.cs:326–350](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs#L326) 先把 runtime 置空并清池，再处理账本剩余项；[Operations.cs:465–475、521–535](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs#L465) 已清空 resourcePools，却仍按 pooledAddress 索引它。PrefabRecord.cs:67–78 以旧状态判定 wasPooled。

**结果**：隔离复现抛 KeyNotFoundException（Operations:525），后面的根节点与句柄清理被跳过；重复 Release 因 runtime 已空直接返回。对照：先执行一次能扫到该实例的 Tick，再关闭，底层释放调用从 0 变 1。AppMain 会继续关其他服务，但不能替资源层补回句柄。

**最小修法**：关服时先完成剩余实例的销毁提交和账本注销，再清空池地址索引；或在已整体摘池的关闭路径不再反查池。不要用宽泛 catch 吞掉异常。运行中的普通摘池仍保留一致性检查。验收须有一个正常的第二地址，证明前一个坏节点不会阻断其清理。

### R2 · P1　同键失败回调内重试，会重放旧失败而不发起新加载

**触发**：Load / Spawn 失败，回调中立即请求同一个键。当前 EntityView.HandleFailed 是释放，不是自动重试；风险在通用 API，未声称线上已卡死。

**源码**：[Operations.cs:66–85、105–142](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs#L66) 只问是否存在句柄，不区分已失败；[ResourceRuntime.cs:42–51、122–139](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceRuntime.cs#L42) 直到轮扫、无待交付请求才摘除。1.21.21 的 AsyncOperationBase.cs:307–316、393–399 先追加委托，再派发并清表；DelegateList.cs:27–33、62–84 沿链表读 Next，能继续处理回调期间新追加的节点。

**结果**：隔离复现设重试上限为三次总调用，**同一轮派发得到 3 个失败回调，底层 LoadAssetAsync 只有 1 次**。即便退出回调，清扫前再请求也仍命中旧失败。若业务写成无上限的失败即重试，派发循环可能长时间不返回；未执行无界测试。轮扫摘除后再请求才出现第 2 次底层调用。

**最小修法**：失败回调内的新同键请求不要再挂旧失败事件。将这批请求延后至原批次结束，再摘除并释放旧句柄，下一次 Tick 合并重发一次；仍允许单个取消。只等一帧并不保证轮扫已到该键。不要在首个失败回调里提前释放其他等待者仍使用的句柄，也不要由框架替业务无限重试。

### R3 · P2　全局池暴露原始 Get / Put，可绕过实例租约

**源码**：[PoolManager.cs:30–40](../../../Assets/LGameFramework/Runtime/Core/PoolManager.cs#L30)、[IObjectPool.cs:16–25](../../../Assets/LGameFramework/Runtime/Core/IObjectPool.cs#L16)、[Operations.cs:444–455](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs#L444)、[PrefabRecord.cs:39–45](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/PrefabRecord.cs#L39)。GameObjectPool 虽然 internal，但通过公开 Find&lt;GameObject&gt;(地址) 可拿到可写接口。当前 Game/Runtime 未发现这样做的业务；QualityResourceConfigTests.cs:257 只验证能找到。

**结果**：原始 Get 拿走克隆后没有租约，账本仍是 Pooled，显式清池也找不到它，模拟 240 秒仍无销毁或释放调用，关服可再触发 R1。反方向，原始 Put 塞入仍借出的对象，再 TrySpawn 可把同一个对象借第二次，前一份凭证立即失效。不是普通 Recycle 重复归还失守。

**最小修法**：保留 PoolManager 的登记、统计与释放职责，但不要从全局 Find 暴露资源池的可写泛型接口。可让资源池仅实现非泛型 IObjectPool，Get / Put 限资源程序集内部，用只读查询替换测试中的可写查找。同步调整现有查找契约；只加 Borrow 状态判断挡不住 Get 拿走库存。

### R4 · P2　无类型 Completed 的退订没有真正移除监听

[Operations.cs:141–142](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs#L141) 保存无类型句柄的退订操作，[ResourceManager.cs:362–391](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs#L362) 关闭时执行。当前包 AsyncOperationHandle.cs:387–391 转到 CompletedTypeless；AsyncOperationBase.cs:330–334 在 add / remove 分别创建包装委托，DelegateList.cs:35–59 按委托相等删除。

**结果**：本地包托管事件对照中，同一个委托先加后减，派发后无类型回调仍命中 1 次，泛型为 0。关服后旧操作也剩 1 个监听；但 Request.IsCurrent 和版本检查正确挡住了旧业务交付。风险是未结束操作可能继续持有闭包、业务回调及其引用，**不是已证实永久泄漏、重复交付或重复释放**。

**最小修法**：按加载资源类型订阅 AsyncOperationHandle&lt;TAsset&gt;.Completed，保存同一委托供退订；区分 GameObject 加载类型与 SpawnedInstance / int 的回调结果类型。保留版本校验。普通 Cancel 只标记取消是现有契约，和关闭时退订失效是两件事。

### R5 · P2　预算只限清理步数，不能防止同帧集中实例化

[Operations.cs:225–236、295–350、493–519、547–573](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs#L225)：Spawn 在完成事件里直接建实例；预热按就绪请求数循环，每个请求每次 Tick 最多一个，不是全局一个。12 个并发预热各要 2 个，两次 Tick 分别创建 12 / 12；24 个同键 Spawn、空池、都保留实例时，一轮派发创建 24 个。**这是调用次数，不是帧耗时或真机卡顿证据。**

先按业务优先级限制同帧发起的预热和远景表现数并做设备采样。若仍超预算，再引入共享的每帧新增克隆上限或耗时预算；池命中不排队，排队期间仍可取消。GameObjectPool.cs:32–36 每次入池分配链表节点，108–125 超容量可能扫描库存；不要把“按步骤”理解成恒定 CPU 时间或零 GC。

### R6 · P3　绕过宿主连续 Init 会覆盖旧账本

[ResourceManager.cs:22–47](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.cs#L22) 直接替换 runtime；隔离调用公开 Init 两次、中间不 Release，旧加载的释放调用为 0。[AppMain.TryInit](../../../Assets/Game/Runtime/Bootstrap/AppMain.cs#L43) 已防重复，且这违反先 Release 再 Init 的项目约定，**不是现有启动路径缺陷**。若要支持独立模块复用，在替换前拒绝重复 Init 即可，不建议静默全量清理。

## 设计优点与取舍

| 维度 | 值得保留 | 成本与边界 |
| --- | --- | --- |
| 同键并发 | 按地址和实际类型共用一个加载句柄，Spawn / Prewarm 均用 GameObject。每个请求有独立版本，单个取消不影响其他人。 | 每个请求仍有完成委托和保护记录。Cancel 只令外部 IsDone 立即为真；加载完成或预热推进前仍可能持有请求和闭包。owner 被禁用不等于销毁。 |
| Prefab | SpawnedInstance 是弱引用解析器 + 实例 ID + 借出版本。归还先切 Reserved 再禁用，旧凭证不能归还新一轮对象。借出、库存和待销毁均计入 RefCount。 | 轮扫有延迟，且要求库存与账本最终一致。普通 ReleasePool 只摘空闲节点，不撤销借出、也不阻止未来再入池。 |
| 普通资源 | Load 拒绝 Object、GameObject、Component；成功交付才计数，同一对象多次成功交付分别归还。托管身份比较允许对象呈 Unity 假 null 后仍定位账本。 | [ResourceRuntime.cs:78–113](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceRuntime.cs#L78) 按对象后进先出扣账，不能识别谁重复 Release；A 多归还可能扣掉 B 的份额。这是已知 API 取舍。未有强需求前无需给所有资源加 Scope。 |
| 异常与重入 | 交付前 Finish，退出回调后才撤请求保护；异常服务隔离回调异常。PrefabView.cs:295–335 绑定或 ready 抛错会清理实例并尝试失败通知。 | 通用回调异常只报告，不自动撤销交付。直接使用者先保存凭证，再执行业务；捕获到本地失败应自行归还。正常淘汰先摘账后调用 Addressables.Release，若后者抛错不会自动补偿；本次未证实合法句柄下真实 SDK 抛错。 |
| 生命周期 | 托管的 PrefabRecord / PrefabResourceUsage 走 RecycleFactory；请求走 ObjectPool&lt;Request&gt;；Unity 克隆只走资源池。 | 阶段不同，不能互相替代。当前池对象和清理顺序列表持续保留至服务关闭；大量一次性地址会扩大空池轮转范围，是否影响设备需实测。 |

### 三种“释放”不能混用

1. **普通资源 Release(asset)**：只减一次成功交付记录。零引用后仍需操作完成、无请求保护且轮扫到期，才归还底层句柄。
2. **实例 Recycle / 清池**：Recycle 通常只是入池；容量 0 时提交销毁。普通清池先摘库存，后续按预算提交 Destroy；轮扫确认最后一个克隆已销毁才开始计时。显式立即清理可绕过步骤预算，不绕过普通销毁确认。
3. **整个服务 Release()**：先停业务，终结待交付请求、提交全部销毁并归还服务持有句柄，不等待逐帧确认。这是退出路径，不等同于切场景或退回登录。按业务范围保留预热/共享资源仍是待定策略。

当前三档 [ResConfig.cs:10–37](../../../Assets/Game/Runtime/Settings/ResConfig.cs#L10) 一致：空闲实例 60 秒、默认每地址 16 个，Prefab 归零再缓存 30 秒，普通资源 0 秒；每 Tick 实例扫描 64、池检查 8、资源项检查 16。只剩最后一个实例，既未复用又没超容量、未主动清池时，通常要经历 **60 秒 + 销毁确认 + 30 秒 + 轮扫等待**；不是 60 秒立即卸载，更不等于纹理或 Bundle 当帧释放。

[架构 Mermaid](architecture.mmd) · [类图 Mermaid](classes.mmd) · [交付清单](module-changes.md) · [项目原有资源交接](../next-round.md)
