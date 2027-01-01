# framework-editor 模块文档（framework-editor）

> 增量导航补充。基线：Mac HEAD `08d90f7`（用户给定；本次仅只读核对源码与文档，未运行 shell、Unity、测试、网络或 git，未核查工作区差异，未修改索引）。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `framework-editor` |
| 状态 | `legacy`（按现行索引；`docsPaths`/`testPaths` 为空，未达完整门禁） |
| 负责人 | 待指定 |
| 职责 | 提供一个 Unity Editor 菜单工具：确保示例 Cube Prefab 存在，并在项目 Addressables 默认组登记地址 `demo/cube`。不负责运行时加载、场景挂接或 Addressables 内容构建。 |
| 源码目录 | `Assets/LGameFramework/Editor/**`：`LGameFramework.Editor.asmdef`、`Resource/ResourceDemoBuilder.cs`（另含对应 `.meta`） |
| 程序集 | `LGameFramework.Editor`（`includePlatforms: ["Editor"]`，`rootNamespace: "LGameFramework"`）。asmdef 引用 `LGameFramework.Runtime`、`Unity.Addressables`、`Unity.Addressables.Editor`；源码仅使用 `UnityEditor`、`UnityEditor.AddressableAssets*`、`UnityEngine`，未引用 `LGameFramework.Runtime` 类型。项目固定 Addressables `1.21.21`（[manifest.json](../../../Packages/manifest.json)）。 |
| 配置/资源 | 模块自身无资产、场景或 Prefab。工具操作生成物 `Assets/LGameFramework/Samples/ResourceDemo/Prefabs/AddressableDemoCube.prefab`（当前 checkout 不存在，仅有 [Prefabs/README.md](../../../Assets/LGameFramework/Samples/ResourceDemo/Prefabs/README.md)）以及项目 Addressables 设置/`DefaultGroup` 条目（当前 checkout 无 `Assets/AddressableAssetsData`）。示例消费方 [ResourceDemo.cs](../../../Assets/LGameFramework/Samples/ResourceDemo/ResourceDemo.cs#L9) 的序列化默认地址同为 `demo/cube`，不属于本模块源码。 |
| 直接依赖 | 仅模块 ID `framework-core`（编译程序集粒度：asmdef 引用 `LGameFramework.Runtime`，源码无类型调用）。外部依赖：UnityEditor、`Unity.Addressables`、`Unity.Addressables.Editor`。 |
| 现有文档 | 无原模块文档；本文补齐入口。相关但要区分状态：[MODULES.md](../MODULES.md) 当前仍记“无模块专属 Markdown”；[资源目录规范 · 四、现有工程衔接](../../Standards/ResourceStructure.md#四现有工程衔接) 确认示例生成路径；[本轮修改](../../ResourceSystem/module-changes.md#完成任务) 是历史交付记录；[验证记录 · 本地 Unity 集成验收（未运行）](../../ResourceSystem/module-tests.md#本地-unity-集成验收未运行) 是未执行的计划步骤；[运行时设计适用范围](../../ResourceSystem/current-design.md) 明确示例中的 `ResourceService`/`ResourceScope` 不属于当前主链。 |
| 测试入口 | 无模块专属测试（`testPaths` 为空，缺口）；无行为测试或历史运行证据。静态脚本 `Tools/validate_framework.py` 检查全仓 Assets 的 `.meta` 完整性/孤立 `.meta`/重复 GUID、程序集重复名与引用/Editor-only 隔离、运行时目录禁止 `UnityEditor` 与 `LGame.Game` 引用、`manifest.json`/`packages-lock.json` 直接依赖版本固定及 AppMain GUID；不执行菜单，也不验证本工具行为。 |

## 1. 设计（先图后文）

### 1.1 边界与依赖

```mermaid
flowchart LR
    MENU["Unity 菜单<br/>LGameFramework/Resources/Create Demo Addressable"] --> TOOL["ResourceDemoBuilder.CreateDemoAddressable()"]
    TOOL -->|"AssetDatabase / PrefabUtility"| PREFAB["Samples/ResourceDemo/Prefabs/<br/>AddressableDemoCube.prefab（当前不存在）"]
    TOOL -->|"GetSettings(true) / DefaultGroup 条目"| ADDR["项目 Addressables 设置<br/>地址 demo/cube（当前无设置资产）"]
    TOOL -->|"PingObject（高亮/定位，不改变选中） + Debug.Log"| CONSOLE["Editor 高亮/定位 / 日志"]
    SAMPLE["ResourceDemo.cs（示例，非本模块）<br/>prefabAddress = demo/cube"] -.->|"运行期按地址加载；<br/>走旧 ResourceService / ResourceScope"| ADDR
    ASM["LGameFramework.Editor.asmdef"] -.->|"仅编译引用，源码未用其中类型"| CORE["LGameFramework.Runtime<br/>framework-core"]
```

本模块是示例资产的编辑器辅助，不调用任何框架运行时类型。生成的 Prefab/Addressables 条目归项目资产所有；工具不创建 Addressables 构建结果，也不把示例组件挂到场景。

### 1.2 实际类关系

```mermaid
classDiagram
    class ResourceDemoBuilder {
        <<static>>
        +CreateDemoAddressable() void
    }
    class AssetDatabase {
        <<UnityEditor>>
    }
    class PrefabUtility {
        <<UnityEditor>>
    }
    class EditorGUIUtility {
        <<UnityEditor>>
    }
    class AddressableAssetSettingsDefaultObject {
        <<Unity.Addressables.Editor>>
    }
    class AddressableAssetSettings {
        <<Unity.Addressables.Editor>>
    }
    ResourceDemoBuilder ..> AssetDatabase : IsValidFolder/LoadAssetAtPath/CreateFolder/AssetPathToGUID/SaveAssets
    ResourceDemoBuilder ..> PrefabUtility : SaveAsPrefabAsset
    ResourceDemoBuilder ..> EditorGUIUtility : PingObject
    ResourceDemoBuilder ..> AddressableAssetSettingsDefaultObject : GetSettings(true)
    ResourceDemoBuilder ..> AddressableAssetSettings : DefaultGroup/FindAssetEntry/CreateOrMoveEntry/SetDirty
```

`ResourceDemoBuilder` 为无实例状态的静态类，唯一公开方法带 `[MenuItem("LGameFramework/Resources/Create Demo Addressable")]`（`ResourceDemoBuilder.cs:10-35`）；路径、地址和文件夹名均为方法内常量，不是可配置字段。

### 1.3 关键流程与失败路径

```mermaid
flowchart TD
    A["菜单 Create Demo Addressable"] --> B{"IsValidFolder(Prefabs)?"}
    B -->|"否"| C["AssetDatabase.CreateFolder(Parent, \"Prefabs\")"]
    B -->|"是"| D{"LoadAssetAtPath&lt;GameObject&gt;(path) 非空?"}
    C --> D
    D -->|"否"| E["CreatePrimitive(Cube)<br/>PrefabUtility.SaveAsPrefabAsset(cube, path)<br/>finally DestroyImmediate(cube)"]
    D -->|"是"| F["复用现有 Prefab"]
    E -->|"返回值未检查；若返回 null 仍继续（实际结果待验证）"| G
    F --> G
    G --> H["AssetPathToGUID(path)<br/>settings.FindAssetEntry(guid)"]
    H --> I{"existing == null?"}
    I -->|"是"| J["CreateOrMoveEntry(guid, DefaultGroup)<br/>SetAddress(\"demo/cube\")<br/>SetDirty(EntryModified, true)"]
    I -->|"否"| K["跳过地址写入<br/>既有地址即使不同也不修正"]
    J --> L["AssetDatabase.SaveAssets()"]
    K --> L
    L --> M["PingObject(LoadAssetAtPath&lt;GameObject&gt;(path))<br/>高亮/定位，不改变选中；Debug.Log 提示"]
    C -.->|"未检查返回值；异常向上传播"| FAIL["失败路径：未捕获异常中止后续步骤<br/>无回滚、无重试；可能残留部分资产"]
    E -.->|"若 SaveAsPrefabAsset 抛异常：<br/>finally 销毁临时 cube，异常传播"| FAIL
    G -.->|"设置读取/创建异常向上传播"| FAIL
    NOTE["待验证推断：SaveAsPrefabAsset<br/>返回 null 而不抛异常时的后续 API 结果"] -.-> E
```

### 1.4 结构说明

- **当前真实实现**：单文件、单菜单入口；在 Editor 主线程同步执行。正常顺序为“确保目录与 Prefab → 读取或创建 Addressables 设置 → 按 GUID 查找条目 → 缺失时在 `DefaultGroup` 创建并写入地址 → `SaveAssets` → `PingObject` 高亮/定位、日志”。
- **重复调用**：Prefab 已存在则复用；GUID 已有条目则跳过 `SetAddress`，因此不会把已被改成其他地址的条目修复回 `demo/cube`。目录已存在时跳过 `CreateFolder`。
- **失败与所有权**：仅 `SaveAsPrefabAsset` 外有 `try/finally` 销毁临时 Cube；其他步骤无异常处理、返回值校验或事务回滚。`GetSettings(true)` 可能在首次调用时创建项目 Addressables 设置；该设置与生成的 Prefab、条目由项目和 Addressables 管理，本模块不持有运行时资源句柄。
- **与示例的边界**：[module-changes.md](../../ResourceSystem/module-changes.md#完成任务) 的历史记录称“一键创建 demo/cube 的编辑器工具与 ResourceDemo”已完成；该记录不代表当前已运行验收。`ResourceDemo` 仍是旧 `ResourceService`/`ResourceScope` 示例（[current-design.md](../../ResourceSystem/current-design.md) 开头说明其不是当前 `ResourceManager` 主链），且工具源码不引用 `ResourceDemo`。
- **当前 checkout 静态事实**：`Samples/ResourceDemo/Prefabs` 仅有说明文件，无 `AddressableDemoCube.prefab`；仓库无 `Assets/AddressableAssetsData`。因此首次在 Unity 中执行该菜单会触发资源/设置创建路径，但本次未实际执行。

## 2. 接口契约

当前真实实现：

- `public static void CreateDemoAddressable()`（`Assets/LGameFramework/Editor/Resource/ResourceDemoBuilder.cs:11`）：无参数、无返回值；菜单 `LGameFramework/Resources/Create Demo Addressable`；仅 Editor 主线程同步调用，无异步、取消或进度回报。
- 输入隐式来自项目当前状态：示例目录、目标 Prefab、Addressables 设置及 `DefaultGroup`。输出/副作用：在 `Assets/LGameFramework/Samples/ResourceDemo/Prefabs/AddressableDemoCube.prefab` 创建或复用 Cube Prefab；为 GUID 缺失条目创建 Addressable 条目并设地址 `demo/cube`；保存项目资产；调用 `EditorGUIUtility.PingObject` 在 Editor 中高亮/定位目标对象（不改变当前选中），并写提示日志。
- 失败行为：仅临时 Cube 的 `finally` 清理有源码保证（`ResourceDemoBuilder.cs:19-21`）。`SaveAsPrefabAsset` 返回值未检查且没有 `catch`：若调用抛异常，异常直接传播出方法，`finally` 销毁临时 Cube，后续设置读取、条目写入、保存、Ping 和日志不执行；若调用返回 `null` 而不抛异常，源码没有停止分支，仍继续执行 `GetSettings(true)`、`AssetPathToGUID`、条目写入、`SaveAssets`、Ping 和日志，后续各 API 的实际结果属待验证推断。当 `LoadAssetAtPath<GameObject>(path) == null`（包括路径被非 GameObject 资产占用）时，源码进入上述保存分支；具体是抛异常还是返回 `null` 由 Unity 运行时决定，本源码无法确定。其余步骤的异常未被捕获，也未检查 `CreateFolder`、`CreateOrMoveEntry` 等返回值，无部分完成回滚。
- 资源所有权：不持有或归还运行时资源，不调用 `ResourceScope`/`ResourceManager`。生成的 Prefab 和 Addressables 条目属于项目资产；示例场景对象及其实例生命周期由示例自身管理。
- 兼容契约：菜单路径、Prefab 路径、地址 `demo/cube`、`DefaultGroup` 是当前硬编码约定；地址变化需同步示例 `ResourceDemo.prefabAddress` 默认值及 [Prefabs/README.md](../../../Assets/LGameFramework/Samples/ResourceDemo/Prefabs/README.md)。当前没有已提交 Prefab GUID 或场景引用；后续若新增/移动资源必须保留原 `.meta`/GUID，不得手改 GUID。
- 未确认事项（非既有契约）：是否继续保留旧示例消费链、是否允许工具自动创建项目 Addressables 设置、是否扩展到当前资源主链，均待确认。

## 3. 扩展方式

以新增一个同类示例 Prefab 菜单工具或扩展现工具的步骤为例（均为后续工作建议，本次未实施）：

1. 修改 `Assets/LGameFramework/Editor/Resource/ResourceDemoBuilder.cs`，或在 `Assets/LGameFramework/Editor/` 下新增脚本/子目录；新增 Unity 资产须有配套 `.meta`，移动既有脚本时保留原 `.meta`/GUID。程序集已限定 Editor 且引用 `LGameFramework.Runtime`、`Unity.Addressables`、`Unity.Addressables.Editor`；若新增源码调用运行时类型，需重新核对模块边界与 `framework-core` 依赖说明。
2. 明确使用的固定路径、唯一菜单路径和唯一地址；修改示例路径/地址时同步 `Assets/LGameFramework/Samples/ResourceDemo/ResourceDemo.cs` 默认值及 `Prefabs/README.md`（这些文件归属示例，不在本模块源码范围）。不要手改 Prefab/场景 GUID；若工具需要挂组件或创建场景引用，应先确认资产归属和所有权，而不是复制现有工具直接改 GUID。
3. 验收（需授权且空闲的 Unity Editor）：正常用例执行菜单，确认 Prefab 导入成功、Addressables `DefaultGroup` 出现地址 `demo/cube` 的条目；边界用例重复执行，确认 Prefab 和条目复用且地址不变，并覆盖目录/设置缺失路径；失败负控覆盖只读或非法路径、`SaveAsPrefabAsset` 失败，观察临时 Cube 是否销毁、是否残留部分资产。真实调用链还需在已授权 Editor 中按 [计划步骤](../../ResourceSystem/module-tests.md#本地-unity-集成验收未运行) 挂接示例并运行；不得用静态脚本代替。当前无自动化测试文件；若新增测试，应放到相应测试模块并同步索引（本次未改索引）。

## 4. 测试与证据

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| API、分支与失败路径 | 静态核对 `ResourceDemoBuilder.CreateDemoAddressable()` 全部分支与异常处理 | 当前 checkout，Mac HEAD `08d90f7`（用户给定） | [ResourceDemoBuilder.cs](../../../Assets/LGameFramework/Editor/Resource/ResourceDemoBuilder.cs) | 静态核对，本次未运行 Unity |
| 当前资产状态 | `Prefabs` 下无 `AddressableDemoCube.prefab`；无 `Assets/AddressableAssetsData` | 当前 checkout，Mac HEAD `08d90f7` | 文件检索；[Prefabs/README.md](../../../Assets/LGameFramework/Samples/ResourceDemo/Prefabs/README.md) | 静态核对 |
| 程序集与静态契约边界 | `Tools/validate_framework.py` 检查 `.meta`/GUID、程序集引用与 Editor-only 隔离、运行时目录依赖边界、包版本固定及 AppMain GUID | 历史云端记录；脚本不执行菜单 | [验证记录 · 已运行（云端）](../../ResourceSystem/module-tests.md#已运行云端)、[validate_framework.py](../../../Tools/validate_framework.py) | 历史，本次未运行；不覆盖工具行为 |
| 正常/边界/失败行为 | 无专属测试路径（`testPaths` 为空）；计划中“菜单创建 demo/cube，挂 ResourceDemo 进 Play”属未执行步骤 | — | [验证记录 · 本地 Unity 集成验收（未运行）](../../ResourceSystem/module-tests.md#本地-unity-集成验收未运行) | 未覆盖（缺口） |
| Addressables 构建/Player | 无 | — | — | 未验证 |

## 5. 已知限制、未验证项与下一步

- 当前限制：仅一个硬编码菜单/路径/地址/默认组；不修正已有条目的错误地址；不检查目录/Prefab/条目创建结果；无事务回滚、重试或确认对话框；`GetSettings(true)` 可能自动创建/改动项目设置；`SaveAssets` 为全局保存副作用。
- 当前缺口：无模块专属测试、无已验证的真实 Unity 菜单运行证据；示例消费方仍是旧 `ResourceService` 链，不能作为当前 `ResourceManager` 已打通的证据；本文写入后 `MODULES.json` 的 `docsPaths` 与 `MODULES.md` 尚未同步（本次仅允许写本文）。
- 工程决策待确认：模块负责人；该工具保留为临时示例辅助还是迁移到当前资源主链；是否允许自动创建 Addressables 设置；是否补充 EditMode 行为测试及索引 `testPaths`。均未获批准。
- 下一步最小任务（建议）：为菜单工具补充针对正常创建/复用/已有条目不改地址/失败清理的 EditMode 测试，并在授权 Editor 环境下记录一次真实执行证据；确认后再决定索引更新与是否对齐当前 `ResourceManager` 示例。
- 图示说明：Mermaid 为源码手写并做语法自查，本次未在渲染器实际预览或放大。
