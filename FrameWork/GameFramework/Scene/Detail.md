# Scene｜模块源码导读

不管理 GameObject 或实例池。SceneManager 按场景资源名记账，实际装卸通过 IResourceManager 完成。

## 架构图：一次操作如何完成

![运行时路径](architecture.svg)

[可编辑 Mermaid](architecture.mmd)。箭头表示调用或回调，不代表线程切换。

## 类图：谁保存谁、谁调用谁

![类型关系](classes.svg)

[可编辑 DOT](classes.dot)。空心三角为继承／实现；实心菱形所在的一端维护容器或字段，不表示对底层资产独占。节点中的类型名省略命名空间；私有嵌套类型按下方文件辨认。

## 源码里容易读错的边界

1. LoadScene 拒绝同名已加载、加载中、卸载中的请求；UnloadScene 拒绝同名加载中、卸载中、未加载的请求。不同场景名并非全局互斥。
2. SceneIsLoaded 衡量本地生命周期；HasScene 调 IResourceManager.HasAsset，只判断资源是否存在。卸载期间 Loaded 与 Unloading 会同时为真，这三张表不是互斥枚举。
3. Load/Unload 的**失败回调**都先撤销进行中标记，再通知或抛错。宿主报告卸载失败后，SceneManager 仍记为 loaded，但 ResourceLoader 此前已删除 scene → asset 映射，且不恢复它。直接重试会再次记作 unloading，随即因缺映射同步抛错，留下新的 unloading 标记。进度与依赖回调不是完成信号。
4. Update 为空；Shutdown 对已加载且未在卸载的名称调用 UnloadScene，随后清空三张表，不等待回调。这里没有主动场景、切换过渡 UI、实体清理或取消正在加载场景的接口。

## 关键实现入口

- [SceneManager.cs · L19–49](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L19-L49)
- [SceneManager.cs · L158–184](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L158-L184)
- [SceneManager.cs · L319–322](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L319-L322)
- [SceneManager.cs · L359–433](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L359-L433)
- [SceneManager.cs · L435–508](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L435-L508)

## 源文件与类型清单

**管理器、契约、嵌套实现与参数**

- [ISceneManager.cs · L17–160](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/ISceneManager.cs#L17-L160)：场景管理器接口。
- [SceneManager.cs · L17–508](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L17-L508)：场景管理器。

**事件参数**（图中按通知族归组；不是独立服务）

- [LoadSceneDependencyAssetEventArgs.cs · L13–104](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/LoadSceneDependencyAssetEventArgs.cs#L13-L104)：加载场景时加载依赖资源事件。
- [LoadSceneFailureEventArgs.cs · L13–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/LoadSceneFailureEventArgs.cs#L13-L78)：加载场景失败事件。
- [LoadSceneSuccessEventArgs.cs · L13–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/LoadSceneSuccessEventArgs.cs#L13-L78)：加载场景成功事件。
- [LoadSceneUpdateEventArgs.cs · L13–78](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/LoadSceneUpdateEventArgs.cs#L13-L78)：加载场景更新事件。
- [UnloadSceneFailureEventArgs.cs · L13–65](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/UnloadSceneFailureEventArgs.cs#L13-L65)：卸载场景失败事件。
- [UnloadSceneSuccessEventArgs.cs · L13–65](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/UnloadSceneSuccessEventArgs.cs#L13-L65)：卸载场景成功事件。

## 相邻模块

[基础设施](../overview/Infrastructure.md) · [Resource](../Resource/Resource.html)

分析对象仅为上述固定提交的 GameFramework C# 核心；不包含 UnityGameFramework 适配实现。
