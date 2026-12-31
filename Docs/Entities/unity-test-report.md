# Unity EditMode 测试报告：MovementArbitrationScenarioTests

## 结论：通过

测试已在**不关闭 Editor、不启动第二个实例**的前提下，通过 `Tools/run_unity_tests.sh` 在已打开的 Unity Editor 内完成。当前结果时间：2026-12-09 18:24:23 CST，单用例内部运行 S01–S19 共 19 个场景；本轮的 S04/S16–S19 已按 Stars 的 index 目标语义（index 是当前目标点，首次进入落服务器坐标，路径先到等 index）更新。

## 实际执行结果

| 项目 | 内容 |
| --- | --- |
| 命令 | `./Tools/run_unity_tests.sh`（工作目录 `/Users/dl/unity/Project3D`；脚本默认测试全名即下项） |
| 执行方式 | 在已打开的 Editor 内执行，未关闭 Editor、未启动第二个 Unity 实例 |
| 测试类全名 | `LGame.Game.Tests.MovementArbitration.MovementArbitrationScenarioTests` |
| 监听器 | `Assets/Game/Editor/MovementTestRunner/EditorTestRequestListener.cs`（接收 `Temp/unity-test-request.json`，调用 Test Runner API，结果写入 `Temp/unity-test-result.json`） |
| NUnit 用例 | 单个 `[Test]` 用例 `AllScenariosPass`，调用 `ScenarioRunner.Run(ScenarioRunner.CreateAll(), false, output)` |
| 场景 | `CreateAll()` 中 S01–S19 共 19 个场景，由该用例统一执行并通过 |
| 通过 / 失败 / 跳过 | pass=1，fail=0，skip=0（`success=true`） |
| 退出码 | 0 |
| 结果证据 | `Temp/unity-test-result.json`，`finishedAt` 为 `2026-12-09T18:24:23.5423080+08:00` |
| 日志 / XML | 本次采用 Editor 内监听器通道，未生成 `Docs/Entities/unity-test-report/` 下的命令行日志与 XML；结果以 `Temp/unity-test-result.json` 为准 |
| 产品代码 | 已修改（PathFollower / MovementController / MovementEvent；测试运行前完成编译） |

结果 JSON 原文：

```json
{
    "id": "1796811862-32747",
    "success": true,
    "pass": 1,
    "fail": 0,
    "skip": 0,
    "message": "",
    "finishedAt": "2026-12-09T18:24:23.5423080+08:00"
}
```

`19` 个场景来自 `Assets/Game/Tests/EditMode/MovementArbitration/ScenarioRunner.cs` 的 `CreateAll()`：`S01PositionOwnership`、`S02PathIndexMerge`、`S03PathReplan`、`S04IndexBeforePath`、`S05AtomicLockPending`、`S06SkillWithinThreshold`、`S07SkillBeyondThreshold`、`S08SkillWhileLocked`、`S09VisualPositionIsCurrent`、`S10BulletDestroy`、`S11TerrainHeight`、`S12PoolReset`、`S13StrongSync`、`S14StalePath`、`S15NoView`、`S16ReplanBehind`、`S17ReplanBendDuplicate`、`S18SuffixPath`、`S19ReplanLoop`。它们由同一个 NUnit 用例统一运行，因此 NUnit 统计为 pass=1，而不是 19。

## 复跑记录（2026-12-09 14:54:30 CST）

命令：

```text
cd /Users/dl/unity/Project3D && ./Tools/run_unity_tests.sh
```

实际输出（`Temp/unity-test-result.json`）：

```json
{
    "id": "1796799260-34521",
    "success": true,
    "pass": 1,
    "fail": 0,
    "skip": 0,
    "message": "",
    "finishedAt": "2026-12-09T14:54:30.7519520+08:00"
}
```

退出码：`0`（脚本输出末尾回显 `SCRIPT_EXIT=0`）。结果：pass=1，fail=0，skip=0。本次复跑同样未关闭 Editor、未启动第二个实例，未修改产品代码。

## 复跑记录（2026-12-09 15:02:35 CST）

命令：

```text
cd /Users/dl/unity/Project3D && ./Tools/run_unity_tests.sh
```

实际输出（`Temp/unity-test-result.json`）：

```json
{
    "id": "1796799746-42170",
    "success": true,
    "pass": 1,
    "fail": 0,
    "skip": 0,
    "message": "",
    "finishedAt": "2026-12-09T15:02:35.1072970+08:00"
}
```

退出码：`0`。结果：pass=1，fail=0，skip=0；单用例内部仍运行 S01–S15 共 15 个场景。本次复跑未关闭 Editor、未启动第二个实例，未修改产品代码。

## 复跑记录（2026-12-09 15:32:54 CST，S01–S19）

命令：

```text
cd /Users/dl/unity/Project3D && ./Tools/run_unity_tests.sh
```

实际输出（`Temp/unity-test-result.json`）：

```json
{
    "id": "1796801570-71578",
    "success": true,
    "pass": 1,
    "fail": 0,
    "skip": 0,
    "message": "",
    "finishedAt": "2026-12-09T15:32:54.6052870+08:00"
}
```

退出码：`0`。结果：pass=1，fail=0，skip=0；单用例内部运行 S01–S19 共 19 个场景。

本次运行前确认 Editor 已完成脚本重编译：`Library/ScriptAssemblies/LGame.Game.dll` 为 15:26、`LGame.Game.Tests.EditMode.dll` 为 15:30，`Temp/unity-test-listener.ready` 为 15:30。新增场景 S16–S19 覆盖：整体在身后的延后接入、弯点保留与重复点、剩余后缀与 index 偏移、回环最近点歧义。

## 复跑记录（2026-12-09 18:24:23 CST，index 目标语义修正）

命令：

```text
cd /Users/dl/unity/Project3D && ./Tools/run_unity_tests.sh
```

实际输出（`Temp/unity-test-result.json`）：

```json
{
    "id": "1796811862-32747",
    "success": true,
    "pass": 1,
    "fail": 0,
    "skip": 0,
    "message": "",
    "finishedAt": "2026-12-09T18:24:23.5423080+08:00"
}
```

退出码：`0`。结果：pass=1，fail=0，skip=0；单用例内部运行 S01–S19 共 19 个场景。本轮修改了 PathFollower 的 index 语义与控制器应用时序：首次进入落在服务器坐标并走向 `points[index]`；新路径先缓存，index 到达后按“服务器坐标 → points[index] → points[index+1]”选目标；同路径 index 仍只作裁剪提示；index=-1 停止路径。S04、S16–S19 已按新语义更新断言。

本次运行前确认 Editor 已重新编译：`Library/ScriptAssemblies/LGame.Game.dll` 为 18:20、`LGame.Game.Tests.EditMode.dll` 为 18:22，`Temp/unity-test-listener.ready` 为 18:22。

补充：2026-12-09 19:51:45 再次执行 `./Tools/run_unity_tests.sh`，S01–S19 共 19 个场景通过（`success=true`、pass=1、fail=0、skip=0），用于确认 PathFollower 在当前工作区（含会话模块改动）下仍可编译运行。

## 执行前的占用检查（历史记录）

检查时间：2026-12-09 14:24:56 CST。当时目标工程被运行中的 Editor 占用，因此没有使用会启动第二个实例的 `-batchmode` 命令；改为在 Editor 内通过监听器执行，下表是执行前的快照，不代表最终结果。

| 检查项 | 结果 |
| --- | --- |
| `Temp/UnityLockfile` | 存在（`/Users/dl/unity/Project3D/Temp/UnityLockfile`，0 字节，修改时间 2026-12-07 16:21） |
| Unity Editor 进程 | PID 96682，启动于 2026-12-07 16:21:11 |
| 进程命令行 | `/Applications/Unity/Hub/Editor/2022.3.62f3c1/Unity.app/Contents/MacOS/Unity -projectpath /Users/dl/unity/Project3D -useHub -hubIPC ...` |
| 版本 | Editor 路径为 `2022.3.62f3c1`，与要求的版本一致 |

另有 C# LanguageServer、`UnityPackageManager`、`UnityShaderCompiler` 等该 Editor 的子进程，以及 Unity Hub 相关进程在运行。

## 备注

- 最初准备的命令行命令（`-runTests -testPlatform EditMode -testFilter ... -batchmode -quit`）因会启动第二个实例、与约束冲突，**未执行**。
- 后续如需命令行日志与结果 XML，应在 Editor 关闭、工程独占后另行执行；本轮不关闭 Editor。
