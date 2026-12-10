# Download｜文件下载与断点续传

[返回总览](../README.md) · [Network](../Network/Network.html) · [Download](../Download/Download.html) · [WebRequest](../WebRequest/WebRequest.html)

## 架构：谁发起、谁执行、何时回调

![Download 运行时架构](architecture.svg)

**职责边界。** Download 的成功产物是本地文件。Manager 管任务、总速度和对外事件；Agent 管临时文件与单任务进度；平台 Helper 决定实际网络传输。它与 WebRequest 共享调度机制，但不是 WebRequest 的包装。

首个请求前必须至少注册一个 Helper；每次注册只新增一个代理。并行上限取决于代理数，不是请求数。共享的 TaskPool 按优先级降序排队，同优先级先进先出；每次 Update 先处理工作代理，再把等待任务派给空闲代理。Paused 只跳过池轮询，并不调用 Helper 暂停底层传输。

取消按 serialId、tag 或全部：等待任务直接移除；运行中的代理 Reset 后回到空闲栈，任务归还 ReferencePool。这不是失败通知。正常完成时代理先通知业务再设置 Task.Done，后续池轮询才回收。任务状态 Todo / Doing / Done / Error 与调度器读取的 Done 布尔值不是同一字段。

**一次断点续传。** Start 打开目标名加 `.download` 的临时文件，若已存在则定位到末尾；已有长度非零就走带起始偏移的 Download 重载。UpdateBytes 才实际写 FileStream 并累计 SavedLength，达到 FlushSize 后 Flush；UpdateLength 则累计下载进度、触发进度事件及全局速度统计。两类回调都重置无进展计时；默认超时 30 秒，默认 Flush 阈值 1 MiB。

**完成与失败。** Complete 对比已保存长度与起点加本次下载长度；不一致直接抛异常，不是普通 Failure 事件。正常时关闭流，删除已有最终文件，再将临时文件 Move 为目标名，这两步不是原子替换。Error 关闭流，由 DeleteDownloading 决定是否删除临时文件。超时走 Error(false)，保留临时文件；保留只让下一次提交有机会续传，不会自动重试。没有在此层校验哈希或按路径合并任务。

**扩展和线程。** 实现 IDownloadAgentHelper，区分字节、增量长度、完成、错误四类事件。代理在事件调用栈中写文件、改变状态、触发订阅者；核心没有回主线程的调度器。不要假定文件写入在后台。四个公共事件参数（Start / Update / Success / Failure）和四个 Helper 事件参数按职责合并展示，完整类型与源码见下。

## 类图与源码入口

![核心类型与关系](classes.svg)

关系按边标注：空三角指向基类或接口，实心菱形位于持有方；组合框列出同职责的多个类型，不表示它们互相继承。图的可编辑源：[架构](architecture.dot) / [类图](classes.dot)。

- 任务入队与校验：[Download/DownloadManager.cs:394–415](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.cs#L394-L415)
- 更新、归还与再次派发：[Base/TaskPool/TaskPool.cs:391–444](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L391-L444)
- 排序与按编号取消：[Base/TaskPool/TaskPool.cs:257–318](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L257-L318)
- 转发后归还事件对象：[Download/DownloadManager.cs:445–484](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.cs#L445-L484)
- 打开文件、选择续传、异常：[Download/DownloadManager.DownloadAgent.cs:176–235](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L176-L235)
- 字节、长度、替换与错误清理：[Download/DownloadManager.DownloadAgent.cs:287–371](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L287-L371)
- 滚动采样与速度计算：[Download/DownloadManager.DownloadCounter.cs:88–160](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadCounter.cs#L88-L160)

### 本模块源文件索引

每行定位类型定义；Manager 的多个 partial 文件共同构成一个管理器，不是彼此调用的多个管理器。

- [Download/Constant.cs:13–20](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/Constant.cs#L13-L20)
- [Download/DownloadAgentHelperCompleteEventArgs.cs:13–57](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadAgentHelperCompleteEventArgs.cs#L13-L57)
- [Download/DownloadAgentHelperErrorEventArgs.cs:13–65](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadAgentHelperErrorEventArgs.cs#L13-L65)
- [Download/DownloadAgentHelperUpdateBytesEventArgs.cs:13–94](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadAgentHelperUpdateBytesEventArgs.cs#L13-L94)
- [Download/DownloadAgentHelperUpdateLengthEventArgs.cs:13–57](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadAgentHelperUpdateLengthEventArgs.cs#L13-L57)
- [Download/DownloadFailureEventArgs.cs:13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadFailureEventArgs.cs#L13-L104)
- [Download/DownloadManager.DownloadAgent.cs:18–375](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L18-L375)
- [Download/DownloadManager.DownloadCounter.DownloadCounterNode.cs:14–64](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadCounter.DownloadCounterNode.cs#L14-L64)
- [Download/DownloadManager.DownloadCounter.cs:12–170](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadCounter.cs#L12-L170)
- [Download/DownloadManager.DownloadTask.cs:15–143](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadTask.cs#L15-L143)
- [Download/DownloadManager.DownloadTaskStatus.cs:15–38](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadTaskStatus.cs#L15-L38)
- [Download/DownloadManager.cs:16–486](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.cs#L16-L486)
- [Download/DownloadStartEventArgs.cs:13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadStartEventArgs.cs#L13-L104)
- [Download/DownloadSuccessEventArgs.cs:13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadSuccessEventArgs.cs#L13-L104)
- [Download/DownloadUpdateEventArgs.cs:13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadUpdateEventArgs.cs#L13-L104)
- [Download/IDownloadAgentHelper.cs:15–66](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/IDownloadAgentHelper.cs#L15-L66)
- [Download/IDownloadManager.cs:16–240](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/IDownloadManager.cs#L16-L240)
