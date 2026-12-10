# Config｜一个配置键保留四种值视图

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [类图 DOT](classes.dot)

## 数据与时序

例如写入 `AddConfig("port","0012")`，一次调用分别执行 bool、int、float 的 TryParse，再连同原文存为一个私有值类型。所以 GetInt 返回 12，GetString 保留前导零，GetBool 得到 false；没有“先推断唯一类型”的过程。接入层也可直接给四个值。字符串键按 Ordinal 比较；重名返回 false，不覆盖。

缺失键的无默认值 getter 抛异常；带默认值的重载才回退，空键名本身非法。删除单键 / 清空分别使用 RemoveConfig / RemoveAllConfigs；模块的 Update、Shutdown 都是空实现，不能把 Shutdown 当作重新载入配置。

### 从资源读，还是直接解析？
`ReadData(assetName)` 调用资源管理器的 `HasAsset`：普通资源走 `LoadAsset` 回调、磁盘二进制走 `LoadBinary` 回调、文件系统二进制则**同步**读入静态缓存并立即交给 helper。缓存按闭合泛型类型共享，不应把这段工作区作为长期持有的数据。已有文本或 byte 切片时，`ParseData` 直接调用解析 helper，不需要先走资源加载。文件格式和拆分策略属于接入层，不是管理器自带的协议。

资源读取有成功、失败、进度、依赖四类事件，不表示每个分支都会发出全部事件。标准事件参数在回调后归还引用池，不宜跨回调持有；普通资源成功回调在 `finally` 里交给 helper 释放资源对象。

此闭合类型是 DataProvider<IConfigManager>。IConfigHelper 只作为空接口被保存，实际解析职责在 IDataProviderHelper<IConfigManager>。

## 类型与依赖

![类图](classes.svg)

空心三角指向基类或接口；实心菱形位于持有端。标注“依赖”的虚线表示调用或注入，不表示所有权。

## 对照源码

- [初始化、容器与 provider](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L17-L32)
- [生命周期及 helper 注入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L120-L162)
- [getter 缺键语义](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L292-L325)
- [四值转换、唯一键及移除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.cs#L415-L487)
- [ConfigData 的四项只读字段](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Config/ConfigManager.ConfigData.cs#L15-L61)
- [共享读取分支与同步二进制缓存](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L182-L247)
- [内存解析与切片边界](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L253-L374)
- [资源回调、事件回收与 ReleaseDataAsset](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L496)

关联模块：[Resource](../Resource/Resource.html)、[DataTable](../DataTable/DataTable.html)、[Setting](../Setting/Setting.html)。
