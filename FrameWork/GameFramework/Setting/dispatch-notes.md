## Setting｜方法分派判读

GetObject 的泛型版本对接 ISettingHelper 的泛型重载，不经过运行时 Type 重载。HasSetting、RemoveSetting 和带默认值的 getter 都不是先查框架状态再读写存储，而是参数校验后直接委托相应的 helper 方法。存储文件、格式、写入时机由注入实现决定。无 helper 的 Shutdown 会像普通 Save 一样抛错。

- [注入、显式 Load / Save、关闭保存](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L49-L101)
- [Has 与 Remove](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L136-L181)
- [浮点写入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L352-L367)
- [对象读取四种重载](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/SettingManager.cs#L434-L518)
- [helper 契约](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Setting/ISettingHelper.cs#L16-L42)
