## DataTable｜方法分派判读

调用方若持有 `IDataTable<T>`，索引器进一步调用具体表的 GetDataRow(id)；若持有 DataTableBase，AddDataRow 和 Shutdown 都通过抽象方法落到私有嵌套类。运行时 Type 的创建入口会先查 IDataRow 可赋值，再 MakeGenericType / Activator.CreateInstance；行类型仍受 class、IDataRow、new() 的约束。资源错误沿 provider 的 ReadDataFailure / 异常分支返回；直接 ParseData 不发读取事件。RemoveAllDataRows 清空字典和极值，Shutdown 仅清字典。

- [创建入口与运行时闭包](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L322-L385)
- [销毁入口落点](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L496-L507)
- [基类抽象方法与 provider 注入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableBase.cs#L239-L302)
- [索引器与按 ID 查询](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L65-L144)
- [创建行、调用行解析器与错误处理](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L373-L428)
- [生命周期与插入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L470-L522)
- [ReadData 四个资源条件及文件系统同步分支](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L182-L247)
- [ParseData 文本与二进制边界验证](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L264-L374)
- [资源回调、错误事件与释放](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L496)

### 旧回调与用旧引用销毁是两件事

已经派发的读取回调仍绑定旧 provider，不会把行写进新表；但 DestroyDataTable(oldTable) 用行类型和名字查当前注册表，不比较对象身份。旧表销毁、同键重建之后，再传旧引用可能销毁新表。[销毁重载](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L455-L477) · [按键查表与关闭](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L496-L505)
