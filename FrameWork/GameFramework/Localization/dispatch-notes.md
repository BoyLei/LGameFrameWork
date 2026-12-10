## Localization｜方法分派判读

读取和直接解析委托给 provider；解析实现自己回调 owner 写入译文，框架不替换既有键。Language setter 只写字段，既不调用 ReadData 也不清字典；SystemLanguage getter 单独转发 `ILocalizationHelper.SystemLanguage`，未注入时抛错。清词典调用 RemoveAllRawStrings；Shutdown 无清理操作。


**不经过失败事件的路径。** `HasAsset` 返回不支持的状态（含不存在）、文件系统二进制同步读取实际长度与预期不符时，直接抛异常，即使订阅了 `ReadDataFailure` 也不会收到通知。普通资源或磁盘二进制的**加载失败回调**才按订阅情况决定通知或抛异常；在成功回调中 helper 返回 false 或抛异常也走这一处理方式。直接 `ParseData` 不发读取事件。普通资源加载成功回调的 `finally` 总会尝试释放资源对象；事件参数只在订阅委托正常返回后归池。

- [语言字段、helper 分派](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L38-L69)
- [空 Shutdown](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L158-L169)
- [读取及解析入口](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L222-L322)
- [查询与格式化](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L330-L368)
- [词典写删](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L1004-L1063)
- [ReadData 四个资源条件及文件系统同步分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L182-L247)
- [ParseData 文本与二进制边界验证](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L264-L374)
- [资源回调、错误事件与释放](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L496)
