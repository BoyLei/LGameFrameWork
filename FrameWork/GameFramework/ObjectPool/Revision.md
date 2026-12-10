# 对象池：双索引登记不是原子操作

- Register 先按 Name 写入允许多值的索引，再向按 Target 的字典 Add。若 Target 重复，第二步抛错，不撤销第一步；按名字仍可能借到新条目，但按 Target 归还仍指向先登记的条目。不要把“同名允许多个”误解成“同 Target 可重复登记”。
- 正常释放由业务 T.Release 清理真实 Target；之后 T 与内部 Object<T> 由不同调用点先后归还 ReferencePool。Shutdown 的枚举来源是 Target 索引。

## 对照源码

- [ObjectPool：注册与两套索引写入](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L191-L205)
- [ObjectPool：按名取、按 Target 归还](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L258-L323)
- [ObjectPool：通常释放最终回收计数条目](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L416-L439)
- [ObjectPool：遍历 Target 索引关闭](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L547-L558)
- [Object：实际释放并归还业务包装](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.Object.cs#L185-L193)
