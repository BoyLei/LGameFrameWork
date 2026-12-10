# 数据表：在途读取可能回到已移除的旧表

- 销毁只关闭旧表（其实现只清表字典）并移出注册表，不取消旧 provider 的异步读取。资源对象／磁盘裸二进制的读取回调仍使用绑定的旧表；同名新表有不同 provider，不会接管旧请求。是否写行由 helper 决定。容器内裸二进制的同步分支不经过这一晚到回调。
- 这是源码可见的可能路径，不保证单个运行环境中一定出现；没有修改库行为。

## 对照源码

- [DataTableBase：以当前表作为 owner 建 provider](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableBase.cs#L29-L37)
- [DataTableManager：先关闭，再从注册表删除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L496-L505)
- [DataTable：Shutdown 只清字典](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L495-L501)
- [DataProvider：资源路由](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L194-L216)
- [DataProvider：普通资源向固定 owner 交付](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L432)
- [DataProvider：裸二进制向固定 owner 交付](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L470-L496)
