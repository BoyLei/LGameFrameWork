# 评审范围和验收

[评审入口](module-review.md) · [看图](index.html) · [验证](module-tests.md)

**目标**：判断 Project3D 现役资源层能否可靠地合并请求、分离所有权、处理取消/复用/退出，并给出可核对的架构图、类图与修复顺序。这里的“完成”只指评审，不指问题已修复。

## 快照

2026-12-13，本地 main，HEAD 为 `89d1c81822e25d115b74c5b31e465051f90cf4fd`，检查时较本地 origin/main 跟踪引用领先 7 个提交；未拉取远端。基于当时磁盘内容，**不能只用 git show HEAD 还原**。Unity 2022.3.62f3c1，Addressables 1.21.21，以 ProjectVersion.txt、Packages/manifest.json、包锁与本机包目录为准。

| 涉及工作区差异 | Git 内容哈希前 10 位 / 说明 |
| --- | --- |
| AddressableResources-Source/Runtime/PrefabRecord.cs | d3c1e42c78，改继承 Recyclable |
| 同目录 ResourceManager.cs / ResourceManager.Operations.cs | 8a578b794e / f07c797eff，改接 ExceptionService |
| Game/Runtime/Features/Views/PrefabView.cs / ViewFactory.cs / ViewObject.cs | 7c088dc00d / 0fd69cbbc4 / d67fa640e4，托管借还、凭证与异常出口 |
| LGameFramework/Runtime/Core/Recyclable.cs / RecycleFactory.cs | 8737301433（未跟踪） / 2f2c81a38e；一并按本地 IRecycle、FactoryBase 读取 |

实体、部分测试、地址生成文件也有本地变化。新 EntityViewAddresses.Generated.cs 的数组为空。未以无关项目设置、外部库、旧验收或设计稿代替实际代码；未把未接入的 ViewScheduling 设想画成现役资源调度。旧版 [ResourceService 评审](../../../ResourceSystem/module-review.md) 和 [原模块交接](../../../ResourceSystem/next-round.md) 保持不变。

## 分区与验收

- [x] 装配：核对入口、Game 消费点、配置和会话退出；区别游戏路径与示例路径。
- [x] 请求：检查共享句柄、完成事件、owner、取消、重入、退订、迟到和异常报告。用有限次数重试观察事件循环，不做无界压测。
- [x] 资源：核对两种 RefCount、借出版本、缓存与销毁时序、池接口；验证典型正常路径和反例。
- [x] 交付：源码定位、影响、最小修法、测试边界、双图与下一轮验收清单。
- 不改生产代码、配置、原文档、Unity 资产或仓库状态；不启动/占用 Editor，不提交。设备、正式 Bundle、远程内容和内存验证不在本轮实测范围内。
