# ObjectPool｜源码架构图谱

管理器不是工厂，池也不会替你创建业务对象。调用者先构造包装对象并注册。单取池保证同一个条目同时只借给一方；多取池允许多个调用方借同一条目，适合共享已加载资产，而非自动克隆 Prefab。

## 图纸

### 对象池｜租借、归还与真正释放
[放大 SVG](architecture.svg) · [可编辑 DOT](architecture.mmd)
![对象池｜租借、归还与真正释放](architecture.svg)

### 对象池｜类型、对象与业务目标
[放大 SVG](classes.svg) · [可编辑 DOT](classes.dot)
![对象池｜类型、对象与业务目标](classes.svg)

## 一次租借的完整路径
1. 管理器用类型与名字定位池。泛型和运行时 Type 两条创建入口最终都进入内部注册逻辑，重复建同键池会报错。[ObjectPoolManager L1233–1297](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.cs#L1233-L1297)
2. Register 将一个 Object<T> 同时放入名字多映射和 Target 字典。spawned=true 从 1 开始并触发 OnSpawn；超容量会尝试 Release，但**不是**拒绝注册的硬上限。[ObjectPoolManager.ObjectPool L191–210](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L191-L210) [ObjectPoolManager.Object L123–143](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.Object.cs#L123-L143)
3. Spawn(name) 按名字遍历，第一个符合 multi-spawn 或未占用的条目被获取，否则返回 null；Unspawn(T) 转向 Target 查表。计数加减并更新 UTC 时间；重复归还会在 OnUnspawn 执行且计数减为负后抛错，不是静默幂等。[ObjectPoolManager.ObjectPool L248–323](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L248-L323) [ObjectPoolManager.Object L154–195](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.Object.cs#L154-L195)
4. 自动淘汰按 realElapseSeconds 推进；先筛选空闲、非 Locked、自定义可释放的条目。默认算法先取**所有**过期条目，再按低 Priority、较早 LastUseTime 补足数量；自定义筛选得到的结果仍逐个复核。Shutdown 则对每个已登记条目 Release(true)，不能假设仍借出的对象会被保留。[ObjectPoolManager.ObjectPool L416–444](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L416-L444) [ObjectPoolManager.ObjectPool L473–507](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L473-L507) [ObjectPoolManager.ObjectPool L536–637](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L536-L637)
## 边界
Target 是业务目标，T 是继承 ObjectBase 的业务包装，Object<T> 是池内计数条目；后两者都可以归还 ReferencePool，而真实 Target 怎样释放取决于 T.Release。GetAllObjectInfos 返回状态快照，不是新的借用。这里没有 Unity Destroy 检测，没有异步 owner 取消；同一个 Target 不应被重复注册。[ObjectPoolManager.Object L189–194](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.Object.cs#L189-L194) [ObjectPoolManager.ObjectPool L191–205](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L191-L205) [ObjectPoolManager.ObjectPool L522–535](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L522-L535)
相关：[Resource 的双池](../Resource/Resource.html)。

## 源码索引
以下覆盖本模块所有 .cs 文件；嵌套类型保留所属类型前缀，回调和事件参数按文件名索引。

- [IObjectPool](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/IObjectPool.cs#L1-L218)
- [IObjectPoolManager](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/IObjectPoolManager.cs#L1-L751)
- [ObjectBase](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectBase.cs#L1-L207)
- [ObjectInfo](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectInfo.cs#L1-L122)
- [ObjectPoolBase](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolBase.cs#L1-L152)
- [ObjectPoolManager.Object](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.Object.cs#L1-L196)
- [ObjectPoolManager.ObjectPool](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L1-L637)
- [ObjectPoolManager](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.cs#L1-L1303)
- [ReleaseObjectFilterCallback](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ReleaseObjectFilterCallback.cs#L1-L22)
