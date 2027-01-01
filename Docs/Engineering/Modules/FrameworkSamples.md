# framework-samples 模块交接（当前实现与缺口）

本页按任务给定基线 `08d90f7`（Mac HEAD）记录当前源码、契约与缺口；不把历史文档或历史验证当作本轮运行结果。本轮未执行 shell、Unity、网络或 git 操作，Mermaid 仅人工核对、未渲染预览。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `framework-samples` |
| 状态 | `legacy`（`MODULES.json`；非完整验收） |
| 负责人 | 待指定 |
| 基线 | Mac HEAD `08d90f7`（2027-01-01 任务给定；本轮未检查工作区） |
| 职责 | 演示旧 `ResourceService` / `ResourceScope` / `ResourceHandle` 经 Addressables 实例化并释放 Prefab；不负责游戏资源主链（`ResourceManager`）、Addressables 编辑器配置或启动装配。 |
| 源码目录 | `Assets/LGameFramework/Samples/ResourceDemo/`：`ResourceDemo.cs`、`LGameFramework.Samples.asmdef`、`Prefabs/README.md` 及对应 `.meta`。当前无 Prefab 或 Scene 资产。 |
| 程序集 | `LGameFramework.Samples`（`rootNamespace: LGameFramework`），仅引用 `LGameFramework.Runtime`。 |
| 配置/资源 | `ResourceDemo.cs:9` 序列化字段 `prefabAddress = "demo/cube"`；预期 Prefab 为 `Assets/LGameFramework/Samples/ResourceDemo/Prefabs/AddressableDemoCube.prefab`，当前未检出，`Prefabs/` 只有 README。目标地址与 Prefab 由 `framework-editor` 的菜单 `LGameFramework/Resources/Create Demo Addressable` 创建（`Assets/LGameFramework/Editor/Resource/ResourceDemoBuilder.cs:10-35`）。在 `Assets` 下未搜到 `AddressableAssetsData` 目录或 `ResourceDemo` 的场景/Prefab 引用。 |
| 直接依赖 | `MODULES.json`：`framework-core`、`framework-resource`；外部：UnityEngine、Unity Addressables（经 Runtime 引用）。 |
| 现有文档 | `MODULES.json` 的 `docsPaths` 为空，本页尚未登记。边界见 [next-round.md「已确认的资源职责」](../../ResourceSystem/next-round.md#已确认的资源职责) 与 [next-round.md「设计边界」](../../ResourceSystem/next-round.md#设计边界)。 |
| 测试入口 | 本模块 `testPaths` 为空，无专属测试。相关共享测试见第 4 节；本轮未运行。 |

## 1. 设计（先图后文）

### 1.1 总体依赖与边界

```mermaid
flowchart LR
    subgraph Sample["framework-samples"]
        Demo["ResourceDemo"]
    end
    subgraph Runtime["framework-resource / framework-core"]
        Service["ResourceService"]
        Scope["ResourceScope"]
        Handle["ResourceHandle 句柄"]
        Backend["AddressablesResourceBackend"]
    end
    Editor["ResourceDemoBuilder<br/>framework-editor"]
    Addr["Unity Addressables"]
    Prefab["AddressableDemoCube.prefab<br/>地址 demo/cube（当前未检出）"]
    Scene["挂载 ResourceDemo 的 Scene 对象（当前未检出）"]

    Scene -.->|"Inspector 配置 prefabAddress"| Demo
    Demo -->|"创建 / InstantiateAsync / Dispose"| Service
    Demo -->|"创建 / Own / Dispose"| Scope
    Service -->|"创建并持有"| Handle
    Scope -->|"持有并 Dispose"| Handle
    Service --> Backend
    Backend -->|"InstantiateAsync / ReleaseInstance / Release"| Addr
    Editor -.->|"菜单生成 Prefab，注册默认组地址"| Prefab
    Prefab -.-> Addr
```

- 本模块当前只有 `ResourceDemo` 一个运行时类型，不访问 `AppMain` 或 `ResourceManager`。
- [next-round.md「已确认的资源职责」](../../ResourceSystem/next-round.md#已确认的资源职责) 明确：当前游戏主链是 `ResourceManager`；旧 `IResourceService`、`ResourceScope` 仍供独立示例和对应测试使用。
- `ResourceDemoBuilder` 位于 `Assets/LGameFramework/Editor/Resource/ResourceDemoBuilder.cs`，属于 `framework-editor`，不在 `framework-samples` 的 `sourcePaths` 中；它只在编辑器菜单运行时创建 Prefab、写入 Addressables 默认组地址并执行 `AssetDatabase.SaveAssets()`。当前仓库未包含它生成的 Prefab 或 Addressables 配置，因此示例需要先手动执行该菜单并把 `ResourceDemo` 挂到场景对象。

### 1.2 实际类关系

```mermaid
classDiagram
    class ResourceDemo {
        -string prefabAddress
        -ResourceService resources
        -ResourceScope scope
        -Start() void
        -OnDestroy() void
    }

    class IResourceService {
        <<interface>>
        +InitializeAsync() Task
        +LoadAsync(string address) Task
        +InstantiateAsync(string address, Transform parent) Task
        +GetDownloadSizeAsync(string addressOrLabel) Task
        +DownloadDependenciesAsync(string addressOrLabel) Task
        +Dispose() void
    }

    class ResourceService {
        -IResourceBackend backend
        -HashSet~IDisposable~ handles
        -int threadId
        -Task initialization
        -bool disposed
        +ResourceService()
        +InitializeAsync() Task
        +LoadAsync(string address) Task
        +InstantiateAsync(string address, Transform parent) Task
        +GetDownloadSizeAsync(string addressOrLabel) Task
        +DownloadDependenciesAsync(string addressOrLabel) Task
        +Dispose() void
    }

    class ResourceScope {
        -List~IDisposable~ handles
        -int threadId
        -bool disposed
        +Own(T handle) T
        +Dispose() void
    }

    class ResourceHandle~T~ {
        -T value
        -int threadId
        -Action release
        +IsReleased bool
        +Asset T
        +Dispose() void
    }

    class IResourceBackend {
        <<interface>>
        +InitializeAsync() Task
        +Load(string address) IResourceOperation
        +Instantiate(string address, Transform parent) IResourceOperation
        +GetDownloadSize(string key) IResourceOperation
        +DownloadDependencies(string key) IResourceOperation
    }

    class AddressablesResourceBackend {
        -Task initialization$
        +InitializeAsync() Task
        +Load(string address) IResourceOperation
        +Instantiate(string address, Transform parent) IResourceOperation
        +GetDownloadSize(string key) IResourceOperation
        +DownloadDependencies(string key) IResourceOperation
    }

    ResourceDemo --> ResourceService : 创建 / Dispose
    ResourceDemo --> ResourceScope : 创建 / Dispose
    ResourceDemo ..> ResourceHandle~T~ : 接收并交给 scope.Own
    IResourceService <|.. ResourceService
    ResourceService --> IResourceBackend
    ResourceService ..> ResourceHandle~T~ : OwnAsync 创建
    ResourceScope ..> ResourceHandle~T~ : 保存并 Dispose
    ResourceService ..> AddressablesResourceBackend : 默认构造
    IResourceBackend <|.. AddressablesResourceBackend
```

图中方法为省略嵌套泛型的紧凑表示；真实泛型签名见第 2 节。`IResourceBackend` 实际签名为 `IResourceOperation<T> Load<T>(string address) where T : UnityEngine.Object`、`IResourceOperation<GameObject> Instantiate(string address, Transform parent)`、`IResourceOperation<long> GetDownloadSize(string key)`、`IResourceOperation<object> DownloadDependencies(string key)`；`IResourceOperation<T>` 仅暴露 `Task<T> Completion` 与 `Dispose()`（`Assets/LGameFramework/Runtime/Resource/IResourceBackend.cs:8-20`）。`ResourceDemo.Start` 实际为 `async void`；`ResourceService` 的 `internal ResourceService(IResourceBackend backend)` 供替身测试使用。`AddressablesResourceBackend.initialization` 为静态字段（类图中以 Mermaid 静态成员后缀 `$` 标记），`ResetInitialization` 为 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 私有静态方法（`Assets/LGameFramework/Runtime/Resource/AddressablesResourceBackend.cs:21-23`）。

### 1.3 关键调用与失败路径

```mermaid
flowchart TD
    Start["Unity Start()（async void）"] --> Init["new ResourceService(); new ResourceScope()"]
    Init --> Call["await resources.InstantiateAsync(prefabAddress, transform)"]
    Call --> Key{"address 非空白?"}
    Key -->|"否"| ArgErr["ArgumentException → 示例 catch(Exception) 记录"]
    Key -->|"是"| InitOp["await InitializeAsync()<br/>失败或取消后下次重建；并发共享"]
    InitOp -->|"ObjectDisposedException（初始化期间已 Dispose）"| DisposedCatch
    InitOp -->|"其他初始化异常"| Logged
    InitOp -->|"可用"| Backend["backend.Instantiate<br/>Addressables.InstantiateAsync(address, parent, false, true)"]
    Backend --> Result{"加载结果"}
    Result -->|"失败"| FailBackend["OwnAsync catch: operation.Dispose()；重抛"]
    FailBackend --> Logged["示例 catch(Exception) → Debug.LogException"]
    Result -->|"成功"| Available{"CheckAvailable() 线程与 disposed 检查"}
    Available -->|"disposed（ObjectDisposedException）"| FailDisposed["抛出 ObjectDisposedException"]
    FailDisposed --> DisposedCatch["示例 catch(ObjectDisposedException) → 静默忽略"]
    Available -->|"非创建线程（InvalidOperationException 等）"| Logged
    Available -->|"通过"| Created["OwnAsync 创建 ResourceHandle<br/>加入 ResourceService.handles"]
    Created --> Own["scope.Own(handle)"]
    Own --> ScopeOpen{"scope 尚未 Dispose?"}
    ScopeOpen -->|"否"| Late["handle.Dispose()（释放底层操作）<br/>抛 ObjectDisposedException"]
    Late --> DisposedCatch
    ScopeOpen -->|"是"| Shown["handle 加入 scope；Debug.Log 实例名"]
    Shown --> Destroy["OnDestroy(): scope.Dispose() → resources.Dispose()"]
    Destroy --> Release["按 scope 逆序 Dispose handle<br/>→ operation.Dispose() → Addressables.ReleaseInstance(handle)"]
    Release --> Idempotent["重复 Dispose 幂等；释放后访问 handle.Asset 抛 ObjectDisposedException"]
```

- 正常路径（`ResourceDemo.cs:13-30`）：每个组件在 `Start` 创建自己的 `ResourceService` 与 `ResourceScope`；`InstantiateAsync` 成功后 `scope.Own` 接管句柄，`OnDestroy` 先销毁 scope 再销毁 service。服务销毁时若仍有已完成句柄会逐个释放；作用域销毁按加入逆序释放，并在单个释放抛异常时继续清理其余句柄，最后抛 `AggregateException`（`ResourceScope.cs:28-41`）。
- 初始化与线程：`ResourceService` 在构造时记录创建线程，公开 API 相关路径校验线程；初始化任务在成功时共享，在 faulted/canceled 后允许重新创建（`ResourceService.cs:24-32`）。后台线程调用会抛 `InvalidOperationException`，且 `ResourceHandle` 保留所有权（`ResourceHandle.cs:21-24`，测试 `BackgroundReleaseIsRejectedWithoutLosingOwnership`）。
- 失败与迟到结果：加载失败时 `OwnAsync` 的 `catch` 会 `operation.Dispose()` 后重抛（`ResourceService.cs:71-91`）。对实例化，后端成功时 `operation.Dispose()` 调用 `Addressables.ReleaseInstance(handle)`，失败时调用 `Addressables.Release(handle)`（`AddressablesResourceBackend.cs:37-47`）。加载期间服务或作用域被销毁时，迟到完成的句柄也会被释放；`ResourceService.InitializeAsync` 在 `await initialization` 后调用 `CheckAvailable()`，若初始化期间服务已被 `Dispose()` 也会抛 `ObjectDisposedException`。示例先 `catch (ObjectDisposedException)` 并静默忽略该路径（`ResourceDemo.cs:22`），其余异常才由 `catch (Exception)` 经 `Debug.LogException` 记录（`ResourceDemo.cs:23`）。
- 当前示例限制：`OnDestroy` 顺序调用 `scope?.Dispose()`、`resources?.Dispose()`，没有 `try/finally`；若 `scope.Dispose()` 抛 `AggregateException`，`resources.Dispose()` 不会执行（`ResourceDemo.cs:26-30`）。`ResourceDemo` 只调用一次 `Start` 中的加载，不实现运行中刷新、重试 UI 或共享服务。

## 2. 接口契约

| 类型 | 实际公开签名 | 当前行为与契约 |
| --- | --- | --- |
| `ResourceDemo` | `[SerializeField] private string prefabAddress = "demo/cube";`；`private async void Start()`；`private void OnDestroy()` | 独立示例所有者：构造并释放自己的 `ResourceService`/`ResourceScope`；`ObjectDisposedException` 静默忽略，其他异常 `Debug.LogException`；不依赖场景单例或 `AppMain`。 |
| `IResourceService` | `Task InitializeAsync()`；`Task<ResourceHandle<T>> LoadAsync<T>(string address) where T : UnityEngine.Object`；`Task<ResourceHandle<GameObject>> InstantiateAsync(string address, Transform parent = null)`；`Task<long> GetDownloadSizeAsync(string addressOrLabel)`；`Task DownloadDependenciesAsync(string addressOrLabel)`；`void Dispose()` | Unity 主线程（创建线程）API；成功后调用方拥有一个需 `Dispose` 的句柄（`IResourceService.cs:7-15`）。 |
| `ResourceService` | `public ResourceService()`；`internal ResourceService(IResourceBackend backend)`；实现上表全部方法 | 默认构造 `AddressablesResourceBackend`；跟踪已创建的 `handles`；`Dispose()` 幂等，释放全部已完成句柄并收集异常为 `AggregateException`，不直接取消进行中的底层加载（`ResourceService.cs:18-22,93-106`）。`LoadAsync`/`InstantiateAsync`/下载查询均先验证地址非空白、初始化并检查服务可用性。 |
| `ResourceScope` | `public T Own<T>(T handle) where T : class, IDisposable`；`public void Dispose()` | 构造时记录线程；`Own` 拒绝 null、检查线程；scope 已销毁时立即 `handle.Dispose()` 再抛 `ObjectDisposedException`；`Dispose` 逆序释放、幂等、异常继续清理并汇总（`ResourceScope.cs:14-41`）。 |
| `ResourceHandle<T>` | `public bool IsReleased { get; }`；`public T Asset { get; }`；`internal ResourceHandle(T value, Action release)`；`public void Dispose()` | 释放前 `Asset` 返回持有值，释放后抛 `ObjectDisposedException`；`Dispose` 只在创建线程执行，先清空释放回调再调用，因此重复释放无副作用且释放异常不会导致二次释放（`ResourceHandle.cs:12-28`）。 |
| `AddressablesResourceBackend`（internal） | 实现 `IResourceBackend`；`InitializeAsync()`、`Load<T>(address)`、`Instantiate(address, parent)`、`GetDownloadSize(key)`、`DownloadDependencies(key)` | 用完成回调桥接 `Task`；实例化参数为 `(address, parent, false, true)`，即不保持世界坐标、跟踪句柄；`ResetInitialization` 在 SubsystemRegistration 时清空静态初始化任务（`AddressablesResourceBackend.cs:11-59`）。 |

不变量：

- 句柄所有权从 `ResourceService.OwnAsync` 交给调用方，再交给 `ResourceScope`；释放由句柄 `Dispose` 触发底层操作释放，不由 scope 直接调用后端。
- 服务与作用域均绑定创建线程；方法调用不是线程安全的，后台线程的释放/作用域操作会被拒绝而不是静默成功。
- 本示例只覆盖 `InstantiateAsync`；`LoadAsync`、下载大小、依赖下载虽有服务和历史测试，当前 `ResourceDemo` 未调用。
- 旧 `ResourceService` / `ResourceScope` 不是当前游戏主链，不能据此推断 `ResourceManager` 的能力（见 [next-round.md「设计边界」](../../ResourceSystem/next-round.md#设计边界) 与 [module-review.md「先确定是哪一套代码」](../../ResourceSystem/review-89d1c81/module-review.md#先确定是哪一套代码)）。

## 3. 扩展方式

### 可操作示例：在现有 Demo 中增加第二个 Prefab

1. 在 `Assets/LGameFramework/Samples/ResourceDemo/Prefabs/` 下由 Unity 创建/保存第二个 Prefab（例如 `AddressableDemoSphere.prefab`，保留 Unity 生成的 `.meta` 与 GUID，不手改 GUID）。当前 `AddressableDemoCube.prefab` 也未入库，需先执行菜单 `LGameFramework/Resources/Create Demo Addressable` 生成。
2. 在 Addressables Groups 中为该 Prefab 配置地址（例如 `demo/sphere`），或扩展 `Assets/LGameFramework/Editor/Resource/ResourceDemoBuilder.cs` 菜单逻辑（属于 `framework-editor`，不在本模块；改动需按该模块范围审核）。不手改场景/Prefab GUID 或 Addressables 序列化引用。
3. 修改 `Assets/LGameFramework/Samples/ResourceDemo/ResourceDemo.cs`（或在同一目录新增一个 MonoBehaviour；`LGameFramework.Samples.asmdef` 已引用 `LGameFramework.Runtime`，无需新增程序集依赖）：增加 `[SerializeField] private string secondPrefabAddress = "demo/sphere";`，并在 `Start` 第一次 `scope.Own(await resources.InstantiateAsync(prefabAddress, transform))` 后追加 `scope.Own(await resources.InstantiateAsync(secondPrefabAddress, transform));`。两个句柄由同一 `ResourceScope` 管理，`OnDestroy` 统一释放；若第二个加载失败，第一个句柄仍已在 scope 中，会在销毁时释放，异常由现有 `catch (Exception)` 记录。若需要独立生命周期，使用独立的 `ResourceScope`，不要在已销毁的 scope 上再次 `Own`。
4. 验收：把挂有该组件的对象放入测试场景，在 Unity Play Mode（Use Asset Database 或已构建 Addressables 内容）确认第二个实例出现；退出 Play/销毁父对象后确认无残留实例、无重复释放或 invalid handle 警告；无效地址确认异常日志；加载完成前销毁所有者确认无孤立实例。当前没有该示例的自动化测试，上述为建议的最小验收步骤，本轮未运行。

## 4. 测试与证据

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| 服务/句柄/作用域生命周期单测 | `Assets/LGameFramework/Tests/EditMode/ResourceServiceTests.cs` 的 16 个 `[Test]`，使用 `FakeBackend` 与 Owner 同步上下文，覆盖独立所有权、重复释放、失败清理、加载中关闭、初始化共享/重试、迟到句柄、下载成功/失败、非法地址、释放异常继续清理、后台线程拒绝 | 历史记录为云端 .NET 8.0.428；本源文件与测试在当前基线存在；本轮未运行 | [module-tests.md「已运行（云端）」](../../ResourceSystem/module-tests.md#已运行云端)；测试源码 `ResourceServiceTests.cs:54-208` | 历史记录；本轮未运行 |
| 脱离 Unity 的替身运行 | `Tools/test_resource_lifecycle.py` 临时生成 net8.0 NUnit 工程，编译 `Runtime/Resource/*.cs`（排除真实 `AddressablesResourceBackend.cs`）与 `ResourceServiceTests.cs`，注入 UnityEngine 桩类型 | 脚本要求 .NET 8 SDK 或 `LGAME_DOTNET`；本轮未运行（未执行 shell） | [module-tests.md「已运行（云端）」](../../ResourceSystem/module-tests.md#已运行云端)；`Tools/test_resource_lifecycle.py:17-31` | 历史记录；本轮未运行；仅证明托管所有权策略 |
| Unity EditMode / PlayMode 真实后端 | `ResourceServiceTests` 的 Unity 运行、示例场景 Play Mode、创建/回收 Cube、无效地址与提前销毁、Bundle/Player 等步骤列于历史验收清单 | 文档版本早于当前基线；本轮未启动 Unity | [module-tests.md「本地 Unity 集成验收（未运行）」](../../ResourceSystem/module-tests.md#本地-unity-集成验收未运行)；[module-tests.md「验收状态」](../../ResourceSystem/module-tests.md#验收状态) | 未运行；历史清单不等于当前通过 |
| `ResourceDemo` 专属自动化 | 无；`MODULES.json` 中本模块 `testPaths` 为空，无测试直接调用 `ResourceDemo.Start/OnDestroy` 或 `ResourceDemoBuilder.CreateDemoAddressable` | 当前基线 | `MODULES.json`、`Assets/LGameFramework/Samples/**` 检索结果 | 缺口 |
| 静态框架检查 | `Tools/validate_framework.py` 历史记录曾检查 meta、程序集引用、Editor 隔离、运行时依赖方向等；脚本当前未检索到对 `ResourceDemo` 的专门检查 | 历史记录；本轮未运行 | [module-tests.md「已运行（云端）」](../../ResourceSystem/module-tests.md#已运行云端) | 历史记录；不等同 Unity 编译或运行 |

## 5. 已知限制、未验证项与下一步

**当前真实限制**

- 模块只有旧资源 API 的单个演示组件；没有多场景/多资源样本、共享服务示例或错误处理 UI。
- 仓库内没有 `AddressableDemoCube.prefab`、Addressables 设置目录或挂载 `ResourceDemo` 的场景对象；首次体验依赖 `framework-editor` 菜单手动生成与手动挂载。未生成前 `demo/cube` 地址不存在，加载会失败并有示例异常日志。
- 每个 `ResourceDemo` 实例自行创建 `ResourceService`/`ResourceScope`，不共享主链服务；`OnDestroy` 中 scope 释放异常会跳过 service 释放；进行中的底层加载不会被主动取消，而是在完成后由迟到检查清理。
- `MODULES.json` 中本模块 `docsPaths`、`testPaths` 仍为空；本页是本轮新增的交接页，尚未登记进索引（本轮按要求只写本文件）。

**未验证项**

- 本轮未执行任何 Unity 编译、EditMode/PlayMode、真实 Addressables Group/Bundle/Player、菜单生成器或 `ResourceDemo` 场景验证；历史文档明确标注本地 Unity 集成验收未运行。
- 未运行 `Tools/test_resource_lifecycle.py` 或 `Tools/validate_framework.py`；第 4 节中的运行结果为历史记录，不代表当前基线通过。
- Mermaid 图未在渲染器中预览，仅人工核对语法与源码名称。

**待确认工程决策 / 建议（未实现）**

- 该模块标为 `legacy`；是保留旧 `ResourceService` 示例作为历史/对照，还是新增基于当前 `ResourceManager` 的示例，需负责人确认，不能默认为已批准替换。
- 若保留，下一步最小可验收任务是在目标版本 Unity 中按 [module-tests.md「本地 Unity 集成验收（未运行）」](../../ResourceSystem/module-tests.md#本地-unity-集成验收未运行) 生成 Prefab、挂载示例并记录实际 PlayMode 证据；同时决定是否为 `ResourceDemo` 增加专属自动化用例并在 `MODULES.json` 注册本页与测试路径。

## 维护检查

- [x] 源码类型、成员、路径与实际文件一致；仅引用当前存在的类型与资源（当前无 Prefab/Scene 已检出）。
- [x] `MODULES.json` 的 `sourcePaths` 为 `Assets/LGameFramework/Samples/**`；`docsPaths`/`testPaths` 仍为空，已在导航与限制中记录。
- [x] 区分当前实现、历史记录、未运行项与建议；未把历史云端测试当作本轮结果。
- [ ] Mermaid 仅人工核对，尚未在渲染器中预览。
