# Fsm｜按所有者类型和名称管理状态机

同一所有者类型可以有多台具名状态机，但不是每个 owner 实例自动拥有一台；注册键是泛型参数 typeof(T) 与名称的组合。每台机器在任一时刻至多有一个当前状态。

## 运行架构

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [单独打开 SVG](architecture.svg)

## 类与接口

![类型与调用方向](classes.svg)

[类图 DOT](classes.dot) · [单独打开 SVG](classes.svg)；边上的动词标明继承、实现、持有或调用。

### 从创建到回收
1. CreateFsm 先查重；Fsm<T>.Create 从 ReferencePool 取对象，按输入顺序将状态加入字典，随即调用该状态的 OnInit，最后管理器才登记整台机器。初始化较早的状态不能假定后面的状态已经可以查询。
2. Start 只接受已登记类型且不可重复启动。它先设当前状态并清零时间，再 OnEnter。每帧用 elapseSeconds 累加状态时间，两种时间都原样传给 OnUpdate。
3. ChangeState 是状态基类的 protected 方法，不在 IFsm<T> 的公共契约中。先查目标，旧状态 OnLeave(false)，清时钟并换指针，新状态 OnEnter，均同步执行。没有“相同状态直接跳过”，也没有转移队列；回调中发起切换应自行避免递归。
4. 销毁先 Shutdown 再移除注册键；机器回池执行 Clear：当前状态 OnLeave(true)，对所有状态 OnDestroy，归还非空 Variable，再清理 owner/当前状态。销毁后不要再保存机器句柄。

**所有权边界。** 状态由调用者构造，机器调用生命周期而不把状态实例交还 ReferencePool。SetData 覆盖、RemoveData 删除都会归还旧值；不能把一个待回收 Variable 当作多个键共同拥有的值，也不应拿同一实例覆盖自身。Update 遍历的是机器引用快照，不是有固定排序的调度表；不能依赖两台 FSM 的逐帧先后。泛型/Type、数组/List 及命名/无名形式是同一机制的重载。

## 核对源码

- 创建与逐状态初始化：[Fsm.cs L134–167](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L134-L167)
- 注册键与重复注册：[FsmManager.cs L241–264](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L241-L264)
- 快照与销毁跳过：[FsmManager.cs L58–79](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L58-L79)
- 切换与时钟：[Fsm.cs L537–585](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L537-L585)
- 数据覆盖与删除：[Fsm.cs L485–529](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L485-L529)
- 销毁与归还：[Fsm.cs L216–249](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L216-L249)

本目录全部声明：[Fsm.cs L17–588](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L17-L588) · [FsmBase.cs L15–113](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmBase.cs#L15-L113) · [FsmManager.cs L16–411](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L16-L411) · [FsmState.cs L16–110](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmState.cs#L16-L110) · [IFsm.cs L17–179](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/IFsm.cs#L17-L179) · [IFsmManager.cs L16–181](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/IFsmManager.cs#L16-L181)。

关联阅读：[Procedure：如何复用这一台状态机](../Procedure/Procedure.html)。
