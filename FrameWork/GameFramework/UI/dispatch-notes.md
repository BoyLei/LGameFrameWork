# 具体方法分派

[主请求分派](dispatch.svg) · [生命周期分派](dispatch-lifecycle.svg)

箭头表示逻辑调用或注册回调的最终目标，不表示线程切换。完成事件的事件参数通常在同步通知后归还 ReferencePool。宿主接口是边界，不能从本仓库推断具体 Unity 适配器的方法体。

- [UI/UIManager.cs L723–839](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L723-L839)
- [UI/UIManager.cs L940–1057](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L940-L1057)

- [UI/UIManager.cs L211–226](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L211-L226)
- [UI/UIManager.cs L892–910](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L892-L910)
- [UI/UIManager.UIGroup.cs L393–464](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.UIGroup.cs#L393-L464)

[事件参数逐类继承图](classes-events.svg) · [Base/GameFrameworkEventArgs.cs L11–23](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEventArgs.cs#L11-L23)

- 生命周期图用顺序消息区分实际调用者：关闭目标的 OnCover 和 OnPause 来自 UIGroup.RemoveUIForm；OnClose、Refresh、可选完成通知、入队均由 Manager 驱动。通知未订阅不会跳过入队，若此前调用抛出则不会执行后续步骤。见 [UIGroup.RemoveUIForm](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.UIGroup.cs#L340-L370)、[UIManager.CloseUIForm](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L813-L836)。

### 取消标记不是终态

先取消，随后依赖失败回调会移除取消标记并返回；Resource 的父任务并未因此结束。仅在父任务之后仍成功的条件下，旧请求仍可能实例化并打开窗口。失败回调不回收该请求信息。[成功分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L984-L997) · [失败分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L1000-L1024) · [依赖失败跨图](../Resource/Resource.html#dispatch-dependency-failure)
