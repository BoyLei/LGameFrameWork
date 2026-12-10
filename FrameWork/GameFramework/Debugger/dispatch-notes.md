# Debugger｜接口绑定与调用分派

![调用分派图](dispatch.svg)

- **两层合同。** IDebuggerWindowGroup 继承 IDebuggerWindow，增加索引和组内查询/注册；Manager 的入口有校验和 Initialize，直接调用根组接口 RegisterDebuggerWindow 则不会替宿主执行 Initialize。IDebuggerWindow 的实现者可为内部组或外部叶子。
- **选择 ≠ 生命周期。** Select 在深入前写祖先索引，不会通知旧节点 OnLeave 或新节点 OnEnter，也不会在深层失败时回滚。组的 OnEnter/OnLeave 若被宿主调用才会向 SelectedWindow 转发；组的 OnDraw 是空方法，Update 不绘制。
- **错误边界。** 注册先挂树后初始化，Initialize 抛异常时未见回滚。注销找不到叶子时取回 null，随后直接调用 Shutdown；删节点不修正当前索引，不剪空组。激活空组时更新转发没有空保护。

## 源码位置

- [Debugger/DebuggerManager.cs L70–139](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.cs#L70-L139)
- [Debugger/DebuggerManager.DebuggerWindowGroup.cs L59–124](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L59-L124)
- [Debugger/DebuggerManager.DebuggerWindowGroup.cs L149–242](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L149-L242)
- [Debugger/DebuggerManager.DebuggerWindowGroup.cs L251–303](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L251-L303)
- [Debugger/IDebuggerWindow.cs L19–46](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/IDebuggerWindow.cs#L19-L46)
- [Base/GameFrameworkEntry.cs L25–43](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEntry.cs#L25-L43)
