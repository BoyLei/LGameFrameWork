## Config｜方法分派判读

接口上的 `ReadData` 和 `ParseData` 由 ConfigManager 的具体实现委托给 provider；注入的 IConfigHelper 是空接口，解析实际调用 IDataProviderHelper<IConfigManager>。AddConfig 不覆盖已有键；空键在 GetConfigData 抛错，带默认值的读法也不会吞掉空键错误。RemoveAllConfigs 才清字典，父类生命周期分派到 ConfigManager.Shutdown 不会清字典。直接 ParseData 的 false 原样返回，不会发 ReadDataFailure。


**不经过失败事件的路径。** `HasAsset` 返回不支持的状态（含不存在）、文件系统二进制同步读取实际长度与预期不符时，直接抛异常，即使订阅了 `ReadDataFailure` 也不会收到通知。普通资源或磁盘二进制的**加载失败回调**才按订阅情况决定通知或抛异常；在成功回调中 helper 返回 false 或抛异常也走这一处理方式。直接 `ParseData` 不发读取事件。普通资源加载成功回调的 `finally` 总会尝试释放资源对象；事件参数只在订阅委托正常返回后归池。

- [输入入口委托](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L184-L284)
- [Shutdown 空实现](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L120-L130)
- [整数查询](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L330-L351)
- [增删与私有查找](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L415-L485)
- [ReadData 四个资源条件及文件系统同步分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L182-L247)
- [ParseData 文本与二进制边界验证](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L264-L374)
- [资源回调、错误事件与释放](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L496)
