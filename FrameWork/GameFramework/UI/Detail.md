# UI｜模块源码导读

UIManager 统一租借窗口实例；UIGroup 管理一组窗口的顺序、遮盖和暂停。窗口归属组，但实例池不属于组。

## 架构图：一次操作如何完成

![运行时路径](architecture.svg)

[可编辑 Mermaid](architecture.mmd)。箭头表示调用或回调，不代表线程切换。

## 类图：谁保存谁、谁调用谁

![类型关系](classes.svg)

[可编辑 DOT](classes.dot)。空心三角为继承／实现；实心菱形所在的一端维护容器或字段，不表示对底层资产独占。节点中的类型名省略命名空间；私有嵌套类型按下方文件辨认。

## 源码里容易读错的边界

1. 同一资源可多次打开；serialId 标识一次打开，assetName 是按名称租借实例的键。池由 SetObjectPoolManager 创建，全组共享。
2. Refresh 从链表头开始：先 OnDepthChanged，再根据全组 Pause、前面窗口的 PauseCoveredUIForm 以及是否已有顶层逐个触发 OnCover/OnReveal、OnPause/OnResume。遮盖与暂停不是同一个状态。RefocusUIForm 可改变排列。
3. 关闭时，UIGroup.RemoveUIForm 在从组中移除目标前，若未遮盖先 OnCover，若未暂停再 OnPause；返回后 UIManager 调用 OnClose、Refresh、可选完成通知，然后才入回收队列。之后 Update 先 OnRecycle 再 Unspawn。真正淘汰才调用 helper 释放资源及实例。Shutdown 清队列，不执行普通回收循环。
4. 加载中的关闭是逻辑取消；普通资源失败发失败事件或抛异常。InternalOpenUIForm 把创建/生命周期异常转成失败事件或重抛，未实现通用回滚。LoadAssetFailureCallback 未显式归还 OpenUIFormInfo。

## 关键实现入口

- [UIManager.cs · L211–254](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L211-L254)
- [UIManager.cs · L723–767](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L723-L767)
- [UIManager.cs · L780–839](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L780-L839)
- [UIManager.cs · L940–1026](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L940-L1026)
- [UIManager.UIGroup.cs · L1–517](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.UIGroup.cs#L1-L517)

## 源文件与类型清单

**管理器、契约、嵌套实现与参数**

- [IUIForm.cs · L13–132](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/IUIForm.cs#L13-L132)：界面接口。
- [IUIFormHelper.cs · L13–38](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/IUIFormHelper.cs#L13-L38)：界面辅助器接口。
- [IUIGroup.cs · L15–121](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/IUIGroup.cs#L15-L121)：界面组接口。
- [IUIGroupHelper.cs · L13–21](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/IUIGroupHelper.cs#L13-L21)：界面组辅助器接口。
- [IUIManager.cs · L18–382](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/IUIManager.cs#L18-L382)：界面管理器接口。
- [UIManager.OpenUIFormInfo.cs · L12–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.OpenUIFormInfo.cs#L12-L78)：
- [UIManager.UIFormInstanceObject.cs · L17–60](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.UIFormInstanceObject.cs#L17-L60)：界面实例对象。
- [UIManager.UIGroup.UIFormInfo.cs · L17–85](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.UIGroup.UIFormInfo.cs#L17-L85)：界面组界面信息。
- [UIManager.UIGroup.cs · L17–517](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.UIGroup.cs#L17-L517)：界面组。
- [UIManager.cs · L18–1059](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/UIManager.cs#L18-L1059)：界面管理器。

**事件参数**（图中按通知族归组；不是独立服务）

- [CloseUIFormCompleteEventArgs.cs · L13–91](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/CloseUIFormCompleteEventArgs.cs#L13-L91)：关闭界面完成事件。
- [OpenUIFormDependencyAssetEventArgs.cs · L13–143](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/OpenUIFormDependencyAssetEventArgs.cs#L13-L143)：打开界面时加载依赖资源事件。
- [OpenUIFormFailureEventArgs.cs · L13–117](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/OpenUIFormFailureEventArgs.cs#L13-L117)：打开界面失败事件。
- [OpenUIFormSuccessEventArgs.cs · L13–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/OpenUIFormSuccessEventArgs.cs#L13-L78)：打开界面成功事件。
- [OpenUIFormUpdateEventArgs.cs · L13–117](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/UI/OpenUIFormUpdateEventArgs.cs#L13-L117)：打开界面更新事件。

## 相邻模块

[基础设施](../overview/Infrastructure.md) · [Resource](../Resource/Resource.html) · [ObjectPool](../ObjectPool/ObjectPool.html)

分析对象仅为上述固定提交的 GameFramework C# 核心；不包含 UnityGameFramework 适配实现。
