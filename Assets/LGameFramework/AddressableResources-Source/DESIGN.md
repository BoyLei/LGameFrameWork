# Unity Addressables 资源框架设计

版本 0.3.0。目标 Unity 2022.3 / Addressables 1.x，已验证组合和迁入方式见 [HANDOFF.md](HANDOFF.md)。

## 1. 决策与职责

本模块依赖 `LGameFramework.Runtime`、`Unity.Addressables` 和 `Unity.ResourceManager`。独立导入时须一并提供 Core 回收工厂所在的 `LGameFramework.Runtime` 程序集。游戏业务通过 `AppMain.Instance.Resources` 使用普通 C# 服务 `ResourceManager`，并自行管理已交付资源的归还。模块不引入 Scope、OwnerRecord、公开 Lease 或 await 核心接口。

- ResourceManager 调用 Addressables 加载和释放句柄，订阅完成事件，并协调 Unity 实例化、借还和销毁。它把资源键、底层句柄与 Unity 对象交给 ResourceRuntime 登记。
- ResourceRuntime 统一持有资源账本，管理 Prefab 与普通资源条目、普通资源交付记录、实例与 Prefab 的映射、借出版本和引用计数。
- PrefabRecord：每个地址一份，持有 Addressables 加载句柄和已登记实例的身份、借出版本与状态。RefCount 取实例表的条目数，覆盖池内、借出、等待 Destroy 确认的实例。真正销毁并注销最后一个实例后开始缓存计时。
- AssetEntry：非 Prefab 按 address + 类型合并加载，每次成功交付计一次使用引用，每次 Release 归还一次。零引用使用独立缓存时间，默认零秒。两类条目通过 IResourceReference 提供句柄和缓存计时数据。
- ResourceRuntime 保留对象和实例 ID 的索引，负责定位 Prefab 记录并轮转扫描。真实实例化后在 Prefab 记录内登记，确认销毁后删除该实例的状态和索引。
- 框架 Core 的 `LGameFramework.Core.IObjectPool<T>` 提供类型安全的 Put 和 Get。非泛型 `IObjectPool` 提供 Key、Count 和 Release，供管理器登记不同对象类型的池。Core 的 `ObjectPool<T>` 只管理普通 C# 对象的空闲库存，按后进先出取对象，空池返回 null。
- GameObjectPool 仅实现非泛型 `IObjectPool`，在全局登记但不从 `Find<GameObject>` 暴露可写库存。内部 Get / Put 由资源层协调，业务使用 Spawn、TrySpawn、Recycle。它保存一个资源键的空闲库存及入池时间，按超时与容量摘除并交出节点。ResourceManager 驱动清理、通知 ResourceRuntime 并提交实例销毁。需要定位池时，ResourceRuntime 提供地址。
- Core 的 PoolManager 以全局唯一键登记 IObjectPool，通过键和类型查找池。它调用池的 Release，并按预算调度实现 IIncrementalPool 的池。AppMain 显式启动并驱动该服务，ResourceManager 通过 PoolManager.Instance 访问它，只管理自己登记的 Prefab 池。
- Owner：只存在于请求，检查 Unity Object 是否仍存活；禁用不等于销毁。页面切换必须取消旧请求。
- RequestHandle：内部 Request 由资源服务自己的 `ObjectPool<Request>` 借出和复用，句柄保存请求对象与本次借出版本。取消只作废本次版本，不释放共享加载操作，不通知业务回调；旧版本句柄的 IsDone 恒为 true，Cancel 不影响复用后的请求。
- SpawnedInstance：资源服务交付的实例凭证，持有服务弱引用、实例标识和借出版本。访问 GameObject 或请求 Recycle 时查询当前记录，业务归还后旧凭证失效。

## 2. API 契约

所有方法仅 Unity 主线程。Spawn(address, callback, owner)、Load<T>(address, callback, owner)、Prewarm(address, count, callback, owner) 返回可取消句柄。Result<T> 含 Value/Error/Success。失败延迟回调，取消/owner 销毁静默结束。参数错误立即抛异常。

TrySpawn 只尝试池命中，成功立即返回实例。Recycle 检查实例所属服务、当前借出状态和存活情况。实例创建时按地址建池，由 ResourceRuntime 登记实例。容量为零时归还安排销毁，其余情况重新进入空闲链表。超出的空闲库存由清理入口按当前容量筛选。业务仍可 Object.Destroy(instance.GameObject)，管理器最终发现。

Load<GameObject> 被拒绝，禁止绕过 Prefab 计数。非 Prefab Release(asset) 配对成功交付；同一 Unity 对象被不同键加载时内部交付账本顺序扣减。该简化 API 无法识别“某个调用方重复 Release 了他人的引用”，这是显式限制。业务必须清除自己的字段。Sprite 直接 Load<Sprite> 按普通资源管理；显式 Load<SpriteAtlas> 时调用方管理 GetSprite 返回克隆的 Destroy，并在所有克隆/使用者结束后 Release(atlas)。两种方式独立，不自动绑定、混算，也不承诺单个图标归还能释放整张纹理。

## 3. 请求、合并与交付

Prefab 按 address 缓存，普通资源按 address 和泛型类型缓存。创建条目即调用一次 Addressables.LoadAssetAsync。同条目的请求复用句柄，按实际加载类型各自注册 `AsyncOperationHandle<TAsset>.Completed`，同一委托负责退订。Spawn 和 Prewarm 均以 GameObject 为加载类型，不能拿业务结果类型替代。成功、失败和缓存命中都通过完成事件交付，具体回调时点由 Addressables 决定。

ResourceManager 按地址与资源类型登记在途请求，请求对象从内部托管池借出并带单调版本。回调捕获请求与版本，在读取或写入前核对版本和终结状态。取消立即使本次句柄 IsDone 为 true，但请求仍留在待处理索引中，等加载完成或预热推进时摘除。完成回调或预热推进期间标记为处理中；回调返回、完成注销且请求终结后才允许回池，业务回调执行期间不会把同一 Request 借给新请求。

交付前先设置终结状态，callback 内请求凭证不可再用。成功或失败都只回调一次；地址层准备失败、普通资源空值、Prefab 空凭证和预热计数沿用既有 Result 约定。激活后实例不可用且请求仍有效时，清理实例并交付一次空凭证和异常；仅取消或关闭时静默结束。服务释放时先使 runtime 失效、退订、终结并清除待处理索引和预热队列，再归还当前不在栈上处理的请求；正在完成或预热栈上的请求由各自 finally 独占归还。底层 entry 的请求保护保留到 callback 退出，允许回调中 Release 后再次 Load 同键。预热在加载完成后进入每帧创建流程，每个请求每帧最多创建一个，并持续保护请求直到预热结束。

Prewarm count 表示本请求增加的实例数；未配置时使用默认容量，容量为零则拒绝预热。逐帧创建，复用一个请求保护。取消保留已完成预热实例，未完成部分停止。手动预热超过容量时，清理开始才筛选超出的空闲实例。启动配置校验选中档位的预热数不超过容量。

## 4. 实例状态与销毁

Reserved 表示实例初始化或归还中，Pooled 表示已入空闲库存，Borrowed 表示已从池取出。回收时经 Borrowed → Reserved → Pooled。需要销毁时进入 Destroying，包含已摘除、等待提交销毁的对象。资源服务确认 Unity 对象已销毁后才删除实例状态并扣减 RefCount。

在持久化且 inactive 的 staging 子节点下 Instantiate，资源层登记记录。实例关闭、移入池根后放入空闲库存。预热到此结束。Spawn 从同一个 Get 路径借出已有或刚创建的实例，并在激活前更新借出状态。

不依赖 OnDestroy（never-active 对象可能收不到）；以轮转有预算扫描所有 record 的 Unity 假 null 为权威，包括外部 Destroy、场景卸载、never-active。摘除并安排销毁时标记 Destroying，确认销毁前保留 Prefab 引用。扫描遇到已销毁池对象还会摘除链表节点。扫描预算有延迟但不会提前卸载资源。

## 5. 缓存、池与预算

持久化宿主由 `UnityAppEntry` 提供。服务在宿主下创建并持有池根和 staging。闲置实例禁用并移入池根，借出后移到业务活动场景，业务可重新设置 parent。

GameObjectPool 用链表按进入空闲库存的顺序保存 GameObject，节点索引只覆盖空闲条目，支持按对象摘除。借出取链表尾，清理检查链表头。Count 表示空闲库存条目数，被外部销毁的条目在借出、清理或轮转确认时摘除。空闲起点保存在池条目上，每次入池时更新。

容量按存活的空闲库存计算。预热和归还可暂时超过正容量，由清理入口淘汰；容量为零时仍可 Spawn，归还时直接提交销毁。ResourceManager 在 Init 时应用调用方传入的 `ResourceConfiguration`，首次 `Tick` 提交已配置的预热。Project3D 初始默认容量 16，全局空闲阈值 60 秒。ConfigurePool 可手动更新容量和阈值，已入池实例的空闲起点继续累计。

ResourceManager 每帧按 DestroyBudget 轮转检查资源池。每步由池检查最早入池的实例，按容量和本轮截止时间决定是否摘除。空闲时间达到 TTL 或存活的空闲库存超容量时符合条件。ResourceManager 取出符合条件的节点，通知资源账本并提交销毁。未摘除的对象仍可借。ReleaseExpiredPools 可以主动推进，和 Tick 共用当前帧的预算。

ReleaseExpiredPoolsImmediately 用调用时的截止时间清理，并在当帧提交销毁。ReleasePool 和 ReleaseAllPools 让池当场摘除空闲对象，之后由 ResourceManager 按帧取出待释放节点并提交销毁。运行中确认实例实际销毁后扣减 Prefab 引用。 [Unity Destroy 文档](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Object.Destroy.html)

RefCount 由 1→0 时设置 IdleSince；首次加载且零实例则 entry 创建时起算。由 0→1 清除 IdleSince。请求保护不改变 RefCount/IdleSince；即使空闲时间到，加载未结束、存在请求、实例未确认死亡均不得释放。普通资源同理，以成功交付/Release 计数。资源淘汰采用轮转列表，不逐帧全量扫描。

## 6. 关闭与不支持项

业务停用后由 `AppMain.Release()` 调用资源服务的 `Release()`。该调用停止接单，终结未交付请求，提交所有实例及服务节点的销毁，并归还 Addressables 句柄。实例凭证和已交付资源引用同时失效。底层加载和销毁仍可能在引擎内部继续。各服务保留单例，下次 `Init` 使用同一实例和新的内部状态。

`OnApplicationQuit` 收到通知时调用上述入口。`UnityAppEntry.OnDestroy` 清除当前驱动入口。进程被系统终止时，客户端可能收不到退出回调。退回登录或切换场景时，由业务归还资源并按地址清池，资源服务继续运行。

不支持线程调用、自动业务批量归还、远程下载调度、场景资源 API、catalog 热更、驻留策略、池对象组件状态自动复位。Addressables 自己管理 Bundle 依赖；不引入 Bundle 引用账本，不调用 ReleaseInstance（实例由 Object.Instantiate 创建）。

### 关闭后重开与共享句柄

正常退出先终结请求，注销实例账本，再注销资源池；先保护所有旧键，再逐项归还本服务持有的 Addressables 引用，每份只归还一次。重开时按地址和类型隔离：不同键互不等待，旧回调不能投递给新请求。同键在启动和旧加载未完成时延后；旧句柄失效立即放行。已完成仍有效时，跨过一个完整的 Unity 帧后重新走 LoadAssetAsync 获取本服务的新引用，不再等待其他持有者释放。SDK 可以返回同一个共享资产，这不等于重放旧回调。等待记录仅保存版本句柄和完成观察帧，不 Acquire、不二次 Release。这里不为还没完成的网络请求新增超时策略。

## 7. 验证依据

- https://docs.unity.cn/Packages/com.unity.addressables@1.21/manual/AddressableAssetsAsyncOperationHandle.html
- https://docs.unity.cn/Packages/com.unity.addressables@1.19/manual/LoadingAddressableAssets.html
- https://docs.unity3d.com/2022.3/Documentation/ScriptReference/MonoBehaviour.OnDestroy.html
- [SpriteAtlas API：GetSprite 返回克隆](https://docs.unity.cn/ScriptReference/U2D.SpriteAtlas.html)

编译与 PlayMode 基线及真实 Addressables 待验证事项见 [HANDOFF.md](HANDOFF.md)。

## 8. 数据与引用不变量

| 数据 | 增加/创建 | 减少/移除 | 不改变它的操作 |
|---|---|---|---|
| PrefabRecord.RefCount | 实际 Instantiate 成功且登记 | 扫描确认 Unity 假 null | Spawn 池命中、Recycle、发起 Destroy、请求取消 |
| AssetEntry.RefCount | 成功交付 Load 回调前 | Release 成功 | 仅请求加载、取消未交付请求 |
| PrefabRecord 内的实例状态 | 每次实际 Instantiate 后登记 | 确认销毁后移除 | 反复借出归还 GameObject |
| 空闲库存条目 | 初始化完成或归还完成 | 借出、摘除或确认外部销毁 | 提交清理请求 |
| 底层操作 | 新建 entry 时一次 | entry 淘汰时一次 Release | 任何单个请求取消 |

销毁检测是分帧的，RefCount 在确认前可能保守高于实际 Unity 存活数量；它不会在确认前偏低。绝不将请求/预热数量加入此计数。IdleSince=-1 表示有引用；从一到零以当前不缩放时间赋值，而不是沿用上次归还池的时间。

运行中 entry 的淘汰条件为：操作结束 AND RefCount==0 AND 无保护请求 AND（失败 OR 已超缓存时间）。释放服务时归还全部持有的句柄。普通资源的交付账本按 Unity 对象的托管引用身份索引，允许对象被外部销毁后归还使用次数。同一对象的多条交付记录按后进先出扣减。

### 回收工厂的归还条件

`ResourceRuntime` 通过共享回收工厂借还 `PrefabRecord`。游戏和其他框架模块也可以引用 `LGameFramework.Runtime` 使用该工厂。工厂按具体类型借出对象并设置 `IRecycle.IsInUse`。调用方解除持续和异步引用后提交归还，工厂立即清除标记并把对象排入待处理队列。已提交的对象不能重复归还，清理成功前不能再借出。

`RecycleFactory.Init(host)` 绑定 `RecycleFrameDriver`，由其 `LateUpdate` 在主线程调用 `ProcessPendingRecycles`。`UnityAppEntry.Update` 经 `AppMain.Tick` 驱动通用池和资源服务，不重复推进帧末回收。工厂调用待处理对象的被动 `IRecycle.OnRecycle()`，成功后按对象的实际类型入池。运行中，回收期间新增的提交由下一轮处理。回收异常会记录，失败的对象不会入池，其余对象继续处理。资源记录和缓存归属仍按管理器实例隔离，归还工厂的时序适用于 C# 条目。

- Unity 确认对象已销毁后，ResourceRuntime 从 Prefab 记录及实例索引中删除对应实例。池的待释放队列只持有 GameObject。
- 显式清池时，GameObjectPool 的待释放队列只保存已摘除的 GameObject。ResourceManager 取出节点并提交销毁，已被外部销毁的对象由资源扫描统一确认。
- 正常淘汰时，`PrefabRecord` 在实例引用归零、所有请求及回调结束后按缓存条件从索引和轮转链表摘除。ResourceRuntime 复制句柄交回 ResourceManager，由后者释放底层引用。摘除后的记录交回工厂。
- 业务凭证保存实例标识与借出版本。访问或归还时由资源层查询当前记录并核对版本。旧凭证在本次借用结束后失效。

## 9. API 完整轮廓与参数

```csharp
void ConfigurePool(string address, int capacity, float ttlSeconds = -1f);
RequestHandle Spawn(string address, Action<Result<SpawnedInstance>> callback,
                    UnityEngine.Object owner = null);
bool TrySpawn(string address, out SpawnedInstance instance);
bool Recycle(SpawnedInstance instance);
void ReleasePool(string address);
void ReleaseAllPools();
void ReleaseExpiredPools();
void ReleaseExpiredPoolsImmediately();
RequestHandle Prewarm(string address, int count, Action<Result<int>> callback = null,
                      UnityEngine.Object owner = null);
RequestHandle Load<T>(string address, Action<Result<T>> callback,
                      UnityEngine.Object owner = null) where T : UnityEngine.Object;
bool Release(UnityEngine.Object asset);
void Tick();
void Release();
```

- address 必须非空白；使用原始字符串匹配，不自动规范大小写/路径/子资源语法，不跨别名合并。
- Spawn/Load callback 不可 null；Prewarm callback 可省略；count>=0，count=0 仍按请求等待资源结果并延迟完成。
- ConfigurePool 接受非负容量，空闲时长接受 -1 或非负有限值。容量为 0 时后续归还安排销毁。TTL=0 表示下次轮到该池时，空闲实例即符合到期条件，不要求手动发起清理。调小容量后，超出的空闲节点在下次清理时筛选。调大容量后，未摘除的对象按新容量判断，继续累计原有空闲时间。预热由单独的 API 发起。空闲阈值在清理时也适用于已入池实例。
- Load 禁止 GameObject、Object 和 Component 类型，避免将 Prefab 原始对象从普通资源通道暴露出去。
- 默认 Prefab 缓存 30 秒，非 Prefab 缓存 0 秒；默认每帧死亡检测 64、池清理步骤 8、缓存条目检查 16。启动配置要求每项预算至少为 1。
- RequestHandle 默认值可以 Cancel；IsDone 对默认句柄为 true。取消立即把本次版本对外标记为终结，Cancel 返回后 IsDone 即为 true；内部仍等待完成或预热推进摘除后回池。请求对象复用并递增版本后，旧句柄 IsDone 仍为 true，Cancel 不影响新版本。
- SpawnedInstance 默认值归还为 false。调用方在归还后结束使用并清除所持引用。
- Owner 为空表示不检查；传入已销毁但托管引用非空的 Unity 对象表示无效。禁用、换页、同节点换数据不自动失效，业务应取消旧 RequestHandle。
- 当前服务继承 `ServiceModule<ResourceManager>`。业务取 `AppMain.Instance.Resources`，不自行重复初始化；`Release()` 后可对同一服务实例重新 `Init`。

## 10. 时序示例与边界处置

### 商品节点反复绑定

Refresh(A) 保存 handleA；Refresh(B) 首先 Cancel(handleA)，归还上次已交付 model，再保存 handleB。同底层资源时只有一个加载；A 失效不会影响 B。若 A 已回调则取消不撤销，需归还 model。Addressables 完成事件异步交付，调用方可先保存返回的 RequestHandle。同一个商店根 owner 不会自动判断子节点换数据，取消粒度由每个商品节点维护。

### 预热与淘汰

已配置池 capacity=8；Prewarm(key, 4) 每帧至多创建一个实例。它们计入 Prefab RefCount，无 owner。第 2 个完成后取消，保留前 2 个，之后不再创建且不回调。每个空闲实例按池记录的入池时间计算 TTL。最后一个实例真正死亡后开始 Prefab IdleSince。

### 加载失败与释放

仍有效的等待者分别得到失败 Result。Spawn 交付空实例凭证（GameObject 为 null），Load 交付 null，Prewarm 保留已完成数量。Result.Error 提供异常。资源层报告自己产生的异常，Addressables 处理器已负责的底层加载异常沿用其报告。已取消的请求不调用业务回调。

同键失败时，由业务显式再次请求的等待者在 Tick 推进；等原批次交付完成后只摘除匹配且零引用的旧失败条目，合并新加载。若没有新请求，失败条目按轮扫规则淘汰。底层 Load 同步抛异常也会被包装为已完成失败操作，业务仍延迟收到失败。参数错误不创建请求，直接抛异常。框架不自动重试远程内容，避免隐藏重试风暴。

### 重入与异常

成功和失败结果都在最终回调入口校验请求是否仍有效。回调前完成请求状态，但直到回调返回仍保留 entry 保护；回调中 Release 到零又 Load 同键不重复加载或提前释放。OnDisable 之前先写 Reserved 防递归 Recycle，禁用和移动结束后再入池。激活之前先写 Borrowed。激活期间取消请求或释放服务会使本次交付失效，新实例安排销毁。回调抛异常由框架捕获并记录，交付不会回滚，以免销毁业务已经存储/使用的对象。

Unity 外部 Object.Destroy 的“已排队但尚未执行”状态没有通用可查询接口；同帧无法预知业务已安排销毁，最终以 Unity 假 null 确认。对可控制的流程应优先 Recycle，或先取消未交付请求再销毁 owner。

## 11. 验证与后续扩展位置

加载与释放的验证使用真实 Addressables 和独立的 Unity 测试工程。测试工程准备可定位的 Prefab 或普通资源，覆盖完成回调、取消、预热、实例销毁与释放。

未来若需帧时间而非步骤预算，可在请求/池/扫描各阶段加入统一时间限额；若需池组件重置，可添加明确的借出/归还钩子并重新测试重入。需要自动批量回收时先复用业务模块已有列表，不应无条件恢复 OwnerRecord/Scope。普通资源要完全避免错误 Release，则必须改变 API 引入单次使用标识，应先与需求方确认，不在本初版偷偷加入 Lease。

## 12. 编码规范与运行分层

编码沿用目标项目规范和全局 C# 规范。ResourceManager 提供业务 API 及帧更新与关闭入口，协调 Addressables、实例操作和请求保护。ResourceRuntime 集中管理资源、实例和交付账本。主要类型各自组织，运行时代码使用 AddressableResources 命名空间。Project3D 由 Game 层的 ResConfig 提供启动配置。迁入方式见 [HANDOFF.md](HANDOFF.md)。


Unity 的 ObjectPool.Get 在取空时调用同步工厂。Zenject MemoryPool 支持启动预热和取空扩容，也提供固定大小模式。Game Framework 的池在没有可借对象时返回 null，释放时保护正在使用的对象。本框架的 Get 和 TrySpawn 只借已有对象，Spawn 在取空时由资源服务等待 Prefab 加载后创建并登记实例。[Unity 源码](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Runtime/Export/ObjectPool/ObjectPools.cs) · [Zenject MemoryPool](https://github.com/modesttree/Zenject/blob/master/Documentation/MemoryPools.md) · [Game Framework 源码](https://github.com/EllanJiang/GameFramework/blob/master/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs)
