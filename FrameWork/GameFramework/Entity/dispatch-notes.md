# 具体方法分派

[主请求分派](dispatch.svg) · [生命周期分派](dispatch-lifecycle.svg)

箭头表示逻辑调用或注册回调的最终目标，不表示线程切换。完成事件的事件参数通常在同步通知后归还 ReferencePool。宿主接口是边界，不能从本仓库推断具体 Unity 适配器的方法体。

- [Entity/EntityManager.cs L608–691](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L608-L691)
- [Entity/EntityManager.cs L1162–1325](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1162-L1325)

- [Entity/EntityManager.cs L162–185](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L162-L185)
- [Entity/EntityManager.cs L907–945](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L907-L945)
- [Entity/EntityManager.cs L1042–1066](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1042-L1066)
- [Entity/EntityManager.EntityGroup.cs L345–373](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityGroup.cs#L345-L373)

[事件参数逐类继承图](classes-events.svg) · [Base/GameFrameworkEventArgs.cs L11–23](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEventArgs.cs#L11-L23)

- [生命周期 Mermaid 源](dispatch-lifecycle.mmd)：AttachEntity 不验证祖先环；HideEntity 针对无环层级，由当前 Manager 递归处理子实体、摘挂、移除组和 ID 记录，然后通知和入队。见 [AttachEntity](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L907-L942)、[InternalHideEntity](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1203-L1241)。

### 取消标记不是终态

先取消，随后依赖失败回调会移除取消标记并返回；Resource 的父任务并未因此结束。仅在父任务之后仍成功的条件下，旧请求仍可能实例化并进入显示流程；若相同 ID 已被复用，还可能移除新请求的加载记录或触发 ID 冲突。失败回调不回收该请求信息。[成功分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1252-L1265) · [失败分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1268-L1292) · [登记实体](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1162-L1199) · [依赖失败跨图](../Resource/Resource.html#dispatch-dependency-failure)
