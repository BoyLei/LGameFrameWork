# Game Framework 设计分析：Project3D 值得借什么

基线：[BoyLei/GameFramework @ d0c010b](https://github.com/BoyLei/GameFramework/tree/d0c010b05167c58e92350449d04864a91ca13fd2)。这是静态源码分析，不等于测过 Unity 帧耗、内存或线程安全；具体 Unity helper 不在该快照，不能从接口形状推断它怎样调度或释放引擎对象。[跨模块方法调度图](overview/cross-module-dispatch.svg) · [可编辑 DOT](overview/cross-module-dispatch.dot)

## 1. 宿主与模块：保留边界，不照搬隐式初始化

[GameFrameworkEntry 的查找、更新和关闭](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEntry.cs#L25-L130) 依接口名找实现、首次访问时创建，按优先级更新并整体逆序关闭。同优先级取决于创建先后。入口不替模块绑定依赖；[Resource 的 Set* 注入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.cs#L980-L1027) 与 [Procedure.Initialize](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L105-L120) 才建立依赖。Procedure 的轮询为空；实际状态由 [FsmManager.Update](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L58-L81) 驱动；Procedure 在 [Shutdown](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L79-L99) 主动销毁自己登记的 FSM。

**优点：** 宿主控制生命周期，核心只通过契约连接资源、UI 和网络。逆序关闭适合「先结束消费者、再结束其依赖」的情况；例如 UI/Entity 比 Resource 晚更新、早关闭。**弱点：** 优先级不是依赖图，引用取得成功也不代表依赖已经注入。随意让业务代码提前访问模块会改变相同优先级实例的顺序，风险在启动与退出时尤其难定位。

**建议：** Project3D 保留明确的启动装配点，用现有 Module/ServiceModule 表达真正需要的初始化和关闭顺序；不要仅为复制这个框架而再加反射查找、全局容器、自动拓扑或双套管理器。如果只需要现有两三个依赖，直接在启动点写出关系即可。关闭时令新的请求停止进入，再处理迟到回调与已借对象，最后释放加载后端；如采用此策略，应为退出中的迟到回调写一个有可观察结果的测试。

## 2. 资源、表现与池：谁拥有底层资产比 API 名更重要

[ResourceLoader 建立两个 multi-spawn 池](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L233-L249)，分别存 asset 和底层 resource；[LoadAsset](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L306-L364) 先检查主资产，再逐棵检查依赖并入队，最后才提交主任务；[LoadResourceAgent.Start](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L143-L201) 检查同 asset/底层 resource 的进行中状态和缓存。多个调用可分别保有任务及回调，同底层加载在代理中协调，不能画成「每个资源名只会创建一个任务」。[AssetObject 的 OnUnspawn / Release](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.AssetObject.cs#L99-L136) 分开归还依赖借用与释放底层资源关联；[ObjectPool 的释放条件](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L416-L448) 又会挡住仍在使用、锁定或自定义不可释放的对象。因此「逻辑关掉」「可复用」「底层释放」是三个不同事件。

**优点：** 允许共享底层资产与复用实例，不强迫 UI/实体实例生命周期等同于资产生命周期。UI 的单池和 Entity 的每组单池也展示了两种合理的边界；[UI 池初始化](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L243-L257) · [EntityGroup 池初始化](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityGroup.cs#L37-L53)。**弱点：** 所有权分散到加载代理、两个池、实例池和宿主 helper；任意一层错配借出/归还，可能表现为迟迟释放、过早卸载或错误的回调，而不是立即崩溃。池会延长驻留，也不是必然减少帧耗。

**建议：** Project3D 借分离，不复制层数。Prefab 由池管实例、资源层持有覆盖池内与外借实例的 Addressables handle；资源何时能释放取决于全部持有者，别按场景卸载就一律释放。Sprite 不走 Spawn；若实际需要独立生命周期，再用清楚的加载/释放契约。若产品没有「按 Owner 批量回收」，Owner 只负责交付前有效性，别加 OwnerRecord。只在 Profiler 证明峰值来自 Instantiate/激活或资源换入后，再定池容量、预热量、分帧与淘汰策略。即使逻辑上复用，首帧仍可能因激活脚本、材质或 GPU 上传抖动。

## 3. 请求、事件与错误：分清取消交付与取消共享加载

[UI.CloseUIForm 与晚到回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L780-L789) 和 [Entity.HideEntity](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L672-L685) 先标记逻辑取消；[UI 回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L976-L1025)／[Entity 回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1244-L1293) 按请求序号检查取消标记；标记仍在时，晚到成功只释放。依赖失败可能先消耗标记但没有结束父任务，父任务若随后成功，旧请求仍可能进入实例化。Entity 的后续成功清理按可再次使用的 Entity ID，不再比对序号。取消不等于取消底层 IO，消费者 A 不应剥夺 B 正等着的资源。已打开的 UI 或已显示的实体，关闭／隐藏与随后轮询里归还实例也是两步：[UI.Update](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L211-L226) · [Entity.Update](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L162-L186)。

**隐含契约：** Resource 的某些预检查错误直接在 LoadAsset 调用栈内执行失败回调，不能假定所有回调都晚于返回。普通 UI/Entity 失败如果没有订阅者则抛异常。事件系统也并非统一异步：[EventPool.Update](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L67-L77) 持队列锁排空并调用订阅者；[Fire / FireNow / HandleEvent](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L218-L281) 分别排队或同步分发，随后把参数还给引用池。耗时订阅者会拉长帧与锁持有；回调里再次入队可能当次排空就被消费。订阅者如果抛出，分发路径没有 finally 保证归还。需要跨帧的数据应复制值，不应保留 pooled EventArgs 本体。

**建议：** 每次请求有明确身份，完成回调先确认当前请求再交付。测试四个必做场景：A/B 共用同一资产且 A 取消；旧请求晚于同 ID 新请求回来；预检查同步失败且加载记录不残留；关闭后迟到成功释放而不触发交付。先写清楚是否接受同步完成以及回调在哪个上下文。只有实际出现高频生产者或回调阻塞，才尝试缩短临界区、按快照排队或设帧预算；这些做法会改变嵌套事件何时消费，不能当纯性能重构。

## 4. 网络与时钟：以「哪一步在哪执行」定义边界

[NetworkChannelBase.Update](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.NetworkChannelBase.cs#L236-L278) 在帧轮询中处理发送、接收池和用 real elapsed 累计的心跳。[异步 TCP](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpNetworkChannel.cs#L210-L285) 在 socket 接收回调中按头／体推进解析，[同步接收型 TCP](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.TcpWithSyncReceiveNetworkChannel.cs#L84-L95) 在轮询中接收。两者的普通包走[频道自己的 EventPool](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Network/NetworkManager.NetworkChannelBase.cs#L595-L625)，不是 EventManager；解码时的自定义错误或异常在当前上下文通知。资源任务的加载耗时则用 [DateTime.UtcNow 减 StartTime](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L263-L284)，不是帧逻辑时间。

**建议：** 借「协议解析可和实体表现隔离」及独立的网络/模拟时间；不照搬每频道无预算排空，也不要把错误回调默认当主线程事件。在 Project3D 先针对解析耗时、单帧应用包数与队列积压加观测；如果高峰出现卡顿，再比较固定接收线程解析与分线程方案。若做背压，先定义哪些消息必须保持顺序、不可合并，哪些是可覆盖的状态；不要靠丢弃任意包解决卡顿。需要高精度耗时统计时选单调时钟，游戏逻辑则按原有帧时间。

## 不做什么

不为一致性重写 Project3D 的资源系统，不新增没有现有业务调用者的 Scope、派发器或池层，不因设计可解释就承诺性能改善。先做好取消／归还／关闭的契约与证据，只有 Unity Profiler 和内存快照显示收益才扩大实现范围。
