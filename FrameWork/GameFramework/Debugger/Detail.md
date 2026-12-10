# Debugger｜以路径组织调试窗口，逐层选择当前叶子

它管理的是调试窗口树，不是 Unity 的 GUI 绘制器。内部组节点和业务窗口共享 IDebuggerWindow 接口，因此更新可以沿每层 SelectedWindow 传递。

## 运行架构

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [单独打开 SVG](architecture.svg)

## 类与接口

![类型与调用方向](classes.svg)

[类图 DOT](classes.dot) · [单独打开 SVG](classes.svg)；边上的动词标明继承、实现、持有或调用。

### 注册、选择和关闭的真实行为
1. Manager 在构造时创建不可替换的根组，默认不激活。Register(path, window, args) 先把窗口挂入树，再调用窗口 Initialize(args)。组用有序 List 保存「本级名称、IDebuggerWindow」，查询按段线性查找；增删后重建名称数组，不是全局路径字典。
2. SelectDebuggerWindow 逐层选中索引，只修改 SelectedIndex，不调用旧叶 OnLeave 或新叶 OnEnter。深层路径失败时，祖先的选中索引可能已经改变。ActiveWindow setter 也只赋值。外层若需要进入/离开通知，不能假设本模块已经发出。
3. ActiveWindow 为真才从根调用 OnUpdate；组逐层转发给 SelectedWindow。组的 OnDraw 是空实现，管理器的 Update 不触发绘制；本仓库此模块不定义渲染器或布局。宿主应自己处理绘制与有效选择。
4. 单项注销先从列表移除、调用窗口 Shutdown、刷新名称；不会重选索引或剪除空的父组。模块 Shutdown 与单项不同：先取消激活，根递归关闭全部子项、清空列表。

**调用边界。** 空组、删掉当前末项、或外部写入越界索引后，不能直接假定 SelectedWindow 可用；负索引也未被 getter 防住。组的 OnUpdate/OnEnter/OnLeave 不判空。注销不存在的末级窗口会对 null 调用 Shutdown；中间路径若已有同名叶子，强转内部组可能抛 InvalidCastException。用互不冲突的路径，在激活前注册并选中有效窗口。

## 核对源码

- 根、激活与调度：[DebuggerManager.cs L15–86](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.cs#L15-L86)
- 先注册后初始化：[DebuggerManager.cs L95–108](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.cs#L95-L108)
- 选中窗口与生命周期转发：[DebuggerManager.DebuggerWindowGroup.cs L44–124](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L44-L124)
- 选择与建树：[DebuggerManager.DebuggerWindowGroup.cs L178–242](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L178-L242)
- 注销、索引更新：[DebuggerManager.DebuggerWindowGroup.cs L251–303](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L251-L303)

本目录全部声明：[DebuggerManager.DebuggerWindowGroup.cs L12–307](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.DebuggerWindowGroup.cs#L12-L307) · [DebuggerManager.cs L13–141](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/DebuggerManager.cs#L13-L141) · [IDebuggerManager.cs L13–61](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/IDebuggerManager.cs#L13-L61) · [IDebuggerWindow.cs L13–48](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/IDebuggerWindow.cs#L13-L48) · [IDebuggerWindowGroup.cs L13–59](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Debugger/IDebuggerWindowGroup.cs#L13-L59)。

关联阅读：[Base：GameFrameworkModule 的驱动入口](../overview/Infrastructure.md)。
