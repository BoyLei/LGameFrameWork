# FileSystem 方法调用证据

箭头表示方法调用、宿主事件回调或明确标注的分支；不是线程切换。类图上的“继承”另行标注。

- 创建与挂载都通过注入的流辅助器；销毁先关闭流，再根据标志删除物理文件。 [FileSystemManager.cs L137–251](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystemManager.cs#L137-L251)
- 片段读根据真实长度限定读取，不等于把整个物理文件读进内存。 [FileSystem.cs L494–769](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L494-L769)
- 权限和参数错误抛异常；容量不足或分配失败返回 false。 [FileSystem.cs L807–865](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L807-L865)
- 删除、覆盖回收逻辑块；分配可拆空块或扩流，但删除不收缩物理流。 [FileSystem.cs L1062–1330](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/FileSystem/FileSystem.cs#L1062-L1330)
