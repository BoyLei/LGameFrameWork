# Download 方法级调用与接口分派

![派发链](dispatch.svg)

- Start 先打开临时文件并定位末尾，再通知开始事件，随后根据偏移选择 Helper 的两个 Download 重载（非零偏移才续传）。Helper 字节事件只驱动写入与 Flush；长度事件才驱动 Manager 的公开进度及 DownloadCounter。
- Complete 校验保存长度后调用 Helper.Reset、关流、删除旧目标并 Move，再设 Status=Done、通知成功、最后置 Done。长度不一致抛异常，不走 Failure。Error 由 Helper 的 DeleteDownloading 决定临时文件去留；超时生成 false，后续重新提交才可能续传。Start 捕获异常并生成 Error 后返回 UnknownError，TaskPool 在当次派发内回收；其他正常异步完成由运行队列回收。
- Helper 事件订阅发生在 Agent.Initialize，事件在发出者的调用栈直达 Agent；没有核心线程切换。主动 Remove 仅通过 Reset 停止/清理 Helper 并回收任务，不经过公开失败路径。

源码定位：[Download/DownloadManager.cs:240–253](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.cs#L240-L253) · [Download/DownloadManager.DownloadAgent.cs:131–235](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L131-L235) · [Download/DownloadManager.DownloadAgent.cs:287–371](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L287-L371) · [Base/TaskPool/TaskPool.cs:391–446](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L391-L444)

### Start 通知重入不受保护

空闲代理先进入工作链，再执行 Start；任务在 Start 返回前仍留在等待表。若同一任务在同步 Start 通知中被 Remove，等待分支先命中并归还任务，不能把两种状态当成完全互斥，也不能保证外层迭代能安全继续。[RemoveTask](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L285-L315) · [ProcessWaitingTasks](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L413-L441)
