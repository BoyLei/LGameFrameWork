## DataNode｜方法分派判读

自定义起点的静态类型为 IDataNode，具体 GetChild、GetOrAddChild、SetData 由传入节点类型决定；图上 DataNode 是框架默认的实现，不代表 Manager 强转自定义起点为该私有类。节点既实现公开 IDataNode，又显式实现 IReference.Clear：普通 Clear 不清名字/父引用，归池版才清。Variable 自己也实现 IReference，替换值时走其实际类型的 Clear。

- [读写经 IDataNode 分派](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.cs#L88-L163)
- [路径查找及删除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.cs#L178-L279)
- [泛型读取、赋值和归还旧值](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L102-L138)
- [子节点补建与池](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L221-L239)
- [两种 Clear 及删除](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L282-L381)
