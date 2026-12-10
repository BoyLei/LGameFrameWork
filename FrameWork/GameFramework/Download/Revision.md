# 下载：正常回收、主动移除、同步启动失败

- 主动 RemoveDownload 直接进入 TaskPool.RemoveTask。等待中只摘任务并归池；运行中才 Reset、归还代理、摘除工作节点、归还任务。两条路径都不经过 ProcessRunningTasks，也不合成 Failure。
- Start 捕获异常后走 Error；若错误处理正常返回，Start 返回 UnknownError，由 ProcessWaitingTasks 当次归还代理和任务，不等后续帧。Complete 校验和 Helper 错误分支另画；下载计时是无进度超时，两类进度事件均清零计时。

## 对照源码

- [DownloadManager：移除入口](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.cs#L416-L424)
- [DownloadAgent：Start、Reset 与超时](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L138-L253)
- [DownloadAgent：写入、完成校验和错误](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Download/DownloadManager.DownloadAgent.cs#L287-L371)
- [TaskPool：主动移除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L280-L315)
- [TaskPool：运行与等待队列](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L391-L441)
