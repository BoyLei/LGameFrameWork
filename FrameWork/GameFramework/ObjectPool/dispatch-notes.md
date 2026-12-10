# ObjectPool 方法调用证据

箭头表示方法调用、宿主事件回调或明确标注的分支；不是线程切换。类图上的“继承”另行标注。

- 创建池重载收敛于类型与名称键；重复键不覆盖。 [ObjectPoolManager.cs L1249–1297](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.cs#L1249-L1297)
- 注册时可带已有借用；Spawn 按名字选条目；Unspawn 按 Target，不是淘汰。超容量且本条目归还后无借用才尝试释放。 [ObjectPoolManager.ObjectPool.cs L191–322](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L191-L322)
- OnUnspawn 比减计数先执行，重复归还不是幂等。 [ObjectPoolManager.Object.cs L123–195](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.Object.cs#L123-L195)
- 释放回查使用中、Locked、自定义保护，关闭时走 Release(true)。 [ObjectPoolManager.ObjectPool.cs L401–640](https://github.com/BoyLei/GameFramework/blob/d0c010b05167c58e92350449d04864a91ca13fd2/GameFramework/ObjectPool/ObjectPoolManager.ObjectPool.cs#L401-L637)
