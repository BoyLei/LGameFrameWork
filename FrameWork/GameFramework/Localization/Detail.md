# Localization｜当前语言、系统语言与词典彼此独立

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [类图 DOT](classes.dot)

## 查询与换语言

Language 初始值为 Language.Unspecified，setter 拒绝再赋这个值。赋新语言只改字段；SystemLanguage 另向 ILocalizationHelper 查询，未注入会抛错。管理器没有“每种语言一个字典”的索引。若要把当前词典切到另一份语言包，调用方须安排替换，否则 AddRawString 遇到已有 key 会返回 false，并不会更新译文。切换字段也不会刷新已有界面。

以 `GetString("hp", 25)` 为例：先查原文，再用 Utility.Text.Format 填参数。无原文时返回带 `<NoKey>` 的文本；格式化异常返回带 `<Error>` 的诊断文本；直接 GetRawString 对不存在的合法键返回 null。空 key 抛错，写入 null 文本则变为空串。1–16 个参数是同一格式化流程的泛型重载，不是 16 个服务。Shutdown 不清词典，显式清空用 RemoveAllRawStrings。

### 从资源读，还是直接解析？
`ReadData(assetName)` 调用资源管理器的 `HasAsset`：普通资源走 `LoadAsset` 回调、磁盘二进制走 `LoadBinary` 回调、文件系统二进制则**同步**读入静态缓存并立即交给 helper。缓存按闭合泛型类型共享，不应把这段工作区作为长期持有的数据。已有文本或 byte 切片时，`ParseData` 直接调用解析 helper，不需要先走资源加载。文件格式和拆分策略属于接入层，不是管理器自带的协议。

资源读取有成功、失败、进度、依赖四类事件，不表示每个分支都会发出全部事件。标准事件参数在回调后归还引用池，不宜跨回调持有；普通资源成功回调在 `finally` 里交给 helper 释放资源对象。

此闭合类型是 DataProvider<ILocalizationManager>。负责解析的 helper 与只提供系统语言的 ILocalizationHelper 是两个不同接口。

## 类型与依赖

![类图](classes.svg)

空心三角指向基类或接口；实心菱形位于持有端。标注“依赖”的虚线表示调用或注入，不表示所有权。

## 对照源码

- [初始语言、setter 与系统语言](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L17-L70)
- [生命周期与 helper 注入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L158-L201)
- [查词、缺键与格式化错误](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L330-L369)
- [16 参数版本与词典写删](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/LocalizationManager.cs#L965-L1063)
- [语言枚举](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Localization/Language.cs#L13-L33)
- [共享读取分支与同步二进制缓存](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L182-L247)
- [资源回调、事件回收与 ReleaseDataAsset](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L496)

关联模块：[Config](../Config/Config.html)、[Resource](../Resource/Resource.html)。
