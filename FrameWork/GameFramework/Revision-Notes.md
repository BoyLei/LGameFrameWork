# GameFramework 图册 V3：失败、回调与回收

源码固定为 [BoyLei/GameFramework · d0c010b](https://github.com/BoyLei/GameFramework/tree/d0c010b05167c58e92350449d04864a91ca13fd2)。只修架构资料，不改框架实现。图中的风险是静态源码的条件推论，不是 Unity 实测结果。

## 建议先看这几张

- **Resource / Scene**：[场景卸载失败与重试](Scene/Scene.html#dispatch)｜[依赖失败后的父任务](Resource/Resource.html#dispatch-dependency-failure)｜[资源回调与完成状态](Resource/Resource.html#dispatch)。不要把宿主失败后仍是 Loaded 当成资源层可重试，也不要把依赖失败通知理解成父任务已完成。
- **共用生命周期**：[Entry 帧中首次创建](GameFramework.html#lifecycle)｜[TaskPool 开始结果与主动移除](GameFramework.html#task-pool-dispatch)｜[ReferencePool 借还](GameFramework.html#reference-pool-dispatch)｜[Utility Helper 装配](GameFramework.html#utility-helpers)。
- **状态与回调**：[FSM 销毁](Fsm/Fsm.html#dispatch)｜[Procedure 的 FSM](Procedure/Procedure.html#dispatch)｜[UI 关闭与重排](UI/UI.html#dispatch-lifecycle)｜[Entity 挂接与无环前置条件](Entity/Entity.html#dispatch-lifecycle)。
- **读入与网络**：[Config](Config/Config.html#dispatch)／[Localization](Localization/Localization.html#dispatch) 的同步失败与异步通知；[Network 包头、包体与包 ID](Network/Network.html#dispatch) 和[关闭与 Dispose 的类型边界](Network/Network.html#classes)；[Download](Download/Download.html#dispatch)／[WebRequest](WebRequest/WebRequest.html#dispatch) 的主动移除。
- **所有权**：[Sound 设置失败后的引用](Sound/Sound.html#dispatch)｜[DataTable 旧 owner 的迟到回调](DataTable/DataTable.html#dispatch)｜[ObjectPool 两份索引的部分写入](ObjectPool/ObjectPool.html#architecture)。

## 工具各做了什么

- **CodeGraph** 查源码符号、调用与接口位置。不把静态候选边直接当运行顺序。
- **Graphify** 在同提交的独立副本重新提取代码结构，作交叉核对；没有调用语义分析 API。
- **GPT‑6.2 Astra High** 核对 C# 源码，区分调用者、回调和执行先后。
- **Mermaid CLI** 把新增、修订图源渲染成向量 SVG 并汇入同名 PDF。没改的图保留原 SVG 与 DOT。
- **GitDiagram** 查询了公开仓库已有的图，没有缓存结果，未请求在线生成；本次没有用它作为证据。

回到[框架入口](index.html)或[整体架构图册](GameFramework.html)。
