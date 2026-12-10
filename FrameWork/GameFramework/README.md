# GameFramework

基于 [BoyLei/GameFramework · d0c010b](https://github.com/BoyLei/GameFramework/tree/d0c010b05167c58e92350449d04864a91ca13fd2) 的 C# 核心架构资料，不包含另一个仓库的 Unity 适配实现。

[模块入口](index.html) · [整体架构](GameFramework.html) · [设计分析](Design-Analysis.html) · [三轮独立复核](Independent-Review.html) · [上一轮报告](Ultra-Review.html)

## 模块简介

- **[Config](Config/Config.html)**：管理全局只读配置、接入数据读取。
- **[DataNode](DataNode/DataNode.html)**：管理运行时数据树及节点所有权。
- **[DataTable](DataTable/DataTable.html)**：组织表、数据行和装载流程。
- **[Debugger](Debugger/Debugger.html)**：组织诊断面板及其生命周期。
- **[Download](Download/Download.html)**：调度下载、续传、速度和落盘。
- **[Entity](Entity/Entity.html)**：管理实体分组、挂接、显隐和实例复用。
- **[Event](Event/Event.html)**：订阅、即时分派与队列事件。
- **[FileSystem](FileSystem/FileSystem.html)**：管理虚拟文件容器、索引和块。
- **[Fsm](Fsm/Fsm.html)**：创建、驱动和切换状态机。
- **[Localization](Localization/Localization.html)**：管理语言和本地化字典。
- **[Network](Network/Network.html)**：组织 TCP 通道、收发、心跳和事件。
- **[ObjectPool](ObjectPool/ObjectPool.html)**：管理借用、池淘汰和实际释放。
- **[Procedure](Procedure/Procedure.html)**：在 FSM 上组织游戏流程。
- **[Resource](Resource/Resource.html)**：维护清单、加载、依赖和资源更新。
- **[Scene](Scene/Scene.html)**：维护场景加载与卸载状态。
- **[Setting](Setting/Setting.html)**：管理设置的读取、保存和 Helper。
- **[Sound](Sound/Sound.html)**：维护音效组、播放代理和资源生命周期。
- **[UI](UI/UI.html)**：维护界面组、层级和实例复用。
- **[WebRequest](WebRequest/WebRequest.html)**：调度短请求、响应和超时。
