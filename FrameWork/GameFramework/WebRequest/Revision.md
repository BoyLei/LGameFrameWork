# 网络请求：主动移除不等轮询

- RemoveWebRequest 直接进入 TaskPool.RemoveTask。等待中直接摘链并归还任务；运行中还会 Reset 并归还代理。这和回调把 Done 设为 true、随后由 ProcessRunningTasks 回收是两条独立路径。
- 核心只调用 Helper.Reset，不合成 Failure，不能据此断言平台的传输取消行为。只有 postData 为 null 才选不传数组的 Request 重载。

## 对照源码

- [WebRequestManager：移除入口](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.cs#L424-L432)
- [WebRequestAgent：启动、Reset 和完成回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L110-L172)
- [TaskPool：主动移除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L280-L315)
- [TaskPool：运行队列](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L391-L410)
