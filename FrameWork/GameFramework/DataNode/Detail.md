# DataNode｜路径树持有节点及其 Variable

![运行架构](architecture.svg)

[架构图 DOT](architecture.dot) · [类图 DOT](classes.dot)

## 例：写入 Player/Stats.HP

根为 `<Root>`，传入起点则按相对路径处理。点、斜杠、反斜杠都可分段，连续分隔符产生的空段被忽略。空路径指向起点；节点自己的名字不能包含这些分隔符。读时逐层在子节点列表按名字查找，GetNode 遇到缺失返回 null；GetData 对路径不存在则抛错，和“节点存在但没有数据”不同。

写操作沿路径 GetOrAddChild，然后在目标节点 SetData。节点接管 Variable 引用，并在替换时把旧值交回 ReferencePool，没有“同一引用跳过”的判断。调用方不应共享同一个可回收值给两个拥有者，或把刚读出的原值再原样 SetData。

移除子节点先从父列表摘除再 Release。普通 Clear 清值并递归释放孩子但保留当前节点身份；IReference.Clear 额外清除名称和父引用。因此 Manager.Clear 保留根节点，Shutdown 则把根也归池并置空。已移除的节点及旧值不应再使用。本模块是内存树，没有自动序列化、资源解析器或按帧刷新。

## 类型与依赖

![类图](classes.svg)

空心三角指向基类或接口；实心菱形位于持有端。标注“依赖”的虚线表示调用或注入，不表示所有权。

## 对照源码

- [根、分隔符及关闭](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.cs#L15-L59)
- [只读路径与自建路径](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.cs#L167-L222)
- [删除路径、清树及分割规则](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.cs#L236-L279)
- [节点创建与父引用](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L17-L86)
- [替换 Variable 与查找孩子](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L130-L180)
- [补建与枚举孩子](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L193-L270)
- [删除、递归回收](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L282-L331)
- [命名约束与池回收入口](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/DataNode/DataNodeManager.DataNode.cs#L357-L381)

关联模块：[Setting](../Setting/Setting.html)、[Config](../Config/Config.html)。
