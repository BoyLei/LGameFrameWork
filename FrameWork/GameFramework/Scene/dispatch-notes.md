# 具体方法分派

[场景装卸与回调](dispatch.svg)。正在装载时不允许卸载同名场景，本模块没有取消加载接口。IResourceHelper 是宿主卸载边界。

- [Scene/SceneManager.cs L359–508](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L359-L508)
- [Resource/ResourceManager.cs L1720–1772](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.cs#L1720-L1772)
- [Resource/ResourceManager.ResourceLoader.cs L365–451](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L365-L451)
- [Resource/ResourceManager.ResourceLoader.LoadSceneTask.cs L29–83](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.LoadSceneTask.cs#L29-L83)

[事件参数逐类继承图](classes-events.svg) · [Base/GameFrameworkEventArgs.cs L11–23](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/GameFrameworkEventArgs.cs#L11-L23)

- 读卸载图时需要同时看两个所有者：SceneManager 的 loaded/unloading 与 ResourceLoader 的 scene → asset 映射不是同一份状态。宿主失败回调只修外层标记，后续同步异常不触发该失败回调。见 [外层卸载登记](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L416-L432)、[资源层移除映射并调用宿主](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Resource/ResourceManager.ResourceLoader.cs#L430-L449)、[外层失败回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L494-L505)。

### 加载失败与“可重试”不能画等号

依赖失败使 SceneManager 移除 loading；若父加载任务未终止、回调正常返回且原请求后来成功，仍可能登记 loaded。HasScene 只检查 HasAsset 不是 NotExist，不保证可加载。卸载失败后映射已消费的风险是独立的另一条路径。[检查](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L319-L322) · [成功回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L435-L444) · [失败回调](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Scene/SceneManager.cs#L447-L459)
