# 简化应用入口销毁时的资源关闭

## 目标

- 删除 `AppMain.StopWithoutFrameDriver` 和 `ResourceManager.FinishWithoutFrameDriver`。入口销毁时去掉资源层的无帧补扫、释放与相关错误日志。
- `UnityAppEntry.OnDestroy` 只撤下它实际持有的 `AppMain.Instance`，复用 AppMain 现有的实例身份校验。重复入口和已停止的旧入口不能清掉其他入口注册的实例。
- 保留 `AppMain.RequestStop`、`OnApplicationQuit` 发起的停止请求、逐帧关闭、正常帧末回收和资源拥有关系。常驻根仅随应用生命周期退出，不能用直接销毁组件代替仍在运行的应用中的显式关闭。退出时的停止请求不保证有后续帧。
- 相关文件为 AppMain.cs、UnityAppEntry.cs、ResourceManager.Operations.cs，及模块 DESIGN.md、Docs/ResourceSystem/next-round.md 当前说明。保留仓库根目录上一轮 PLAN.md 和 RESULT.md。范围仅为本次关闭简化。

## 验收

1. 检查全仓源码中两个被移除方法无调用，阅读关键 diff，运行 git diff --check 和 UTF-8 无 BOM / LF / 末尾换行检查。避免引用 UnityEditor。
2. 使用现有 Unity 2022.3.62f3c1 验证工程 /tmp/project3d-addressables-playmode.NVzC34，启动前确认没有正在占用该验证工程的 Unity 实例。不关闭已打开的编辑器。当前环境原生 Editor 已安装，unity CLI 未在 PATH。
3. Unity 定向 EditMode 过滤 LGame.Game.Tests.QualityResourceConfigTests.ApplicationUsesTheSelectedStartupConfigurationAndStopsWhenEmpty。PlayMode 在同一次启动中用现有 ResourceBootstrapTests 的 SingleEntryDrivesFramesAndWaitsForRealDestructionBeforeRelease、EmptyApplicationCanStopAndRestartWithoutOldEntryClearingIt，及针对本轮新契约调整后的入口销毁用例。旧入口销毁用例原本期待急救路径，更新验证工程内的临时用例，断言入口直接销毁只撤下实例、原生宿主所持对象和 Addressables 句柄不会被入口触发清理，再由测试通过保存的服务引用显式关闭并继续驱动以完成清理。验证工程的临时用例无须迁入正式项目。只跑这些定向组。
4. 遵守全局验收停止条件。若原生批处理报告已生成而退出进程超时，保留报告并如实区分测试与进程的状态，不自动重跑。若环境占用、找不到预期用例或出现未能归因失败，停止该路径，保留日志，仅报告摘要。

在本文同目录写 RESULT.md，记录文件、实际命令与结果、失败或未验证内容、日志路径。完成仅通知报告路径。
