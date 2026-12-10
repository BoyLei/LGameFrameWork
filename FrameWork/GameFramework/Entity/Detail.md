# Entity｜模块源码导读

以业务 entityId 标识显示中的实体，以独立 serialId 区分尚未返回的资源请求；每个实体组有自己的实例池。

## 架构图：一次操作如何完成

![运行时路径](architecture.svg)

[可编辑 DOT](architecture.dot)。箭头表示调用或回调，不代表线程切换。

## 类图：谁保存谁、谁调用谁

![类型关系](classes.svg)

[可编辑 DOT](classes.dot)。空心三角为继承／实现；实心菱形所在的一端维护容器或字段，不表示对底层资产独占。节点中的类型名省略命名空间；私有嵌套类型按下方文件辨认。

## 源码里容易读错的边界

1. 业务 ID 可以在取消旧请求后重新使用，只有取消标记仍存在时，旧成功回调才不会清理当前 entityId。取消只维护逻辑标记，不终止底层加载；若依赖失败先消耗标记，之后迟到的旧成功可能清掉新请求的加载记录。
2. EntityInfo 维护父子关系与状态（WillInit → Inited → WillShow → Showed → WillHide → Hidden → WillRecycle → Recycled）。AttachEntity 只拒绝自挂、缺失实体和待隐藏等状态，不检查祖先；调用方须保持关系无环，因为 Hide 会先递归处理子实体，随后才摘除当前实体及改变状态。Hide 的完成事件早于入队回收，不代表实例已经归池或资源已经卸载。
3. InternalShowEntity 捕获初始化/显示异常并通知失败或重新抛出；这里没有对已经加入的记录做通用事务回滚。普通 Update 先回收再更新各组；Shutdown 清队列，而非再跑一次 Update。
4. 源码边界：IEntityHelper 承担实例化、创建实体、最终释放；EntityInfo 是关系/状态记录，不是资源句柄。加载失败回调中没有与成功路径对称的 ReferencePool.Release(showEntityInfo)。

## 关键实现入口

- [EntityManager.cs · L608–658](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L608-L658)
- [EntityManager.cs · L672–691](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L672-L691)
- [EntityManager.cs · L907–946](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L907-L946)
- [EntityManager.cs · L1162–1294](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L1162-L1294)
- [EntityManager.cs · L162–199](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L162-L199)
- [EntityManager.EntityGroup.cs · L16–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityGroup.cs#L16-L78)

## 源文件与类型清单

**管理器、契约、嵌套实现与参数**

- [EntityManager.EntityGroup.cs · L18–394](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityGroup.cs#L18-L394)：实体组。
- [EntityManager.EntityInfo.cs · L17–136](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityInfo.cs#L17-L136)：实体信息。
- [EntityManager.EntityInstanceObject.cs · L17–60](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityInstanceObject.cs#L17-L60)：实体实例对象。
- [EntityManager.EntityStatus.cs · L15–28](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.EntityStatus.cs#L15-L28)：实体状态。
- [EntityManager.ShowEntityInfo.cs · L12–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.ShowEntityInfo.cs#L12-L78)：
- [EntityManager.cs · L18–1327](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/EntityManager.cs#L18-L1327)：实体管理器。
- [IEntity.cs · L13–110](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/IEntity.cs#L13-L110)：实体接口。
- [IEntityGroup.cs · L15–145](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/IEntityGroup.cs#L15-L145)：实体组接口。
- [IEntityGroupHelper.cs · L13–16](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/IEntityGroupHelper.cs#L13-L16)：实体组辅助器接口。
- [IEntityHelper.cs · L13–38](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/IEntityHelper.cs#L13-L38)：实体辅助器接口。
- [IEntityManager.cs · L18–450](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/IEntityManager.cs#L18-L450)：实体管理器接口。

**事件参数**（图中按通知族归组；不是独立服务）

- [HideEntityCompleteEventArgs.cs · L13–91](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/HideEntityCompleteEventArgs.cs#L13-L91)：隐藏实体完成事件。
- [ShowEntityDependencyAssetEventArgs.cs · L13–130](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/ShowEntityDependencyAssetEventArgs.cs#L13-L130)：显示实体时加载依赖资源事件。
- [ShowEntityFailureEventArgs.cs · L13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/ShowEntityFailureEventArgs.cs#L13-L104)：显示实体失败事件。
- [ShowEntitySuccessEventArgs.cs · L13–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/ShowEntitySuccessEventArgs.cs#L13-L78)：显示实体成功事件。
- [ShowEntityUpdateEventArgs.cs · L13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Entity/ShowEntityUpdateEventArgs.cs#L13-L104)：显示实体更新事件。

## 相邻模块

[基础设施](../overview/Infrastructure.md) · [Resource](../Resource/Resource.html) · [ObjectPool](../ObjectPool/ObjectPool.html)

分析对象仅为上述固定提交的 GameFramework C# 核心；不包含 UnityGameFramework 适配实现。
