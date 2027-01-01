# game-editor 模块文档（game-editor）

> 增量导航补充。基线：Mac checkout `08d90f7`（本次只读源码与文档，**未运行** Unity、测试、脚本或网络；不修改 `MODULES.json`/`MODULES.md`，索引登记由协调方后续补）。本文只记录当前真实实现与缺口，不复述历史。Mermaid 图仅人工静态核对语法与语义，**未实际预览或渲染核验**。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-editor` |
| 状态 | `legacy`（按现行索引，无专属测试，未达完整门禁） |
| 负责人 | 待指定 |
| 基线 | `08d90f7`（Mac；工作区实际差异未在本次核查） |
| 职责 | 提供 Game 专属的 Unity Editor 工具：从 Addressables 配置生成实体表现地址静态清单；在已打开 Editor 内监听文件请求并调用 Test Runner API 执行 EditMode 测试。不承载业务运行时代码，也不实现 Addressables 设置或测试本身。 |
| 源码目录 | `Assets/Game/Editor/LGame.Game.Editor.asmdef`、`Assets/Game/Editor/Addressing/EntityViewAddressCatalogBuilder.cs`、`Assets/Game/Editor/MovementTestRunner/EditorTestRequestListener.cs` |
| 程序集 | `LGame.Game.Editor`（Editor-only，`autoReferenced=true`）。asmdef 引用：`LGame.Game`、`Unity.Addressables`、`Unity.Addressables.Editor`、`UnityEditor.TestRunner`、`UnityEngine.TestRunner`。注意：`Assets/Editor/ArtTools/LGame.Game.Editor.asmref` 通过 GUID 引用同一程序集，但这些美术工具源文件归属 `game-arttools`，不在本模块源码范围。 |
| 配置/资源 | 无模块自有资产、场景或 Prefab。`EntityViewAddressCatalogBuilder` 读取项目 Addressables 设置并**写入** `Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddresses.Generated.cs`（文件归属 `game-entities`）；`EditorTestRequestListener` 只读写 `Temp/unity-test-*.json|running|ready`（不进版本控制）。 |
| 直接依赖 | 仅 `game-bootstrap`（编译程序集粒度：asmdef 引用 `LGame.Game`；源码未引用其中任何类型）。外部依赖：UnityEditor、Unity.Addressables(.Editor)、Unity Test Runner API、`Tools/run_unity_tests.sh`（协议对端）。 |
| 现有文档 | [Assets/Game/Editor/README.md](../../../Assets/Game/Editor/README.md)（仅三行目录说明）；扩展背景见 [实体表现地址与换装交接](../../Entities/entity-view-address-and-swap-handoff.md)、[Unity EditMode 测试报告](../../Entities/unity-test-report.md)、[移动同步](../../Entities/movement-sync.md)、[实体表现驱动交接](../../Entities/entity-view-driving-handoff.md)。 |
| 测试入口 | 无模块专属测试路径（`testPaths` 为空，缺口）。相关间接入口：`Tools/run_unity_tests.sh`（驱动 `EditorTestRequestListener`）；地址解析测试 `LGame.Game.Tests.EntityViewAddressTests` 归属 `game-entities`，使用内联数组，**不读取生成器输出**。 |

## 1. 设计（先图后文）

### 1.1 边界与依赖

```mermaid
flowchart LR
    ADDR["Addressables 设置<br/>(AddressableAssetSettings)"] --> BUILDER["EntityViewAddressCatalogBuilder<br/>MenuItem Tools/Entities/Rebuild View Address Catalog"]
    BUILDER -->|"File.WriteAllText + AssetDatabase.Refresh"| GEN["EntityViewAddresses.Generated.cs<br/>(game-entities 源码目录；当前 All 为空数组，<br/>暂无代码消费方)"]
    SH["Tools/run_unity_tests.sh"] -->|"Temp/unity-test-request.json"| LISTENER["EditorTestRequestListener<br/>InitializeOnLoad + EditorApplication.update"]
    LISTENER -->|"Move 领取"| RUNNING["Temp/unity-test-request.running"]
    LISTENER -->|"TestRunnerApi.Execute(EditMode)"| TR["Unity Test Runner"]
    TR -->|"ICallbacks / IErrorCallbacks 回调"| LISTENER
    LISTENER -->|"Temp/unity-test-result.json"| SH
    LISTENER -->|"static 构造写就绪标记"| READY["Temp/unity-test-listener.ready"]
```

### 1.2 实际类关系

```mermaid
classDiagram
    class EntityViewAddressCatalogBuilder {
        <<static>>
        -const string OutputPath
        +Rebuild() void
        -Write(IReadOnlyList~string~ addresses) void
    }
    class EditorTestRequestListener {
        <<static>>
        -const string RequestPath
        -const string RunningPath
        -const string ResultPath
        -const string ReadyPath
        -const double CheckIntervalSeconds
        -const double TestTimeoutSeconds
        -static double nextCheckTime
        -static double testStartedAt
        -static TestRunnerApi api
        -static TestCallbacks callbacks
        -Update() void
        -static FinishRequest(TestCallbacks owner, bool success, int pass, int fail, int skip, string message) void
        -static DeleteRunningMarker() void
        -static WriteResult(bool success, int pass, int fail, int skip, string message, string id) void
    }
    class TestRequest {
        <<Serializable, private nested>>
        +string id
        +string filter
    }
    class TestResult {
        <<Serializable, private nested>>
        +string id
        +bool success
        +int pass
        +int fail
        +int skip
        +string message
        +string finishedAt
    }
    class TestCallbacks {
        <<private nested, IErrorCallbacks>>
        +string RequestId
        +bool IsTimedOut
        +TestCallbacks(string requestId)
        +RunStarted(ITestAdaptor testsToRun) void
        +RunFinished(ITestResultAdaptor result) void
        +OnError(string message) void
        +TestStarted(ITestAdaptor test) void
        +TestFinished(ITestResultAdaptor result) void
        -CollectFailures(ITestResultAdaptor node, List~string~ failures) void
        -HasFailingChild(ITestResultAdaptor node) bool
    }
    class TestRunnerApi {
        <<UnityEditor.TestTools.TestRunner.Api>>
    }
    class ICallbacks {
        <<UnityEditor.TestTools.TestRunner.Api>>
    }
    class IErrorCallbacks {
        <<UnityEditor.TestTools.TestRunner.Api>>
    }
    EditorTestRequestListener *-- TestRequest : 反序列化请求
    EditorTestRequestListener *-- TestResult : 写出结果
    EditorTestRequestListener *-- TestCallbacks : 当前运行归属
    IErrorCallbacks --|> ICallbacks : 继承
    TestCallbacks ..|> IErrorCallbacks : 实现（OnError 来自 IErrorCallbacks）
    EditorTestRequestListener ..> TestRunnerApi : 创建/注册/执行
```

### 1.3 关键流程

地址清单生成：

```mermaid
flowchart TD
    A["MenuItem Rebuild()"] --> B{"AddressableAssetSettingsDefaultObject.Settings 为空?"}
    B -->|"是"| C["Debug.LogWarning + Write(空数组)"]
    B -->|"否"| D["GetAllAssets：仅 BundledAssetGroupSchema 存在且<br/>IncludeInBuild && IncludeAddressInCatalog 的组"]
    D --> E["逐条：地址非空且 AssetPath 以 .prefab 结尾<br/>且 LoadAssetAtPath&lt;GameObject&gt; 非空"]
    E --> F["HashSet Ordinal 去重 → OrderBy Ordinal 排序"]
    F --> G["Write：写 C# 源码，UTF-8 无 BOM、CRLF→LF<br/>Directory.CreateDirectory + AssetDatabase.Refresh"]
    C --> G
```

监听器请求生命周期：

```mermaid
stateDiagram-v2
    [*] --> 空闲
    空闲 --> 空闲 : update 节流 0.5s / 正在编译或更新 / 无请求文件
    空闲 --> 空闲 : File.Move 领取抛 IOException（仅 Warning）
    空闲 --> 解析中 : File.Move(request → running)
    解析中 --> 空闲 : JSON 无效 / id 或 filter 缺失<br/>删 running 并写失败结果
    解析中 --> 运行中 : api.RegisterCallbacks + Execute(EditMode)
    解析中 --> 空闲 : Execute/解析异常<br/>有 callbacks 则 FinishRequest 失败；否则删 running 写结果
    运行中 --> 完成 : RunFinished 正常结算 / OnError 异常结算
    运行中 --> 超时 : 超过 600s（写一次超时结果，success=false）
    超时 --> 完成 : 保留占用；RunFinished 或 OnError 到达后到期结算（不再写结果）
    完成 --> 空闲 : FinishRequest 解注册、清 callbacks、删 running、未超时则写结果
```

### 1.4 结构说明

- `EntityViewAddressCatalogBuilder`：全部静态，无实例状态。唯一入口是 `[MenuItem("Tools/Entities/Rebuild View Address Catalog")] Rebuild()`。它不预挂组件、不修改 Addressables 配置，只读配置并把满足条件的 Prefab 地址写入生成的静态类 `LGame.Game.Entities.EntityViewAddresses.All`。Settings 缺失不是抛错而是警告并写出空清单；`Write` 与 `AssetDatabase.Refresh` 的异常不捕获。源码内没有对 Entities 类型的直接调用，仅以文件路径约定生成物位置；实际源码中 `EntityViewAddresses` 只出现在生成器写入的字符串和生成文件自身，`EntityViewAddressCatalog`/`EntityViewAddressResolver` 与 `EntityViewAddressTests` 均未引用 `All`，**生成物目前没有代码消费方，待接入**。
- `EditorTestRequestListener`：`[InitializeOnLoad]` 静态构造挂 `EditorApplication.update` 并尝试写 `Temp/unity-test-listener.ready`（写入失败仅 Warning）。全局单请求：`callbacks != null` 时只做超时检查并直接返回。请求文件经 `File.Move` 原子领取为 running 文件；`TestCallbacks` 记录 `RequestId` 与 `IsTimedOut`，`FinishRequest` 用 `ReferenceEquals(callbacks, owner)` 防止旧回调污染后续请求。成功判据为 `FailCount == 0 && PassCount > 0`（零用例视为失败），失败信息最多收集 5 条叶子失败 `Name: Message`。`OnError` 直接调用 `FinishRequest` 失败结算（超时等待期间到达则只结束占用、不覆盖已写结果）。超时后写一次结果并把 `IsTimedOut` 置位，保留 `callbacks` 占用直至真实回调到来，避免旧结果交给下一个请求；超时路径的 `FinishRequest` 不再写结果。
- 协议对端：`Tools/run_unity_tests.sh` 只接受 `id` 匹配的结果 JSON，以 `Temp/unity-test.lock` 排他、`running` 文件拒绝重入、默认超时 600s（脚本自身超时退出码 4，与监听器 600s 超时独立）。监听器硬编码 `TestMode.EditMode`；[交接文档](../../Entities/entity-view-address-and-swap-handoff.md)记录尝试扩展 PlayMode 因 domain reload 丢失状态而还原，本次代码核对与之一致（无跨 domain reload 状态或延迟恢复逻辑）。
- 与控制台/进程边界：仅由已打开的 Unity Editor 内运行；不启动第二个实例，不关闭 Editor（脚本约定）。`EntityViewAddresses.Generated.cs` 当前内容为空数组（详见源文件），与交接文档“工程无 `Assets/AddressableAssetsData`”的记录一致；这只说明当前提交内容，未在本次运行重新生成。

## 2. 接口契约

当前真实实现：

- `EntityViewAddressCatalogBuilder.Rebuild()`：无参数、无返回值，Editor 主线程菜单调用。输入为项目 Addressables 设置；输出为固定路径的 C# 源码文件。失败路径：Settings 为空→警告并写空；其他 IO/AssetDatabase 异常向上抛出；单个条目路径加载不到 GameObject 则跳过。不返回生成的条目数，仅 `Debug.Log`。
- `EditorTestRequestListener`：
  - 请求文件 `Temp/unity-test-request.json`：`{ "id": string, "filter": string }`（`JsonUtility` 反序列化，二者空白即拒绝）。
  - 结果文件 `Temp/unity-test-result.json`：`{ id, success, pass, fail, skip, message, finishedAt }`；写失败仅 `Debug.LogException`，调用方会等到脚本超时。
  - 就绪文件：`Temp/unity-test-listener.ready`，内容为 `DateTime.Now.ToString("O")`，仅表示 static 构造执行过；脚本只判断存在性，不校验新鲜度。
  - 运行标记 `Temp/unity-test-request.running`：领取后存在，`FinishRequest`/失败解析时删除。
  - 失败行为：非法 JSON 或缺少 `id`/`filter` → 写 `success=false`、pass/fail/skip=0、完整异常文本；测试失败 → 聚合最多 5 条叶子失败信息；超时 → 写 `"测试超时，等待 Unity Test Runner 结束"` 且不覆盖；`OnError`（由 `IErrorCallbacks` 在 `ICallbacks` 基础上增加）→ 直接失败结算。
- 资源所有权：本模块不持有 Unity 运行时资源；生成器只写文本源码；监听器把 `TestRunnerApi` 作为 `ScriptableObject.CreateInstance` 的进程级单例缓存（`api ??=`），不显式销毁；`Temp` 文件由脚本与监听器共同约定管理。
- 兼容契约：生成的 `EntityViewAddresses.All` 为 `public static readonly string[]`；当前代码中无任何消费方，文件名/命名空间/类名仅由生成器 `OutputPath` 与写入文本约定，改名需同步生成器自身，并在后续接入时保持 `LGame.Game.Entities.EntityViewAddresses.All` 契约；`Temp` 文件名与 JSON 字段是 `Tools/run_unity_tests.sh` 的协议，字段改名需同步脚本。监听器只能用 EditMode 是当前明确限制，不是待修复缺陷（见交接记录）。
- 状态标注：以上为源码现状；地址校验开关默认值、清单生成时机（仅菜单还是构建前）仍为[开放问题](../../Entities/entity-view-address-and-swap-handoff.md#8-需要用户确认的开放问题)，不在本模块内决定。

## 3. 扩展方式

新增一个生成类编辑器工具或修改监听器协议时：

1. 修改位置：生成器逻辑在 `Assets/Game/Editor/Addressing/EntityViewAddressCatalogBuilder.cs`；监听器在 `Assets/Game/Editor/MovementTestRunner/EditorTestRequestListener.cs`。若新增独立工具，放入 `Assets/Game/Editor/` 下新子目录并保留 `.meta`，且必须同步扩展 `MODULES.json` 的 `sourcePaths`（现有模式只覆盖 `LGame.Game.Editor.asmdef`、`Addressing/**`、`MovementTestRunner/**`），本模块文档与索引不越权自改；程序集已引用 `LGame.Game`（`game-bootstrap`）、Addressables 与 Test Runner，且仅 Editor 平台。若需要引用 `Game/Runtime/Features/Entities` 的具体类型，当前 asmdef 通过 `LGame.Game` 已覆盖，但会改变模块边界说明，应同步更新索引文本与本文。
2. 与脚本/运行时联动：改动结果或请求字段必须同步 `Tools/run_unity_tests.sh` 的写入与匹配逻辑，并确认脚本的锁/`running`/`ready` 判断；改动生成器输出路径或生成的类名，至少同步生成器内的 `OutputPath` 与输出文本；生成文件归属 `game-entities` 目录，目前没有代码消费方（`EntityViewAddressCatalog`/`EntityViewAddressResolver`/`EntityViewAddressTests` 均未引用 `All`），若未来接入消费方再同步其文档与测试。本工具不操作 Prefab/场景 GUID，不需要手改 `.meta`；生成 `.cs` 所在目录已有 `.meta` 结构，不要删除或重命名生成文件。
3. 验收：最小真实链路是“在已打开 Editor 内触发菜单或通过脚本写入请求 → 观察生成文件/结果 JSON”。正常用例：存在至少一个参与构建且地址进入目录的 Prefab 时清单按 Ordinal 排序收录；边界：Settings 缺失时输出空数组、地址含引号/反斜杠/控制字符时正确转义、监听器忽略正在编译/更新与无请求的轮询；失败/负控：监听器拒绝缺字段请求、测试失败或零用例时 `success=false`、监听器超时不覆盖后续结果。当前无专属自动化测试文件，这些用例尚未落为代码；评测只能通过 EditMode 测试间接验证监听器，生成器需人工或新增测试覆盖。

## 4. 测试与证据

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| 监听器正常链路（间接） | `./Tools/run_unity_tests.sh` 默认过滤 `MovementArbitrationScenarioTests`；结果 JSON `success=true`、pass=1、fail=0 | 2026-12-09，Editor 2022.3.62f3c1，工作区历史状态 | [unity-test-report.md](../../Entities/unity-test-report.md)（历史记录） | 历史，本次未运行 |
| 地址解析原语（间接，非生成器输出消费） | `LGame.Game.Tests.EntityViewAddressTests`（归 `game-entities`）：当前源码含 5 个 `[Test]`，用内联数组测试 Catalog/Resolver，**不读取 `EntityViewAddresses.All`**；交接文档记录 2026-12-10 为 4/4 通过（与当前源码用例数不一致，未复跑）。`EntitySessionLifecycleTests` 8/8 等同样为历史记录。 | 2026-12-10 工作区，EditMode；当前 checkout `08d90f7` 仅静态核对用例数 | [entity-view-address-and-swap-handoff.md](../../Entities/entity-view-address-and-swap-handoff.md#4-验证状态) | 历史，本次未运行；不能证明生成器输出被消费 |
| 生成器空清单现状 | 源文件 `EntityViewAddresses.Generated.cs` 的 `All` 为空数组 | 当前 checkout `08d90f7` | 生成文件本身 | 静态核对 |
| 监听器失败/边界、生成器各类边界 | 无专属测试文件（`testPaths` 为空） | — | — | 未覆盖（缺口） |
| 编译与静态检查 | `python3 Tools/validate_framework.py` 历史退出码 0（含 `UnityEditor.TestRunner`/`UnityEngine.TestRunner` 未知引用提示） | 2026-12-10 记录 | 交接文档 | 历史，本次未运行 |

## 5. 已知限制、未验证项与下一步

- 当前真实限制：监听器全局只支持一个请求且仅 EditMode，硬编码 `TestMode.EditMode`；`callbacks` 占用期间新请求文件不会被消费；超时后若 Test Runner 永不回调，`callbacks` 会一直占用；ready 标记不校验时间新鲜度；结果写入失败只记日志。生成器只收录满足 `BundledAssetGroupSchema` 存在且 `IncludeInBuild`/`IncludeAddressInCatalog` 均为真的组，其他组及其子项不纳入；无 Addressables 设置时警告并写空数组；输出为 C# 静态数组而非交接计划中的后续 JSON/二进制格式；生成的 `EntityViewAddresses.All` 当前无代码消费方。
- 未验证项（本次未运行，且历史上也无直接证据）：两个工具类均无专属测试；生成的空清单与真实 Addressables 条目下的生成结果、转义、重复条目、排序未在本次复验；监听器的并发/迟到回调/超时结算路径仅有手工脚本记录，无自动化负控。历史报告中的版本与工作区状态不等于当前 `08d90f7` 结果。
- 工程决策待确认：是否把 `EditorTestRequestListener` 扩展为多请求/PlayMode（需先解决 domain reload 状态丢失）；清单生成时机（仅菜单手动或构建前自动）；生成格式是否按交接计划迁移到 JSON/二进制；本模块负责人待指定。
- 下一步最小可验收任务：为 `EntityViewAddressCatalogBuilder` 的过滤/转义/空设置路径补 EditMode 测试，并明确生成时机；为监听器协议补至少一个可脚本化负控（缺字段请求返回 `success=false`）及超时结算测试。以上为建议，未获批准实施。
