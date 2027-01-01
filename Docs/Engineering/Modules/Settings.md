# Settings 模块（game-settings）

> 当前真实实现的导航与缺口补充。配置字段、工具命令和历史说明复用 [全局品质与资源配置](../../ResourceSystem/resource-config.md)；本文不重复生成工具用法和历史记录。基线：当前 checkout `08d90f7`（Mac），2027-01-01 只读核对源码与现有文档；本次未运行 Unity、测试或生成命令。Mermaid 图未做语法工具检查或实际预览渲染，显示效果未验证。

## 1. 设计（先图后文）

### 1.1 总体依赖与边界

```mermaid
flowchart LR
    subgraph Edit["编辑期：配置生成链路"]
        JSON["Assets/Game/Config/ResourceQuality.json"] -->|"python3 Tools/generate_resource_config.py"| GEN["Assets/Game/Runtime/Settings/ResConfig.cs（生成文件）"]
    end

    subgraph Game["LGame.Game 程序集"]
        AppMain["Bootstrap 目录的 AppMain（全局命名空间；消费方，非本模块 sourcePaths）"]
        Settings["GameQualitySettings"]
        Level["GameQualityLevel"]
        ResConfig["ResConfig"]
        GEN -.->|"生成后编译入程序集"| ResConfig
        AppMain -->|"读取当前档位"| Settings
        AppMain -->|"按档位取启动配置"| ResConfig
        Settings --> Level
        ResConfig --> Level
    end

    subgraph Framework["framework-resource / AddressableResources.Runtime"]
        Configuration["ResourceConfiguration"]
    end

    ResConfig -->|"返回每档共享实例"| Configuration
    Tests["LGame.Game.Tests.EditMode<br/>QualityResourceConfigTests"] -.-> Settings
    Tests -.-> ResConfig
```

边界：本模块只提供品质枚举、单进程静态品质值，以及由 JSON 生成的按档资源配置。它不负责设置界面、存档或跨进程持久化、运行中重配资源服务、Addressables 地址登记及池内实例生命周期；这些由后续功能或 `framework-resource` 负责。当前「三档配置数值相同且 `pools` 为空」，因此模块目前是可切换的配置骨架，不是已验证的差异化画质效果。

### 1.2 实际类关系

```mermaid
classDiagram
    class GameQualityLevel {
        <<enumeration>>
        Low
        Medium
        High
    }

    class GameQualitySettings {
        <<static>>
        -GameQualityLevel qualityLevel
        +GetQualityLevel() GameQualityLevel
        +SetQualityLevel(GameQualityLevel level) void
    }

    class ResConfig {
        <<static>>
        -ResourceConfiguration low
        -ResourceConfiguration medium
        -ResourceConfiguration high
        +Get(GameQualityLevel level) ResourceConfiguration
    }

    class ResourceConfiguration {
        +float PrefabIdleSeconds
        +float AssetIdleSeconds
        +float DefaultPoolInstanceIdleSeconds
        +int DefaultPoolCapacity
        +int ScanBudget
        +int DestroyBudget
        +int EntryBudget
        +IReadOnlyList~Pool~ Pools
        +ResourceConfiguration(float prefabIdleSeconds, float assetIdleSeconds, float defaultPoolInstanceIdleSeconds, int defaultPoolCapacity, int scanBudget, int destroyBudget, int entryBudget, params Pool[] pools)
    }

    class Pool {
        <<readonly struct>>
        +string Address
        +int Capacity
        +int PrewarmCount
        +float IdleSeconds
        +Pool(string address, int capacity, int prewarmCount, float idleSeconds)
    }

    GameQualitySettings ..> GameQualityLevel : 读取/校验档位
    ResConfig ..> GameQualityLevel : switch 分支
    ResConfig ..> ResourceConfiguration : 返回静态共享实例
    ResourceConfiguration *-- "0..*" Pool : Pools
```

说明：`GameQualitySettings` 的 `qualityLevel`、`ResConfig` 的 `low`/`medium`/`high` 实际均为 `private static`/`private static readonly`；`GetQualityLevel`、`SetQualityLevel`、`Get` 均为 `public static`。`ResourceConfiguration` 与 `Pool` 属于 `AddressableResources`（[ResourceConfiguration.cs](../../../Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceConfiguration.cs)，`Pool` 是 `ResourceConfiguration` 的嵌套 `readonly struct`，图中为可读性画成并列 class）；图中 `IReadOnlyList~Pool~` 为 Mermaid 泛型写法，实际完整类型是 `IReadOnlyList<ResourceConfiguration.Pool>`。`ResConfig` 由 `Tools/generate_resource_config.py` 生成，不手工修改；当前生成结果中三档均未传入 `Pool` 参数。

### 1.3 启动、切换与错误路径

```mermaid
flowchart TD
    A["UnityAppEntry.Awake()"] --> B["AppMain.TryInit(transform, out app)"]
    B --> C{"AppMain.Instance.Resources != null?"}
    C -->|"是：已初始化"| C1["return false；UnityAppEntry.Awake 销毁自身"]
    C -->|"否"| C2{"host == null 或 host.parent != null?"}
    C2 -->|"是"| C3["throw ArgumentException（不进入回滚）"]
    C2 -->|"否"| D["AppMain.Initialize(host)"]
    D --> E["ExceptionService.Init()（try 外）"]
    E -->|"抛异常：直接向上抛出，不调用 ReleaseServices"| E1["异常离开 Initialize/TryInit"]
    E -->|"成功"| F["try 内：ResConfig.Get(GameQualitySettings.GetQualityLevel())"]
    F --> F2{"level 是 Low / Medium / High?"}
    F2 -->|"否（仅非法强转值可到达）"| F1["throw ArgumentOutOfRangeException(nameof(level))"]
    F2 -->|"是"| G["返回对应共享 ResourceConfiguration"]
    G --> H["RecycleFactory.Init(host)"]
    H --> I["PoolManager.Init(configuration.DestroyBudget)"]
    I --> J["ResourceManager.Init(host, configuration)"]
    J --> J2["创建并停用 fxStagingRoot；isPlaying 时 DontDestroyOnLoad"]
    J2 --> J3["new SessionManager(Resources, recycleFactory, null, null, fxStagingRoot.transform)"]
    J3 --> K["启动完成：返回 true，输出 app"]
    F1 --> X["catch startupError：ReleaseServices(startupError) 后 rethrow"]
    H --> X
    I --> X
    J --> X
    J2 --> X
    J3 --> X

    S1["GameQualitySettings.SetQualityLevel(level)"] --> S2{"level 是 Low / Medium / High?"}
    S2 -->|"否"| S3["throw ArgumentOutOfRangeException(nameof(level))；保留原值"]
    S2 -->|"是"| S4["qualityLevel = level；只更新设置值"]
    S4 --> S5["已启动的 AppMain.Resources 继续使用启动时配置"]
```

说明：`SetQualityLevel` 当前不会触发 `ResourceManager` 重配；只有同一进程内下一次 `AppMain` 初始化（例如 `Release` 后再次 `TryInit`）才会按新档位重新取 `ResConfig`。退出进程会丢失静态档位并回到默认 `Medium`（当前无持久化）。`AppMain.Initialize` 中 `ExceptionService.Init()` 位于 `try` 外，不参与启动回滚；其余步骤失败由 `ReleaseServices(startupError)` 回滚后重抛。`AppMain` 属于 Bootstrap 目录的消费方（全局命名空间），不在本模块 `sourcePaths` 内。

### 1.4 类型与生命周期

- `GameQualityLevel`：仅 `Low`、`Medium`、`High` 三个值，无显式数值映射。
- `GameQualitySettings`：纯静态状态，初始 `Medium`；无主线程限制，调用线程同步读写，未加锁，不承诺并发可见性/线程安全。退出进程后重置；现有文档说明 Unity Editor 禁用 Domain Reload 时可能跨两次 Play Mode 保留，本次未运行验证。
- `ResConfig`：静态字段在首次访问类型时创建三个 `ResourceConfiguration` 并长期持有；`Get` 按档位返回共享同一实例（测试用 `Is.SameAs` 断言）。`ResourceConfiguration` 的属性只读，构造函数校验秒数非负且有限、容量非负、三个预算为正，非法值抛 `ArgumentOutOfRangeException`。当前生成内容合法，无池项。
- 所有权：配置对象由 `ResConfig` 静态持有，调用方只读取；本模块不持有 Unity 对象、Prefab 或 Addressables 句柄，也没有 `Release`/取消路径。

## 2. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-settings` |
| 状态 | `legacy`（`MODULES.json`） |
| 负责人 | 待指定 |
| 基线 | checkout `08d90f7`（Mac）；本次只读核查 |
| 职责 | 保存/校验全局品质档位，并按档位提供启动时使用的不可变资源配置 |
| 源码目录 | [Assets/Game/Runtime/Settings](../../../Assets/Game/Runtime/Settings)：[GameQualityLevel.cs](../../../Assets/Game/Runtime/Settings/GameQualityLevel.cs)、[GameQualitySettings.cs](../../../Assets/Game/Runtime/Settings/GameQualitySettings.cs)、[ResConfig.cs](../../../Assets/Game/Runtime/Settings/ResConfig.cs)（无独立 asmdef；`.meta` 随文件存在） |
| 程序集 | `LGame.Game`（[LGame.Game.asmdef](../../../Assets/Game/Runtime/LGame.Game.asmdef) 引用 `LGameFramework.Runtime`、`AddressableResources.Runtime`） |
| 配置/资源 | 源配置 [ResourceQuality.json](../../../Assets/Game/Config/ResourceQuality.json)（当前 `pools: {}`，三档数值相同）；生成器 [generate_resource_config.py](../../../Tools/generate_resource_config.py)（不在模块 `sourcePaths` 内）；无 Prefab、场景、场景/资源 GUID 引用或 Addressables 运行时资产 |
| 直接依赖 | `MODULES.json`：`framework-resource`；源码另使用 `AddressableResources.ResourceConfiguration`（即该依赖暴露的类型）；外部 `System` |
| 现有文档 | [全局品质与资源配置](../../ResourceSystem/resource-config.md)（JSON 字段、生成命令、池格式与历史说明）；[next-round.md](../../ResourceSystem/next-round.md) 记录当前设计边界 |
| 测试入口 | [QualityResourceConfigTests.cs](../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs)，类 `LGame.Game.Tests.QualityResourceConfigTests`，程序集 `LGame.Game.Tests.EditMode` |

## 3. 接口契约

| 入口 | 输入/输出 | 时机、失败与兼容 |
| --- | --- | --- |
| `GameQualitySettings.GetQualityLevel()` | 返回 `GameQualityLevel` | 无主线程限制，调用线程同步读取，未加锁；初始 `Medium`（源码静态字段）。 |
| `GameQualitySettings.SetQualityLevel(GameQualityLevel level)` | 校验后写入静态字段 | 非法枚举值（如 `(GameQualityLevel)99`）抛 `ArgumentOutOfRangeException`，原值不变；三个合法值直接覆盖。不通知订阅者，不影响已启动资源服务。 |
| `ResConfig.Get(GameQualityLevel level)` | 返回 `ResourceConfiguration` | 三个合法档位各返回同一个静态只读实例；非法枚举值抛 `ArgumentOutOfRangeException`。返回对象不可变，调用方不得（源码也未提供方式）修改它。 |
| `ResourceQuality.json` → `ResConfig.cs` | 编辑期生成 | `--check` 只读，产物缺失、不一致或配置非法时退出码 1；非法 JSON 由生成器校验并在写入前拒绝。详见 [resource-config.md](../../ResourceSystem/resource-config.md)。 |

兼容约束：保持 `GameQualityLevel` 三个现有成员、`GameQualitySettings` 两个静态入口的签名与非法值异常类型；保持 `ResConfig.Get` 每档共享实例语义；生成文件的注释/布局由生成器决定，不手改。`AppMain` 在启动时取得 `ResConfig.Get(GameQualitySettings.GetQualityLevel())` 的完整 `configuration` 后，将 `configuration.DestroyBudget` 传给 `PoolManager.Init`，并将完整 `configuration` 传给 `ResourceManager.Init(host, configuration)`；测试 `ApplicationUsesTheSelectedStartupConfigurationAndStopsWhenEmpty` 核对启动后改档不会改变 `ResourceManager` 持有的七项配置值。

## 4. 扩展方式（示例）

示例：让 High 档默认池容量变为 24（验证生成与启动装配，不改代码类型）。

1. 修改 [ResourceQuality.json](../../../Assets/Game/Config/ResourceQuality.json) 的 `profiles.High.defaultPoolCapacity` 为 `24`；其余字段保持当前值。
2. 在仓库根运行 `python3 Tools/generate_resource_config.py`，再运行 `python3 Tools/generate_resource_config.py --check`；确认只有 [ResConfig.cs](../../../Assets/Game/Runtime/Settings/ResConfig.cs) 中 `high` 初始化参数变化。不直接编辑生成文件，不新增 asmdef、资源或模块依赖。
3. 在 [QualityResourceConfigTests.cs](../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs) 增加针对 High 容量为 24、Low/Medium 仍为 16 的断言（现有 `ReadsEachConfiguredQuality` 只检查约束范围，无法发现档位串值）。
4. 验收：`--check` 返回 0；在获授权的 Unity Editor EditMode 入口运行 `QualityResourceConfigTests`，并通过真实启动链路确认所选档位传入 `ResourceManager`。本次未执行这些步骤。

若新增配置字段：同步修改 JSON、[generate_resource_config.py](../../../Tools/generate_resource_config.py) 的 `PROFILE_FIELDS` 与生成模板、`ResourceConfiguration`（属于 `framework-resource`）的构造与校验、本文/现有配置文档与测试，并重新生成 `ResConfig.cs`。若新增档位：需同步 `GameQualityLevel`、两处合法性校验、生成器 `LEVELS`、JSON profiles、测试及未来设置界面；当前不存在动态档位或持久化扩展点。

## 5. 测试与证据

实际测试文件：[QualityResourceConfigTests.cs](../../../Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs)。当前源码中与模块直接相关的用例：

| 场景 | 入口/断言 | 来源与环境 | 状态 |
| --- | --- | --- | --- |
| 正常：三档读取 | `ReadsEachConfiguredQuality(Low/Medium/High)`：`ResConfig.Get(level)` 两次为同一实例；秒数/容量 `>= 0`、三个预算 `> 0` | 当前文件、HEAD `08d90f7`；未运行 | 未运行 |
| 失败：非法档位不改状态 | `RejectsUnknownQualityAndKeepsCurrentSelection`：先设 `High`，`SetQualityLevel((GameQualityLevel)99)` 与 `ResConfig.Get((GameQualityLevel)99)` 均抛 `ArgumentOutOfRangeException`，设置值仍为 `High`，`finally` 恢复 | 当前文件、HEAD `08d90f7`；未运行 | 未运行 |
| 正常+边界：启动配置固化 | `ApplicationUsesTheSelectedStartupConfigurationAndStopsWhenEmpty`：反射调用私有 `AppMain.TryInit`；以 `Low` 启动，断言 `AppMain.Instance`、`ResourceManager.Instance`、`Sessions.Player` 与宿主 2 个子节点；切到 `High` 后断言已启动 `Resources` 七项参数仍等于 Low 配置；`Release` 后 `Resources`/`Sessions` 为 null | 当前文件、HEAD `08d90f7`；未运行 | 未运行 |
| 历史记录 | 同文件另有 9 个针对 `RecycleFactory`/`PoolManager`/`ResourceManager` 的测试（借出状态、帧驱动、重复池地址、共享池、重复初始化等），不属于品质配置语义；[session-change-log.md](../../Entities/session-change-log.md) 记录 2026-12-09 该测试类 Unity EditMode 9/9（旧基线） | 历史，不等于当前 HEAD 结果 | 历史 |

未验证与缺口：

- 未运行 Unity EditMode/PlayMode、Player、真实 Addressables/Bundle 或任何生成命令；本文件仅静态核对源码、JSON、生成器及文档。Mermaid 图未做语法工具检查或实际预览渲染，显示效果未验证。
- 未见到针对 [generate_resource_config.py](../../../Tools/generate_resource_config.py) 的测试（模块 `testPaths` 与 `Tools` 目录中仅见脚本本身）：非法 JSON/重复键/字段缺失、`prewarmCount > capacity`、`idleSeconds: null` 生成 `-1f`、`--check` 不一致、原子写入、非空 `pools` 与按档 override 合并均缺少回归证据。
- 未覆盖默认档位确为 `Medium`（用例读取并恢复旧值，不验证初始值）；未覆盖非空 `pools` 在 `ResConfig` 与 `ResourceManager` 中的实际预热情形；未覆盖 `SetQualityLevel` 的并发调用（无锁，不承诺线程安全）。
- 未覆盖启动失败回滚路径（`ExceptionService.Init()` 失败不回滚、`try` 内 ResConfig/RecycleFactory/PoolManager/ResourceManager/`fxStagingRoot`/`SessionManager` 各步失败回滚）与 `ResConfig` 非法生成内容（正常生成器会拦截）；未覆盖 Domain Reload 关闭时静态值跨 Play Mode 保留。
- 测试文件混入回收/池/资源管理器用例，模块测试边界不纯；`MODULES.json` 仅把该文件归入本模块。
- 当前三档配置值完全一致且无逐地址池，尚无证据证明不同档位产生不同内存、帧耗时或画质效果；需要真实资源与性能验收另行建立。

## 6. 已知限制、工程决策与下一步

- 当前真实实现：品质选择只在内存静态字段，启动时一次性传入 `ResourceManager`；运行中改档只更新静态值，不重配已启动资源服务，同一进程内 `AppMain` 再次初始化时才按当时档位取配置；无设置界面、无持久化、无运行中重配接口。
- 已确认设计（[resource-config.md](../../ResourceSystem/resource-config.md)、[next-round.md](../../ResourceSystem/next-round.md)）：JSON 是策划源、生成文件随源码提交、启动读取档位配置、运行中切换不重配资源服务；本次实现与文档一致。
- 待决定：是否允许运行中重配、设置界面与持久化存储位置、三档差异化参数与逐地址池数据、是否为生成器补自动化测试；均由后续需求确认，不在本文中视为已批准。
- 索引缺口：`Docs/Engineering/MODULES.json` 的 `game-settings.docsPaths` 与 `MODULES.md` 尚未登记本页（当前仍只有 `Docs/ResourceSystem/resource-config.md`）；按本次约束不修改索引，由协调者在审核通过后补充。
- 建议的下一步（需另获授权）：先补生成器合法/非法/`--check` 与默认档位、非空池、启动失败回滚的自动化用例，再决定是否将生成器纳入模块索引/测试规划。
