# FileSystem｜源码架构图谱

这是单个容器文件内的逻辑文件系统：逻辑名字对应数据块，不是操作系统目录树。Resource 可以选择用它存放资源，也可以绕开它直接使用普通文件。

## 图纸

### 虚拟文件系统｜从逻辑文件名到物理块
[放大 SVG](architecture.svg) · [可编辑 DOT](architecture.dot)
![虚拟文件系统｜从逻辑文件名到物理块](architecture.svg)

### 虚拟文件系统｜注册表、磁盘结构与流接口
[放大 SVG](classes.svg) · [可编辑 DOT](classes.dot)
![虚拟文件系统｜注册表、磁盘结构与流接口](classes.svg)

## 如何挂载、读写和回收
1. FileSystemManager 按正规化路径登记容器，禁止重复打开同一路径；必须先注入 IFileSystemHelper。创建不允许只读，挂载则以给定 access 打开现有流。Load 判头无效返回 null 时，管理器关闭流并抛异常。[FileSystemManager L137–225](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystemManager.cs#L137-L225)
2. 物理布局为表头、预留块表、预留名称表、对齐到 4096 字节的数据区。挂载先读表头与块表，遍历使用中的块读取名字并建立 name→blockIndex；空闲块按长度索引。获取 FileInfo 就能得到容器内的字节偏移和真实长度；不用把整个容器读进内存。[FileSystem L181–235](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L181-L235) [FileSystem L259–279](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L259-L279) [FileSystem L1359–1379](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L1359-L1379)
3. 写文件先检查权限和参数。文件数上限或无法分配块返回 false。分配器选择够用的最小空块，过大则拆分；没有合适空块则扩展流。先写内容，再 ProcessWriteFile 换块；覆盖复用旧名称索引并释放旧块，完成后 Flush。删除回收名称与块并尝试合并相邻空块，并不等于缩小物理文件。[FileSystem L807–860](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L807-L860) [FileSystem L1062–1202](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L1062-L1202) [FileSystem L1224–1297](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L1224-L1297)
4. Shutdown 关闭流、清理内存索引。DestroyFileSystem 的 deletePhysicalFile 控制是否额外删除物理容器；销毁一个容器和删除容器内一个逻辑文件是不同操作。[FileSystem L238–254](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L238-L254) [FileSystemManager L232–249](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystemManager.cs#L232-L249)
## 边界
这里的 FileInfo 是 GameFramework.FileSystem.FileInfo，不是 System.IO.FileInfo。实现用了静态缓存字节数组和有可变 Position 的流；不能从接口推导出并行读写安全或崩溃事务保证。Container 并不负责下载、版本判断或资产引用计数。[FileSystem L19–48](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L19-L48) [FileSystem L807–860](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L807-L860)
相关：[Resource](../Resource/Resource.html)。

## 源码索引
以下覆盖本模块所有 .cs 文件；嵌套类型保留所属类型前缀，回调和事件参数按文件名索引。

- [CommonFileSystemStream](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/CommonFileSystemStream.cs#L1-L162)
- [FileInfo](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileInfo.cs#L1-L94)
- [FileSystem.BlockData](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.BlockData.cs#L1-L76)
- [FileSystem.HeaderData](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.HeaderData.cs#L1-L105)
- [FileSystem.StringData](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.StringData.cs#L1-L70)
- [FileSystem](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L1-L1381)
- [FileSystemAccess](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystemAccess.cs#L1-L38)
- [FileSystemManager](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystemManager.cs#L1-L283)
- [FileSystemStream](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystemStream.cs#L1-L135)
- [IFileSystem](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/IFileSystem.cs#L1-L277)
- [IFileSystemHelper](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/IFileSystemHelper.cs#L1-L24)
- [IFileSystemManager](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/IFileSystemManager.cs#L1-L82)
