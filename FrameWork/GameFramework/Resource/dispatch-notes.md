# Resource 方法调用证据

箭头表示方法调用、宿主事件回调或明确标注的分支；不是线程切换。类图上的“继承”另行标注。

- 门面按模式限制接口，版本更新、校验、检查是不同阶段，调用方不能把它们当作一个自动串联接口。 [ResourceManager.cs L1088–1330](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.cs#L1088-L1330)
- 主任务与依赖任务分开；场景卸载先操作资产池，再调用宿主。 [ResourceManager.ResourceLoader.cs L306–456](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L306-L456)
- ReadFile、ReadBytes、ParseBytes、LoadAsset 是辅助器调用，完成由事件反向进入同一代理。依赖失败回调不表示取消整棵任务树。 [ResourceManager.ResourceLoader.LoadResourceAgent.cs L143–355](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L143-L355)
- 下载成功事件仍可能因校验或容器写入失败转入失败路径；只有标记 MarkReady 后代理才能通过就绪检查。 [ResourceManager.ResourceUpdater.cs L817–1011](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceUpdater.cs#L817-L1011)
- 归还资产的 OnUnspawn 与淘汰的 Release 分别归还依赖资产、减少依赖保护并归还所属资源。 [ResourceManager.ResourceLoader.AssetObject.cs L99–143](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.AssetObject.cs#L99-L141)

## 依赖失败不是父请求的终点

[依赖失效／复用分图](dispatch-dependency-failure.svg) · [Mermaid 源](dispatch-dependency-failure.mmd)。先分清两个问题：通知谁、给哪个任务标 Done。运行中依赖失败可能一路通知到业务；若回调正常返回，Done 只写给出错的依赖任务。父任务可继续留队。如果没有可直接复用的主资产且依赖仍未可用，代理返回 HasToWait 并释放代理；以后若独立加载使依赖可 Spawn，且其它条件满足，原父任务还能继续并报告结果。回调若抛错，当次执行不会走完后续清理。相关：[加载门槛](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L143-L198)、[代理错误清理](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L280-L287)、[TaskPool 等待任务分派](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/TaskPool/TaskPool.cs#L413-L440)。

### 依赖预检与入队交错

子树检查结束就入队，不是全树预检通过才提交。若较后的子树检查失败，主任务不入队，但此前已登记的子任务不撤回。代理先检查 Ready/资产 loading；非场景资产池命中可直接完成，不经过后续依赖可借与资源 loading 检查。 [主资产预检与入队](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L307-L354) · [递归依赖入队](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L806-L840) · [代理检查顺序](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L143-L201)

### 失败路径的借用与等待

若 Helper.LoadAsset 返回错误，当前代理可能已经借出资源；失败回调正常返回后，OnError 清 loading 并设 Done，但没有做还借用或补还已加载依赖的操作。边玩边下的资源下载若耗尽重试，也不会通知资产或场景任务终止，未 Ready 时它仍可留队。 [资源池命中](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L185-L201) · [失败及资源注册](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceAgent.cs#L280-L319) · [依赖借用和任务清理](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadResourceTaskBase.cs#L113-L163) · [下载重试耗尽](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceUpdater.cs#L978-L1012)
