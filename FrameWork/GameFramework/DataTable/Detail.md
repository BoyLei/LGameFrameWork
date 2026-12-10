# DataTable｜表注册、整表读取和单行解析是三个层次

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [类图 DOT](classes.dot)

## 注册、读取、查询

1. Manager 以 TypeNamePair(行类型, 表名) 注册；同类型可以有不同名字。创建前必须注入资源管理器和 IDataProviderHelper<DataTableBase>；同键重复创建抛错。泛型重载直接 new 表，运行时 Type 重载通过 MakeGenericType / Activator 创建。IDataTableHelper 只是此版本保存的空接口，不负责解析。
2. 表基类负责整表 ReadData / ParseData；整表 helper 得到的是该表，不是全局 manager。针对每行，AddDataRow 新建 T，交给具体行类型 ParseDataRow(text 或 byte 切片)。返回 false 不入表；若解析成功却重复 Id，会抛框架异常而非覆盖。表本身未提供按整批自动回滚的事务。
3. 按 Id 在字典中查询；Predicate 重载遍历匹配。筛选 / 排序可返回数组，或填入调用方 List。最小及最大 Id 行在插入时更新；删除任一极值会重扫余下的行，非极值无需重扫。
4. DestroyDataTable 先 Shutdown 再移出注册表。注意 Shutdown 仅清字典，不等同于 RemoveAllDataRows（后者还置空两个极值引用）；销毁后不应继续把旧表引用当作有效表使用。

### 从资源读，还是直接解析？
`ReadData(assetName)` 调用资源管理器的 `HasAsset`：普通资源走 `LoadAsset` 回调、磁盘二进制走 `LoadBinary` 回调、文件系统二进制则**同步**读入静态缓存并立即交给 helper。缓存按闭合泛型类型共享，不应把这段工作区作为长期持有的数据。已有文本或 byte 切片时，`ParseData` 直接调用解析 helper，不需要先走资源加载。文件格式和拆分策略属于接入层，不是管理器自带的协议。

资源读取有成功、失败、进度、依赖四类事件，不表示每个分支都会发出全部事件。标准事件参数在回调后归还引用池，不宜跨回调持有；普通资源成功回调在 `finally` 里交给 helper 释放资源对象。

此处静态缓冲区属于 DataProvider<DataTableBase>，所以不同行类型的表也共享它。

## 类型与依赖

![类图](classes.svg)

空心三角指向基类或接口；实心菱形位于持有端。标注“依赖”的虚线表示调用或注入，不表示所有权。

## 对照源码

- [表注册及两套创建入口](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L322-L387)
- [注销操作](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.cs#L496-L508)
- [基类及 provider 构造](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableBase.cs#L16-L39)
- [行解析契约](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/IDataRow.cs#L13-L40)
- [行筛选与排序](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L173-L333)
- [解析、删除、极值更新](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L373-L475)
- [Shutdown 与重复 Id 判定](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataTable/DataTableManager.DataTable.cs#L498-L524)
- [共享读取分支与同步二进制缓存](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L182-L247)
- [资源回调、事件回收与 ReleaseDataAsset](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/Base/DataProvider/DataProvider.cs#L402-L496)

关联模块：[Config](../Config/Config.html)、[Resource](../Resource/Resource.html)。
