# Procedure｜接口绑定与调用分派

![调用分派图](dispatch.svg)

- **两个接口各管一层。** IProcedureManager 向宿主提供流程语义；初始化时借 IFsmManager 创建并登记一台无名机器，之后通过 IFsm<IProcedureManager> 启动、读取当前态以及查询流程。传给业务状态的 ProcedureOwner 不是管理器本身，拿管理器要访问 ProcedureOwner.Owner。
- **时序。** 框架按模块优先级降序 Update，逆序 Shutdown。FsmManager 的 1 早于 ProcedureManager 的 -2 更新；后者仅占空回调。关闭时 ProcedureManager 先从 FsmManager 注销自己使用的机器。初始化前查询/启动时报错；初始化后未开始 CurrentProcedure 返回 null。没有扫描、自动首流程选择或重复初始化替换旧机的逻辑。

- **Initialize 后没 Start 也会关停。** 这时没有当前流程，不执行 OnLeave(true)，但全部已登记流程都会收到 OnDestroy。依据：[Fsm.Clear](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L216-L226)。

## 源码位置

- [Procedure/ProcedureManager.cs L34–98](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L34-L98)
- [Procedure/ProcedureManager.cs L105–144](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L105-L144)
- [Procedure/ProcedureManager.cs L149–201](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L149-L201)
- [Procedure/ProcedureBase.cs L8–64](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureBase.cs#L8-L64)
- [Fsm/Fsm.cs L537–585](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L537-L585)
- [Base/GameFrameworkEntry.cs L25–43](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEntry.cs#L25-L43)
- [Base/GameFrameworkEntry.cs L102–122](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEntry.cs#L102-L122)
