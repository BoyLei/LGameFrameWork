# 应用入口销毁与资源关闭验收

## 改动

- `AppMain.cs` 移除无帧关闭方法，并将原有的 `ClearInstance` 开放给同程序集的入口调用。原身份校验只在全局引用仍指向本实例时撤下引用。
- `UnityAppEntry.cs` 的 `OnDestroy` 只调用 `ClearInstance`。`OnApplicationQuit` 仍请求停止，显式关闭和共享回收工厂继续由 `Update` 和 `LateUpdate` 推进。
- `ResourceManager.Operations.cs` 移除无帧补扫、释放和关闭中断日志。正常关闭按帧推进，仍在确认实例已销毁后释放对应的 Prefab 句柄。
- 模块 `DESIGN.md` 与 `Docs/ResourceSystem/next-round.md` 的当前接入说明同步入口销毁和退出行为。

## 验收

- `git diff --check` 通过。搜索项目 C# 源码，两个已删除方法和原关闭中断日志均无匹配。审阅差异确认运行时代码没有新增 `UnityEditor` 引用。项目改动文件、报告、计划和临时测试源码通过 UTF-8 无 BOM、LF 和文件末尾换行检查。
- Unity 2022.3.62f3c1 原生 Editor 的定向 EditMode **1/1 通过**，覆盖按选中配置启动及空服务立即停止。批处理退出码为 0。 [XML](/tmp/project3d-addressables-playmode.NVzC34/shutdown-cleanup-editmode.xml) · [Editor 日志](/tmp/project3d-addressables-playmode.NVzC34/shutdown-cleanup-editmode.log)
- 同版本的定向 PlayMode **3/3 通过**，在一次 Editor 启动中覆盖唯一入口驱动及销毁确认后释放、空服务停止后重启时旧入口的身份校验、直接销毁入口后宿主和资源仍存活。最后一个用例通过保存的服务引用显式关闭并继续驱动，在对象销毁和句柄释放后结束。批处理退出码为 0。 [XML](/tmp/project3d-addressables-playmode.NVzC34/shutdown-cleanup-playmode.xml) · [Editor 日志](/tmp/project3d-addressables-playmode.NVzC34/shutdown-cleanup-playmode.log)

两次启动前均通过进程和锁文件检查确认验证工程未被占用。更新后的入口销毁用例位于验证工程。Unity CLI 未在 `PATH`，按计划使用已安装的原生 Editor，参照 `unity-cli` 的 `references/build-run-test.md` 运行定向测试。实际参数如下。

```sh
editor=/Applications/Unity/Hub/Editor/2022.3.62f3c1/Unity.app/Contents/MacOS/Unity
validation_project=/private/tmp/project3d-addressables-playmode.NVzC34

"$editor" -projectPath "$validation_project" -batchmode -nographics -runTests \
  -testPlatform EditMode \
  -testFilter 'LGame.Game.Tests.QualityResourceConfigTests.ApplicationUsesTheSelectedStartupConfigurationAndStopsWhenEmpty' \
  -testResults "$validation_project/shutdown-cleanup-editmode.xml" \
  -logFile "$validation_project/shutdown-cleanup-editmode.log"

"$editor" -projectPath "$validation_project" -batchmode -nographics -runTests \
  -testPlatform PlayMode \
  -testFilter 'ResourceBootstrapTests.SingleEntryDrivesFramesAndWaitsForRealDestructionBeforeRelease|ResourceBootstrapTests.EmptyApplicationCanStopAndRestartWithoutOldEntryClearingIt|ResourceBootstrapTests.DestroyedEntryOnlyClearsAppInstance' \
  -testResults "$validation_project/shutdown-cleanup-playmode.xml" \
  -logFile "$validation_project/shutdown-cleanup-playmode.log"
```

## 未验证

本轮验收到定向 Editor 用例。Player 退出时序、打包后的 Addressables 内容和其他测试未运行。
