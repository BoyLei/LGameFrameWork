# Event｜按事件 ID 分发，延迟与即时共用处理链

EventManager 是公开入口的实现，真正的队列、订阅表和对象回收逻辑在 Base/EventPool 中。区分两条路径很重要：Fire 入队，FireNow 直接在调用栈里执行订阅者。

## 运行架构

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [单独打开 SVG](architecture.svg)

## 类与接口

![类型与调用方向](classes.svg)

[类图 DOT](classes.dot) · [单独打开 SVG](classes.svg)；边上的动词标明继承、实现、持有或调用。

### 订阅、派发与回收
- 构造时只启用 AllowNoHandler 和 AllowMultiHandler：一个 ID 可对应多个不同委托；同一 ID 重复订阅同一委托会抛错。默认处理器只用于该 ID 无订阅者时。EventHandlerCount 实际返回多值字典的键数（有订阅的 ID 数），Count(id) 才是单个 ID 的处理器数，EventCount 是队列长度。
- Fire 把 sender 与参数包装后放进队列，不复制参数；Update 在同一把队列锁内反复取出并分发。若回调在该线程再次 Fire，新事件可能在本次 Update 被取出，不是保证“下一帧”。FireNow 不切线程、不拿队列锁。队列的锁不能推导为订阅、退订与即时分发均可并发。
- 正在执行回调时，用事件参数实例作为键缓存“下一个回调节点”；退订会修正命中的游标，随后从订阅表移除。不要用同一参数实例嵌套 FireNow，或把同一实例投递两次。参数在正常分发结束时交还 ReferencePool，订阅者若需跨帧保留结果，应复制所需数据，不要保留参数引用或自行再 Release。
- 回调调用外没有 try/finally；若监听器抛异常，不能承诺本次的参数、游标与信封仍按正常路径清理。Shutdown 先 Clear 队列，未分发项没有逐个 Release 或补发，再清订阅与缓存。扩展事件时继承 GameEventArgs，实现稳定的 Id 和 Clear；业务字段在 Clear 中重置。

## 核对源码

- 公共层策略与更新：[EventManager.cs L17–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Event/EventManager.cs#L17-L78)
- 消费循环及关机：[EventPool.cs L67–100](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L67-L100)
- 订阅与退订规则：[EventPool.cs L140–201](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L140-L201)
- 两条发布路径、游标与回收：[EventPool.cs L218–281](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.cs#L218-L281)
- 信封池化：[EventPool.Event.cs L15–54](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/EventPool/EventPool.Event.cs#L15-L54)
- 键数而非委托数：[GameFrameworkMultiDictionary.cs L36–41](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkMultiDictionary.cs#L36-L41)

本目录全部声明：[EventManager.cs L15–149](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Event/EventManager.cs#L15-L149) · [GameEventArgs.cs L13–16](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Event/GameEventArgs.cs#L13-L16) · [IEventManager.cs L15–82](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Event/IEventManager.cs#L15-L82)。

关联阅读：[Base：基础容器与对象复用](../overview/Infrastructure.md)。
