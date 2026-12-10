# WebRequest｜请求调度与响应交付

[返回总览](../README.md) · [Network](../Network/Network.html) · [Download](../Download/Download.html) · [WebRequest](../WebRequest/WebRequest.html)

## 架构：谁发起、谁执行、何时回调

![WebRequest 运行时架构](architecture.svg)

**职责边界。** WebRequest 用于一次请求换取响应字节：没有文件路径、增量进度或断点续传。是管理器与平台 HTTP 实现的接口边界，而不是一套具体 HTTP 客户端。

首个请求前必须至少注册一个 Helper；每次注册只新增一个代理。并行上限取决于代理数，不是请求数。共享的 TaskPool 按优先级降序排队，同优先级先进先出；每次 Update 先处理工作代理，再把等待任务派给空闲代理。Paused 只跳过池轮询，并不调用 Helper 暂停底层传输。

取消按 serialId、tag 或全部：等待任务直接移除；运行中的代理 Reset 后回到空闲栈，任务归还 ReferencePool。这不是失败通知。正常完成时代理先通知业务再设置 Task.Done，后续池轮询才回收。任务状态 Todo / Doing / Done / Error 与调度器读取的 Done 布尔值不是同一字段。

**请求与响应。** WebRequestTask 在创建时记录 URI、postData、超时和业务 UserData。Start 先发开始通知，再区分 postData 是否为 null，选择两个 Request 重载；空字节数组不是 null，也走带数据重载。HTTP 动词、头和底层网络线程由具体 Helper 决定，不由 Manager 自己构造。成功时经 HelperComplete 提取响应字节，代理重置 Helper、通知 Manager，调用方从成功事件取 GetWebResponseBytes()。

**超时、取消与重试。** Doing 时按真实流逝时间累计 WaitTime；不像文件下载，这个代理没有进度事件重置计时。达到任务 Timeout 走与 HelperError 相同的失败路径。在该层没有自动重试或状态码分流，需要重试就由上层重新提交、自己决定是否适合重发。Reset 只承诺调用 Helper.Reset；能否中止在途请求取决于实现。

**线程和对象生命周期。** 此处没有跨线程队列，HelperComplete / Error 的订阅者在触发它的调用栈执行；超时则由轮询路径触发。池化的是任务与事件参数，不应在通知结束后保存事件参数本身。外部 Start / Success / Failure 和内部 Complete / Error 参数逐一列在索引中。

## 类图与源码入口

![核心类型与关系](classes.svg)

关系按边标注：空三角指向基类或接口，实心菱形位于持有方；组合框列出同职责的多个类型，不表示它们互相继承。图的可编辑源：[架构](architecture.dot) / [类图](classes.dot)。

- 任务入队与校验：[WebRequest/WebRequestManager.cs:407–423](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.cs#L407-L423)
- 更新、归还与再次派发：[Base/TaskPool/TaskPool.cs:391–444](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L391-L444)
- 排序与按编号取消：[Base/TaskPool/TaskPool.cs:257–318](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L257-L318)
- 转发后归还事件对象：[WebRequest/WebRequestManager.cs:453–481](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.cs#L453-L481)
- 按 postData 选择请求入口：[WebRequest/WebRequestManager.WebRequestAgent.cs:110–142](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L110-L142)
- 超时计时：[WebRequest/WebRequestManager.WebRequestAgent.cs:81–98](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L81-L98)
- 完成、失败状态和通知顺序：[WebRequest/WebRequestManager.WebRequestAgent.cs:149–174](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L149-L174)

### 本模块源文件索引

每行定位类型定义；Manager 的多个 partial 文件共同构成一个管理器，不是彼此调用的多个管理器。

- [WebRequest/Constant.cs:13–20](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/Constant.cs#L13-L20)
- [WebRequest/IWebRequestAgentHelper.cs:15–47](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/IWebRequestAgentHelper.cs#L15-L47)
- [WebRequest/IWebRequestManager.cs:16–277](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/IWebRequestManager.cs#L16-L277)
- [WebRequest/WebRequestAgentHelperCompleteEventArgs.cs:13–54](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestAgentHelperCompleteEventArgs.cs#L13-L54)
- [WebRequest/WebRequestAgentHelperErrorEventArgs.cs:13–52](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestAgentHelperErrorEventArgs.cs#L13-L52)
- [WebRequest/WebRequestFailureEventArgs.cs:13–91](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestFailureEventArgs.cs#L13-L91)
- [WebRequest/WebRequestManager.WebRequestAgent.cs:15–176](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L15-L176)
- [WebRequest/WebRequestManager.WebRequestTask.cs:15–121](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestTask.cs#L15-L121)
- [WebRequest/WebRequestManager.WebRequestTaskStatus.cs:15–38](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestTaskStatus.cs#L15-L38)
- [WebRequest/WebRequestManager.cs:16–483](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.cs#L16-L483)
- [WebRequest/WebRequestStartEventArgs.cs:13–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestStartEventArgs.cs#L13-L78)
- [WebRequest/WebRequestSuccessEventArgs.cs:13–93](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestSuccessEventArgs.cs#L13-L93)
