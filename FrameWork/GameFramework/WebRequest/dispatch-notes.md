# WebRequest 方法级调用与接口分派

![派发链](dispatch.svg)

- Start 设置 Doing，先通过 AgentStart → Manager.OnWebRequestAgentStart 通知，再读 GetPostData；null 走 Request(uri, userData)，非 null（包括空数组）走 Request(uri, postData, userData)。Helper 的具体类型由平台注入，不从核心推断 HTTP 实现。
- Complete 和 Error 都先 Helper.Reset，再更新 Status，通知完成或错误，最后设置 Done。Manager 成功参数中传递 GetWebResponseBytes()；事件参数在订阅者返回后归还。超时从 Update 走同一 Error 回调，不自动重试。
- Helper 事件订阅发生在 Agent.Initialize，事件在发出者的调用栈直达 Agent；没有核心线程切换。主动 Remove 仅通过 Reset 停止/清理 Helper 并回收任务，不经过公开失败路径。

源码定位：[WebRequest/WebRequestManager.cs:162–173](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.cs#L162-L173) · [WebRequest/WebRequestManager.WebRequestAgent.cs:70–147](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L70-L147) · [WebRequest/WebRequestManager.WebRequestAgent.cs:149–172](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/WebRequest/WebRequestManager.WebRequestAgent.cs#L149-L172) · [Base/TaskPool/TaskPool.cs:391–446](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L391-L444)

### Start 通知重入不受保护

空闲代理先进入工作链，再执行 Start；任务在 Start 返回前仍留在等待表。若同一任务在同步 Start 通知中被 Remove，等待分支先命中并归还任务，不能把两种状态当成完全互斥，也不能保证外层迭代能安全继续。[RemoveTask](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L285-L315) · [ProcessWaitingTasks](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L413-L441)
