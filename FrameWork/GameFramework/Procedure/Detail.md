# Procedure｜用一台专用 FSM 表示游戏流程

流程模块给 FSM 换上流程语义，自己并没有第二套流程执行器。业务提供流程实例与首个流程；流程的注册、计时、切换和销毁仍走 Fsm。

## 运行架构

![运行架构](architecture.svg)

[架构图 Mermaid](architecture.mmd) · [单独打开 SVG](architecture.svg)

## 类与接口

![类型与调用方向](classes.svg)

[类图 DOT](classes.dot) · [单独打开 SVG](classes.svg)；边上的动词标明继承、实现、持有或调用。

### 一个流程切换实际经过哪里
1. Initialize 将传入的 IFsmManager 存入字段并执行 CreateFsm(this, procedures)。FSM 的 owner 是当前管理器，owner 的泛型类型是 IProcedureManager；不是为每个 Procedure 分别创建机器。
2. StartProcedure<T>/StartProcedure(Type) 委托 Start。初始化完成但尚未启动时 CurrentProcedure 为 null；尚未 Initialize 就查询 CurrentProcedure 或调用 Start/Has/Get 会抛异常。
3. ProcedureBase 的五个覆盖仅调用 base。业务流程覆盖需要的钩子；用继承的 ChangeState 发起普通转换，不要用 StartProcedure 代替切换。ProcedureOwner 是文件内类型别名，实际为 IFsm<IProcedureManager>，其 Owner 才是管理器。
4. FsmManager 更新当前流程；ProcedureManager.Update 是空实现，不会重复推进。CurrentProcedureTime 直接读 FSM 的状态时钟。Shutdown 经注入的管理器 DestroyFsm，再清空两个引用。

**装配约束。** 同一 IFsmManager 不能登记两台同 owner 类型且同名的 FSM。这里没有重新 Initialize 时替换旧机的逻辑。流程表由调用者一次提供；模块不会按命名约定扫描流程、选初始流程、按照数组顺序自动推进，或自动加载场景。泛型与 Type 查询共用 FSM 注册表。

## 核对源码

- 别名与生命周期：[ProcedureBase.cs L8–64](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureBase.cs#L8-L64)
- 显式初始化、启动：[ProcedureManager.cs L105–144](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L105-L144)
- 查询、帧与关闭：[ProcedureManager.cs L45–98](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L45-L98)
- 实际切换：[Fsm.cs L569–585](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Fsm/Fsm.cs#L569-L585)

本目录全部声明：[IProcedureManager.cs L16–81](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/IProcedureManager.cs#L16-L81) · [ProcedureBase.cs L16–66](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureBase.cs#L16-L66) · [ProcedureManager.cs L16–204](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Procedure/ProcedureManager.cs#L16-L204)。

关联阅读：[Fsm：注册、转移与销毁的真实实现](../Fsm/Fsm.html)。
