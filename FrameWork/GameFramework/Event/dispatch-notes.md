# Event｜接口绑定与调用分派

![调用分派图](dispatch.svg)

- **不同调用栈。** Fire 只入队；实际执行取决于谁调用 GameFrameworkEntry.Update。FireNow 就在发布者所在的线程分发。同步注册或退订直接修改订阅表，不经队列锁；回调里 Fire 时可能在同一次 Update 继续消费。
- **退订不是快照。** m_CachedNodes 用事件参数作键，记录各进行中分发的下一个节点；Unsubscribe 先把命中指定委托的缓存节点推进，再从指定 ID 的范围移除。相同参数重入会共享游标键，不能当作两个独立分发。
- **异常不是正常回收。** 某个委托抛异常会打断其后回调、缓存删除与 Release；这段没有 finally。Shutdown 清空排队项而非逐项派发及归还。允许无处理器是 EventManager 实例的模式，不代表所有 EventPool<T> 实例都允许。

## 源码位置

- [Event/EventManager.cs L105–147](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Event/EventManager.cs#L105-L147)
- [Event/EventManager.cs L17–25](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Event/EventManager.cs#L17-L25)
- [Base/EventPool/EventPool.cs L67–100](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L67-L100)
- [Base/EventPool/EventPool.cs L140–201](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L140-L201)
- [Base/EventPool/EventPool.cs L218–281](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L218-L281)
- [Base/EventPool/EventPool.Event.cs L42–54](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.Event.cs#L42-L54)
