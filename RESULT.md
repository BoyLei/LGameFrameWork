# 资源配置与应用生命周期交付

## 实现

- 新增 `Assets/Game/Runtime/Settings/GameQualityLevel.cs`、`GameQualitySettings.cs` 和生成的 `ResConfig.cs`。全局品质默认 Medium，由应用启动时读取。使用 `GameQualityLevel` 命名以避免与 Unity 2022.3 的 `UnityEngine.QualityLevel` 冲突。运行中的资源服务继续用本次启动的配置。Unity Editor 禁用 Domain Reload 时，静态品质值可能在多次进入 Play Mode 时保留。
- 新增 `Config/ResourceQuality.json`、`Tools/generate_resource_config.py` 和 `Docs/ResourceSystem/resource-config.md`。三档初始值一致，逐地址池当前为空。生成工具验证完整字段、数值范围、逐档继承和预热约束，先验证再原子写入。
- `Assets/Game/Runtime/Bootstrap/AppMain.cs` 和 `UnityAppEntry.cs` 装配并驱动 `ResourceManager`。`AppMain.RequestStop` 停止接单，资源确认实例销毁、加载和句柄收尾以后撤下全局实例。入口直接销毁时尽力提交实例和服务自有节点的销毁，保留尚未确认可释放的句柄并记录中断。游戏程序集引用 `AddressableResources.Runtime`。旧资源服务、示例和测试保留。
- `ResourceManager.cs`、`ResourceManager.Operations.cs`、`ObjectPoolManager.cs` 改用显式的启动配置、帧调度和宿主所有权。新增具体类型 `ResourceConfiguration.cs`，移除只服务 Inspector 的 `PoolQuality.cs` 及对应 meta。保留 `Spawn`、`Load`、借还、预热、清池、取消及销毁确认前保持 Prefab 引用的接口约定。
- 新增 `Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs` 与独立的 Game EditMode 测试程序集。同步仓库入口、README、工程规范、模块 DESIGN、HANDOFF 和续谈交接文档。保留续谈文档的接入前记录。新增 Unity 资产有对应 meta。
- `Tools/validate_framework.py` 将导入资源运行时纳入依赖方向检查。既有包版本检查与资产元数据检查保持原行为。

## 验证

- `python3 Tools/generate_resource_config.py` 与 `python3 Tools/generate_resource_config.py --check` 通过。临时 JSON 生成三组不同预算和未配置池容量，并验证默认 TTL 继承、逐档局部覆盖、显式继承、含中文及引号的地址、换档输出一致性。缺 Medium、预热超过容量和非法 TTL 各返回 1 并保留原输出。临时数据目录为 `/var/folders/lc/nk_1ysc10yqc4g9w163t229m0000gn/T/project3d-resource-generator.k8fa4hrj`。
- Unity 2022.3.62f3c1 的定向 EditMode 共 22/22 通过，其中 `QualityResourceConfigTests` 6 项、旧 `ResourceServiceTests` 16 项。使用原生 Editor 的 `-batchmode -nographics -runTests -testPlatform EditMode -testFilter 'LGame.Game.Tests.QualityResourceConfigTests|LGameFramework.Tests.ResourceServiceTests'`。XML 与日志见验证工程中的 `resource-config-editmode.xml`、`resource-config-editmode.log`。
- 同版本 Unity 的 PlayMode 使用真实 Addressables 1.21.21 和 Asset Database Fast Mode。以 `-batchmode -nographics -runTests -testPlatform PlayMode -testFilter 'ResourceBootstrapTests|CallbackTests'` 合并验证启动入口唯一、共享工厂帧末推进、显式跨帧关闭、实例销毁确认后释放 Prefab 句柄，以及回调、取消、回收、预热、池清理与记录复用。临时验证工程保留用例源码。第一次 PlayMode 中三个既有回归因临时驱动同时停了 Tick 和 LateUpdate 超时，已修正临时驱动。最终整轮 15/15 通过，其中 4 项为新启动与配置验证，11 项为资源和回收回归。直接销毁入口组件的用例额外确认宿主仍存活、自有节点已经销毁、Prefab 句柄在下一次明确确认前仍有效。最终 XML 与日志为 `resource-config-playmode-roots.xml`、`resource-config-playmode-roots.log`。
- 上述 Unity 命令均使用 `-projectPath /tmp/project3d-addressables-playmode.NVzC34`，这是原有资源验证工程，已同步本轮修改后的 Game、框架 Runtime 和提交的定向 EditMode 用例。临时的 PlayMode fixture 及友元声明只存在于验证工程，更新前的验证源码备份位于 `/var/folders/lc/nk_1ysc10yqc4g9w163t229m0000gn/T/project3d-resource-config-backup.fnxtvo52`。
- `python3 Tools/validate_framework.py` 退出码 1。使用 `git show HEAD:Tools/validate_framework.py` 提取旧版，仅在临时副本中将路径定位到同一工作区，运行后复现同样的两条错误。Git 已忽略的 Finder 文件 `Assets/LGameFramework/.DS_Store` 缺少 meta，旧检查期望 SBP 1.21.23，而现有包锁的解析版本为 1.21.25。这两项属于既有基线。`git diff --check` 和生成工具 `--check` 通过。改动及新增文件的 UTF-8 无 BOM、LF 和末尾换行字节检查通过。

## 验证边界

Project3D 的编辑器已有会话打开，本轮保留该会话。Unity 验收在原有验证工程运行，当前未验收 Project3D 完整项目的重新导入、SampleScene 场景启动、Play Mode 退出或应用进程退出。实际 Bundle 构建和加载、远程下载、目标平台 Player 及原生内存释放也未验收。当前没有正式逐地址池配置，未跑真实业务地址的档位预热。
