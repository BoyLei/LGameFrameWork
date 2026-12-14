# 证据与验证边界

[评审正文](module-review.md) · [下一轮验收](next-round.md)

## 在哪里跑、什么是真的

- 在本机独立临时目录使用 .NET SDK 10.0.404，编译工作区 AddressableResources-Source/Runtime/*.cs 与框架 Core 源码（除 AssemblyInfo）。引用本机工程的 Unity.ResourceManager.dll，SHA-256 为 `7994a60ab30ce34d996b770db727ad41ac0a20daccc98a03d59e2a16dbaba067`。Unity 包目录为 Library/PackageCache/com.unity.addressables@1.21.21。
- 派生可控 AsyncOperationBase&lt;T&gt;，由验证夹具设置结果和状态，调用包内原始 InvokeCompletionEvent。使用真实泛型 / 无类型 AsyncOperationHandle 和其委托实现。Unity 对象的假 null、创建、销毁与时间均为替身；Addressables.LoadAssetAsync 和 Release 为可计数替身。故能证明所测 C# 分支和 SDK 监听机制，**不能证明引擎完整调度、资源实际卸载或设备耗时**。未修改 SDK 或使用正式资产。
- `python3 Tools/recycle_lint.py --check` 只读执行：6 类、0 诊断、0 自动补齐；不覆盖实例账本一致性。构建时有系统 CSSM_ModuleLoad 提示，构建成功，0 警告、0 错误。
- 下方是 16 个有界观察点（含缺陷与正常对照），不是“16 个产品验收全部通过”。每组独立释放和重建服务；除特意验证的重复 Init，均按规范初始化。当前配置：30 / 0 / 60 秒，池容量 16，预算 64 / 8 / 16。

| # | 输入与操作 | 观察结果 |
| --- | --- | --- |
| 1 | 同一底层操作分别用泛型及无类型句柄加减相同委托，再派发 | 无类型仍被调 1 次，泛型 0 次；剩 1 个监听 |
| 2 | Load 后关闭、重新初始化、新 Load，旧请求 Cancel，再派发旧、新结果 | 关服后原操作有 1 个监听；旧业务 0 次，新业务 1 次，总计 2 次底层释放调用 |
| 3 | 失败回调内再 Load 同一键，最多总计 3 次 | 一次派发中收到 3 个失败回调，底层加载仅 1 次 |
| 4 | 上例结束后、清扫前再 Load；待该次派发完毕、Tick 后再 Load | 之前总加载次数仍为 1，之后为 2 |
| 5 | 同键 Spawn A、B，A 取消，B 归还两次，再 TrySpawn | 一次加载，A/B 收到 0/1 次；归还 true/false，新借出成功，旧凭证失效 |
| 6 | 全局 Find 获取可写池，Put 仍在借出的物体，再 TrySpawn | 同一对象被再次借出，旧凭证失效且不能归还 |
| 7 | 正常归还后全局池 Get，ReleaseAllPools 并推进模拟时间 240 秒 | 库存为 0，克隆销毁及句柄释放调用均为 0 |
| 8 | 在 #7 的状态下 Release 整个服务 | Operations.cs:525 抛 KeyNotFoundException，底层释放 0 次 |
| 9 | 外部 Destroy → 同帧 Recycle → 对象模拟失效 → TrySpawn 未命中 → 轮扫前 Release | 不借助全局池越权也可到达相同异常，底层释放 0 次 |
| 10 | #9 的唯一区别：关服前加一次能确认该实例的 Tick | 关闭无此异常，底层释放 1 次 |
| 11 | Recycle → ReleasePool → 推进 90 秒、仍未模拟死亡 → 确认死亡后分别等 29 / 30 秒 | 已提交 Destroy；确认前、确认后 +29 / +30 秒累计底层释放为 0 / 0 / 1 |
| 12 | 两次成功交付同一普通资源，首个回调抛异常；归还三次并轮扫 | 回调 2 次、报告 1 次；三次归还 true/true/false，底层首归还后 0 次、次归还后 1 次 |
| 13 | 同地址 12 次 Prewarm，每次 2 个，统一完成后推进两次 Tick | 新增克隆 12 / 12；回调 12 次；底层加载 1 次，超出容量后提交 8 次 Destroy |
| 14 | 空池同键 24 次 Spawn，完成时都不归还 | 一次底层加载，一轮派发创建并交付 24 个 |
| 15 | Spawn 后关闭，随后派发迟到结果 | 业务回调 0 次，实例化 0 次，底层释放调用 1 次 |
| 16 | 非标准调用：绕过 AppMain 连续两次 Init，中间保留一次已交付 Spawn 且未关闭旧服务 | 关闭后旧句柄底层释放调用 0 次 |

## 可复核的引擎与工程边界

- SDK 的源文件相对上述包目录 Runtime/ResourceManager/：AsyncOperations/AsyncOperationHandle.cs:387–391、AsyncOperations/AsyncOperationBase.cs:307–316、330–334、393–399 和 Util/DelegateList.cs:27–59、62–99。SDK 行为只对这一版本和本机 DLL 作结论。
- 已检查而未重复运行：[EntitySessionTests.cs:322–554](../../../../Assets/Game/Tests/PlayMode/EntitySessionTests.cs#L322) 有共享取消、失败、请求复用、在途关闭、回调内关闭等测试；[QualityResourceConfigTests.cs:209–273](../../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs#L209) 检查配置与登记隔离。旧 ResourceServiceTests 不是当前游戏主链的验收。
- 未启动 Unity、未跑 EditMode / PlayMode、未打包、未接远程内容或做设备内存与 GC 采样。没有把模拟秒数、调用次数换算成帧耗时或物理内存。复现用临时程序，不是已并入工程的回归测试。
