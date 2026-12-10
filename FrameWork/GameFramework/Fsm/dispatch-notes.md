# Fsm｜接口绑定与调用分派

![调用分派图](dispatch.svg)

- **扩展点在状态对象，不在管理器。** 游戏状态覆写 OnInit/OnEnter/OnUpdate/OnLeave/OnDestroy，收到 IFsm<T>。ChangeState 虽以接口收参，但内部是显式转型：传另一实现并不等价，非 null 错误实现会在转型处失败。
- **异常落点。** 重复键在 Create 前报错，重复状态具体类型在逐项加载时才报错；OnInit 出错不会执行管理器登记，此方法也没有本地事务回滚。不存在的目标在 OnLeave 之前报错；OnLeave 若抛异常，尚未设置新状态；OnEnter 若抛异常，当前态已经更新。
- 按 Type 调用的 Start/ChangeState 有空与可赋值验证，然后同样按**具体注册 Type**查找，不会匹配任意派生实例。

- **销毁不要求先 Start。** 已登记但未启动的机器没有当前态，跳过 OnLeave(true)，但仍执行所有已登记状态的 OnDestroy。已经启动时先对当前态 OnLeave(true)，再逐项 OnDestroy。

## 源码位置

- [Base/GameFrameworkEntry.cs L25–43](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEntry.cs#L25-L43)
- [Fsm/FsmManager.cs L58–79](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L58-L79)
- [Fsm/FsmManager.cs L241–264](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L241-L264)
- [Fsm/FsmManager.cs L358–408](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmManager.cs#L358-L408)
- [Fsm/Fsm.cs L134–167](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L134-L167)
- [Fsm/Fsm.cs L216–304](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L216-L304)
- [Fsm/Fsm.cs L537–585](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L537-L585)
- [Fsm/FsmState.cs L73–108](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/FsmState.cs#L73-L108)
