# Project3D 资源管理图

- [离线查看入口](index.html)
- [资源管理架构图](architecture.svg)
- [资源管理 UML 类图](classes.svg)

两张图记录修复后的资源管理链路：关服清理实例账本、加载失败后的同键重试，以及服务重开时对旧句柄的隔离。打开 HTML 可切换两张图并缩放，也可单独打开 SVG。

类图以本地评审时的工作树为快照。图中的调用方 PrefabView / PrefabResourceUsage 和 Recyclable / IRecycle 包含当时尚未发布的实体与回收工厂改动，并不是本提交对这些类型的变更。此提交只更新资源管理运行时与对应的回归用例，沿用远端原有的异常报告接口。
