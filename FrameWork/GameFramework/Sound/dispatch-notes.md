# 具体方法分派

[主请求分派](dispatch.svg) · [生命周期分派](dispatch-lifecycle.svg)

箭头表示逻辑调用或注册回调的最终目标，不表示线程切换。完成事件的事件参数通常在同步通知后归还 ReferencePool。宿主接口是边界，不能从本仓库推断具体 Unity 适配器的方法体。

- [Sound/SoundManager.cs L437–531](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L437-L531)
- [Sound/SoundManager.cs L614–752](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L614-L752)

- [Sound/SoundManager.SoundGroup.cs L154–290](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundGroup.cs#L154-L290)
- [Sound/SoundManager.SoundAgent.cs L300–419](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.SoundAgent.cs#L300-L419)

[事件参数逐类继承图](classes-events.svg) · [Base/GameFrameworkEventArgs.cs L11–23](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEventArgs.cs#L11-L23)

### 停止加载不等于终止原请求

StopSound 标记正在加载的序号。依赖失败若先到，会消耗该标记并归还标为 Referenced 的播放参数；原父任务若仍成功，旧请求可能重新选中代理并播放，不能假定池里的旧播放参数仍未变化。只有成功时仍命中取消标记才直接释放而不播放。[停止加载](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L622-L638) · [成功处理](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L644-L680) · [失败处理](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Sound/SoundManager.cs#L692-L716)
