# Setting｜类型化设置门面，存储策略在 helper

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [类图 DOT](classes.dot)

## 一次设置如何持久化

1. 接入层先调用 SetSettingHelper。Manager 初始化时不加载任何数据；Count、Load、Save 和读写在缺少 helper 时都会抛出 GameFrameworkException。Load 和 Save 把 helper 的 bool 结果原样返回。
2. 例如 SetFloat("volume", 0.5f) 校验 helper 与键后，直接调用 helper.SetFloat。Manager 不维护自己的字典，不会因此再自动调用 Save。要在某个业务时点确认写盘，应显式 Save 并检查返回值；是否真的写盘、写入何处，本仓库的门面没有规定。
3. Getter 有带 / 不带默认值的重载，默认回退行为委托 helper；对象版本支持泛型或运行时 Type，后者还校验类型非 null。没有在门面把对象强制转为 JSON。GetAllSettingNames 提供数组或传入 List 版本。
4. Update 为空；Shutdown 主动调用 Save 但不处理返回值。若没有注入 helper，关闭也会抛错。和 Config 的资源读取不同，Setting 没有 DataProvider，也没有加载进度事件。

## 类型与依赖

![类图](classes.svg)

空心三角指向基类或接口；实心菱形位于持有端。标注“依赖”的虚线表示调用或注入，不表示所有权。

## 对照源码

- [空初始状态、关闭与加载保存](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L16-L101)
- [枚举与删除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L107-L182)
- [示例：类型化读写与默认值](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L311-L368)
- [对象重载的类型验证与委托](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L434-L564)
- [helper 的存储契约](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/ISettingHelper.cs#L16-L57)

关联模块：[Config](../Config/Config.html)、[DataNode](../DataNode/DataNode.html)。
