# ArtTools 模块（legacy）

> 当前状态导航；Stars 42 项迁移历史只以 [MIGRATION-TODO.md](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md#当前接入范围) 为唯一进度表，本文不重复复制，也不把旧提案或历史隔离验收写成当前结果。

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-arttools` |
| 状态 | `legacy`（无专属测试；文档核对为静态阅读，未运行 Unity/测试） |
| 负责人 | 待指定 |
| 基线 | `08d90f7`（Mac 源码，2027-01-01 只读核对） |
| 职责 | 美术运行时辅助组件（草地 UV、Ramp 数据）与 Editor 美术检查/批处理工具；不负责生产模型、动作、特效导入链路，也不包含尚未接入的 Stars 工具 |
| 源码目录 | `Assets/Game/Runtime/ArtTools/`（2 个 .cs）；`Assets/Editor/ArtTools/`（14 个 .cs、`LGame.Game.Editor.asmref`、README、MIGRATION-TODO） |
| 程序集 | Runtime 文件归 `LGame.Game`；Editor 文件由 `LGame.Game.Editor.asmref` 指向 `Assets/Game/Editor/LGame.Game.Editor.asmdef`（Editor-only，引用 `LGame.Game`、Addressables、TestRunner） |
| 配置/资源 | 未发现引用 `RampGenerator`/`GrassColorMap` GUID 的 `.unity`、`.prefab` 或 Addressables 配置；`RampGeneratorData` 由 CreateAssetMenu 创建，仓库无对应 `.asset`；目录内无专属 Unity 资源 |
| 直接依赖 | `MODULES.json`：`game-views`（`ViewSocketMap`）。另依赖 `UnityEngine`/`UnityEditor` 与 `LGame.Game` 程序集 |
| 现有文档 | [BindDummy 说明](../../../Assets/Editor/ArtTools/README.md)（[美术约定与输出](../../../Assets/Editor/ArtTools/README.md#美术约定与输出)）、[MIGRATION-TODO](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md)（[当前接入范围](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md#当前接入范围)、[流程与验收](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md#流程与验收)）、[独立验收矩阵](../../../Tools/ArtToolsMigration/Independent-Acceptance-Matrix.md)、[GameEditor 模块](GameEditor.md) |
| 测试入口 | 缺口：`MODULES.json` `testPaths` 为空。现有测试只引用 `game-views` 的 `ViewSocketMap`（`FxPresentationBindingTests`、`EntitySessionTests`），不覆盖本模块 Editor 工具 |

## 1. 设计（先图后文）

### 1.1 总体依赖与边界

```mermaid
flowchart LR
    subgraph EditorAsm["LGame.Game.Editor（Assets/Editor/ArtTools）"]
        VSME["ViewSocketMapEditor"]
        GCME["GrassColorMapEditor"]
        RGE["RampGeneratorEditor"]
        GCT["GradientCreator"]
        RGD["RampGeneratorData"]
        BATCH["SkinnedMeshMotionVectorsTool / AutoTextureSettingAlphaSourceNone / ImageModifierTool / SpriteResizeTool / StarMaterialimporter / TextureReferenceViewerWindow / LightmapBaker / SetTerrainMaterialColor / ResourcePreProcessing"]
    end
    subgraph GameAsm["LGame.Game（Assets/Game/Runtime/ArtTools）"]
        GCM["GrassColorMap"]
        RG["RampGenerator"]
    end
    VSM["ViewSocketMap（game-views，非本模块源码）"]
    UED["SerializedObject / Undo"]
    AD["AssetDatabase / TextureImporter / AssetImporter"]
    LM["Lightmapping / Selection / 场景对象"]
    FS["System.IO 输出文件"]
    VSME -->|"CustomEditor；写 sockets/modelHeight"| VSM
    VSME --> UED
    GCME -->|"CustomEditor"| GCM
    GCME --> UED
    RGE -->|"CustomEditor；预览 SetTexture"| RG
    RGE --> FS
    GCT -->|"读写 _RampList"| RGD
    GCT --> FS
    GCT -->|"GetAssetPath / SetDirty / Refresh / SaveAssets"| AD
    BATCH --> AD
    BATCH --> LM
    BATCH --> FS
```

所有 Editor 入口直接操作 Unity 资产、Importer 或场景对象，未发现运行时调用方；`LGame.Game` 内的两个组件没有引用 `UnityEditor`，也没有在仓库场景/Prefab 中挂载。Editor 程序集引用 `LGame.Game`，不得出现反向依赖。

### 1.2 实际类关系

运行时组件与对应 Inspector：

```mermaid
classDiagram
    class GrassColorMap {
        +List~Material~ GrassMaterialList
        +List~GameObject~ TerrainObject
        -OnEnable()
    }
    class GrassColorMapEditor {
        -GrassColorMap script
        +OnEnable()
        +OnInspectorGUI()
        +setMaterialUV()
        +BoundsToUV(Bounds b) Vector4
        +GetTerrainBounds(List~GameObject~ terrainObjects) Bounds
    }
    class RampGenerator {
        <<ExecuteInEditMode>>
        +int RampCount
        +int oldRampCount
        +int rampTexSize
        +Texture2D finalTex
        +Texture2D finalTexGammma
        +List~Gradient~ RampList
        +List~RampListController~ RampControllerList
        +string finalTexName
        +string outPutPath
        +Material targetMaterial
        +OnValidate()
        +clearFinalTex()
        +InsertRampController()
        +setFinalTex()
        +setFinalTexGammas()
    }
    class RampListController {
        +float Transferrange
        +Color darkColor
        +Color lightColor
        +RampListController()
    }
    class RampGeneratorEditor {
        -SerializedProperty rampTextureSize
        -RampGenerator rampGenerater
        -OnEnable()
        -ShowRampTex()
        +OnInspectorGUI()
    }
    class ViewSocketMapEditor {
        -string[] SocketNames
        -CanBindSelection() bool
        -BindSelection()
        +OnInspectorGUI()
        -BindDummy(GameObject model)
        -FindFirst(Transform parent, string name) Transform
    }
    class ViewSocketMap {
        -Socket[] sockets
        -float modelHeight
        ~float ModelHeight
        ~Transform Find(string id)
    }
    GrassColorMapEditor ..> GrassColorMap : CustomEditor
    RampGenerator *-- RampListController
    RampGeneratorEditor ..> RampGenerator : CustomEditor
    ViewSocketMapEditor ..> ViewSocketMap : SerializedObject
```

独立窗口、批处理与数据类：

```mermaid
classDiagram
    class RampGeneratorData {
        +string _GradientName
        +int _GradientWidth
        +int _GradientHeight
        +List~Gradient~ _RampList
        +List~string~ _RampNameList
    }
    class GradientCreator {
        -int _GradientWidth
        -int _GradientHeight
        -Texture2D _GradientMap
        -Material _TargetMat
        #List~Gradient~ _Gradient
        #List~string~ _GradientNameList
        +RampGeneratorData _RampGeneratorData
        -ShowWindow()
        -OnGUI()
        -GradientListGUI()
        -Save()
        -Create(List~Gradient~ Gradient, int width, int height) Texture2D
    }
    class SkinnedMeshMotionVectorsTool {
        -ApplyChanges(string prefabsInput)
        -ProcessPrefabs(string value)
    }
    class AutoTextureSettingAlphaSourceNone {
        -ApplyChanges(string texturesInput)
        -ProcessTextures(string value)
    }
    class ImageModifierTool {
        -OpenWindow()
        -OpenWindow1()
        -ModifyImages()
        -ModifyImages1()
    }
    class StarMaterialimporter {
        -GpuInstance()
    }
    class TextureReferenceViewerWindow {
        -Texture2D texture
        -List~GameObject~ referencedPrefabs
        +ShowWindow()
        -OnGUI()
        -FindPrefabReferences()
        -IsTextureReferencedInPrefab(GameObject prefab, Texture2D texture) bool
    }
    class SpriteResizeTool {
        -Texture2D originalTexture
        -Texture2D resizedTexture
        -Vector2Int newSize
        -Color fillColor
        -OnGUI()
        -ResizeTexture()
        -GetRecommendedSize(Vector2Int originalSize) Vector2Int
        -GetTextureSettings(Texture2D texture) TextureImporterSettings
        -ApplyTextureSettings(Texture2D texture, TextureImporterSettings settings)
    }
    class PixModeForTextureResize {
        <<enumeration>>
        Center
        Large
    }
    class LightmapBaker {
        -List~GameObject~ affectedObjects
        -Dictionary originalShadowSettings
        +ShowWindow()
        -OnGUI()
        -BakeLightmap()
        -OnLightmappingCompleted()
        +RestoreShadowCastSettings()
    }
    class SetTerrainMaterialColor {
        -ExtractMaterials()
    }
    class ResourcePreProcessing {
        +ClearTransformFloat()
    }
    GradientCreator ..> RampGeneratorData : 读写 _RampList 并 SetDirty
    SpriteResizeTool *-- PixModeForTextureResize
```

命名与分布不一致但属于现状：`GradientCreator` 在 `RampGeneratorTool.cs`，`LightmapBaker` 在 `LightMapBaker.cs`，`TextureReferenceViewerWindow .cs` 文件名含空格；`ViewSocketMapEditor` 在 `LGame.Game.Editor` 命名空间，草地两文件在 `SgameGrass`，其余多为全局命名空间。

### 1.3 关键流程与状态

挂点重建（Editor 内唯一跨 `SerializedObject` 写组件流程）：

```mermaid
flowchart TD
    A["菜单 Tools/Art/BindDummy"] --> B{"CanBindSelection：非播放/待播放、仅 1 个对象、非持久资产"}
    B -->|"否"| B1["菜单不显示/置灰"]
    B -->|"是"| C["BindDummy(Selection.activeGameObject)"]
    D["Inspector 的 BindDummy 按钮"] -->|"播放中或 Persistent 目标禁用"| C
    C --> E{"模型上有 ViewSocketMap"}
    E -->|"否"| F["Undo.AddComponent(ViewSocketMap)"]
    E -->|"是"| G["SerializedObject：sockets.ClearArray"]
    F --> G
    G --> H{"直属子节点存在 Root"}
    H -->|"否"| I["只写 Root → model.transform；modelHeight 不变"]
    H -->|"是"| J["写 Root；按固定 18 名顺序深度优先 FindFirst（区分大小写、含未激活、取首命中）"]
    J --> K{"命中 Top_D"}
    K -->|"是"| L["modelHeight = Top_D.position.y - Root.position.y（世界坐标）"]
    K -->|"否"| M["跳过；modelHeight 保持原值"]
    I --> N["ApplyModifiedProperties；不保存资产"]
    L --> N
    M --> N
```

其余窗口/菜单的写入分支：

```mermaid
flowchart TD
    A["菜单 / 窗口按钮 / Inspector"] --> B{"入口类型"}
    B -->|"路径文本 Regex"| C["SkinnedMeshMotionVectorsTool / AutoTextureSettingAlphaSourceNone"]
    C --> D{"路径对应资产或 Importer 存在"}
    D -->|"是"| E["改属性 → SetDirty / SaveAndReimport / 全局 SaveAssets"]
    D -->|"否"| F["SkinnedMesh 静默跳过；AlphaSource LogError"]
    B -->|"Selection"| G["ImageModifierTool / StarMaterialimporter / ResourcePreProcessing"]
    G --> H{"对象有效"}
    H -->|"是"| I["改 Importer / Material / Transform"]
    H -->|"否"| J["ImageModifier 无空判可空引用；Instancing 空路径返回；Scale 空选区无操作"]
    I --> K["ImageModifier、StarMaterialimporter 全局 SaveAssets；Scale 不标脏不保存"]
    B -->|"Inspector 按钮"| L["GrassColorMapEditor.setMaterialUV / RampGeneratorEditor"]
    L --> M["材质 SetVector/SetTexture 或 SaveFilePanel 写 PNG；不显式保存资产"]
    B -->|"只读查询"| N["TextureReferenceViewerWindow：扫描后只更新窗口列表"]
    B -->|"全库/场景/文件"| O["SetTerrainMaterialColor / LightmapBaker / SpriteResizeTool / GradientCreator"]
    O --> P["改材质内存值 / 写 _ReSize.png / 写 Ramp 文件；LightmapBaker 订阅异步烘焙"]
    P --> Q{"Lightmapping.completed 回调"}
    Q -->|"到达"| R["恢复 shadowCastingMode 并退订"]
    Q -->|"中断或未回调"| S["保持 On；手动 RestoreShadowCastSettings 按源 Prefab 覆盖"]
```

## 2. 职责、契约、生命周期与失败路径

### 2.1 运行时组件与 Inspector

| 文件与入口 | 作用与写入 | 生命周期/所有权 | 失败、丢失与边界 |
| --- | --- | --- | --- |
| `Assets/Game/Runtime/ArtTools/RampGenerator.cs:9` `RampGenerator` / `RampGeneratorEditor.cs` | 组件持有两条 Ramp 纹理和 `List<Gradient>`；`OnValidate` 重建 `finalTex`/`finalTexGammma`（ARGB32）并清空两个列表；`setFinalTex`/`setFinalTexGammas` 按 `RampList` 逐行写像素；Inspector 调整 `RampCount`、编辑渐变，按钮保存 PNG 或 `SetTexture("_RampTexture")` 预览 | 运行时组件但含编辑器工具方法；`OnValidate` 在 Inspector 校验时重置状态；纹理不落盘除非点击保存；Inspector 使用 `CanEditMultipleObjects` 但字段只取 `target` | `OnEnable` 查 `RampTexSize` 与真实字段 `rampTexSize` 不匹配；`setFinalTex`/`setFinalTexGammas` 在 `listCount > rampTexSize` 时整数除法为 0 而不写像素；`RampGeneratorEditor` 减少 `RampCount` 时按 `RampList.Count` 对 `RampControllerList` 调用 `RemoveAt`，而 `InsertRampController` 的 Add 已被注释（`RampGenerator.cs:70-74`），两列表数量不一致时可能抛 `ArgumentOutOfRangeException`；取消 `SaveFilePanel`（`path` 为空）仍调用 `File.WriteAllBytes` 会报错；预览直接改目标材质内存；无 Undo/显式保存 |
| `Assets/Game/Runtime/ArtTools/GrassColorMap.cs:8` `GrassColorMap` / `GrassColorMapEditor.cs` | 组件只保存草地材质与地形/地面对象列表；Inspector 编辑两列表，`setMaterialUV` 调用 `GetTerrainBounds`→`BoundsToUV`（`min.x, min.z, 1/size.x, 0`），对每个材质 `SetVector("_ColorMapUV", uv)` | `GrassColorMap.OnEnable` 每次启用都把两列表重置为空列表；边界取 Terrain 位置+`terrainData.size` 或 MeshRenderer 世界 bounds，跳过 null，低于 2 的 Y 扩展 ±1 并取方形 XZ；材质归场景/资产所有者 | `OnEnable` 会丢失 Inspector 中已填列表；`setMaterialUV` 不标脏、不保存、无 Undo；`GrassMaterialList` 中 null 材质无判空；空地形列表边界未验证 |
| `Assets/Editor/ArtTools/ViewSocketMapEditor.cs:48` `BindDummy` | 见 1.3：`Undo.AddComponent`（如无组件）+ `SerializedObject` 清空并重建 `sockets`，写 `Root` 与 18 个固定挂点名，命中 `Top_D` 时写 `modelHeight` | 修改宿主模型（场景实例或 Prefab 实例）；菜单只在非播放、单选非持久对象时可用；Inspector 按钮在播放或 Persistent 目标时禁用；不自动保存/应用 Prefab override | 每次覆盖旧挂点；缺 `Root` 只写 `Root`、缺 `Top_D` 保留旧高度；18 名缺失即跳过；仅调用 `Undo.SetCurrentGroupName`/`Undo.AddComponent`，属性修改的 Undo 行为未验证；无专属测试与独立验收记录（README 仅使用说明） |

### 2.2 批处理、窗口与只读工具

| 文件与入口 | 作用与写入 | 生命周期/所有权 | 失败、丢失与边界 |
| --- | --- | --- | --- |
| `Assets/Editor/ArtTools/RampGeneratorTool.cs:9` `GradientCreator` + `RampGeneratorData.cs` | 菜单 `Tools/GradientCreator`；每次 `OnGUI` 由 `_Gradient` 重建 `Texture2D`，并通过 `_TargetMat.SetTexture("_RampTexture", _GradientMap)` 赋给目标材质；`Save` 打开 `SaveFolderPanel`，写入选定文件；选中数据资产时回写 `_RampList`、`SetDirty`、`Refresh`、全局 `SaveAssets` | 数据类为 Editor 程序集内 ScriptableObject（CreateAssetMenu）；窗口状态在重绘时实时生成；材质与数据资产归用户选中对象 | 格式下拉 0/1 都写 `.tga`、2 写 `.jpg`，但字节始终 `EncodeToPNG`；取消目录选择后 `path` 为空仍按 `path + "/" + 名称 + 扩展名` 写入；渐变列表无 Undo/变更确认；`OnGUI` 每帧分配纹理 |
| `Assets/Editor/ArtTools/LightMapBaker.cs:6` `LightmapBaker` | 菜单窗口；找出 Point/Rectangle 光源影响的活跃 Renderer（排除 `_Shadow` 结尾），记录 `shadowCastingMode` 并设 `On`，订阅 `Lightmapping.completed` 后 `BakeAsync`；回调恢复原值并退订；另有手动 `RestoreShadowCastSettings` | 状态存窗口实例；异步烘焙完成后恢复；手动恢复按 `PrefabUtility.GetCorrespondingObjectFromOriginalSource` 的源 Prefab 序列化 `m_CastShadows` 回填场景 Renderer | 烘焙中断/取消无回调时保持 `On`；手动恢复要求 Renderer 数量相等且同序同名，会覆盖场景已有 override，不是烘焙前快照；场景修改无 Undo；实际烘焙、取消与自动回调未验证（仅有手动恢复历史验收） |
| `Assets/Editor/ArtTools/SkinnedMeshMotionVectorsTool.cs:29` `ApplyChanges` | 菜单窗口；文本框输入按 `Assets.*?\.prefab` 正则匹配路径，对每个 Prefab 的全部 `SkinnedMeshRenderer`（含未激活）设 `skinnedMotionVectors = false`，`SetDirty` 后全局 `SaveAssets`/`Refresh` | 直接改 Prefab 资产并立即全局保存；无 Undo、无预览 | `Regex` 未锚定且区分大小写，`.` 可匹配空格：从行内任意 `Assets` 匹配到首个 `.prefab`；非法路径 `LoadAssetAtPath` 为空即静默跳过（空 `else`）；每个 Prefab 都触发全局保存，可能连带其他脏资产；入口先 `Debug.LogError` 输入文本 |
| `Assets/Editor/ArtTools/AutoTextureSettingAlphaSourceNone.cs:30` `ApplyChanges` | 菜单窗口；文本框按 `Assets.*\.(png|jpg|jpeg|tga|bmp)` 正则匹配，逐个设 `TextureImporter.alphaSource = None` 并 `SaveAndReimport` | 只改 Importer/meta，不改源图字节；立即持久化 | 正则大小写敏感，列出的大写扩展名（如 `.PNG`）被跳过；Importer 为空时 `LogError` 并继续；无确认、无 Undo |
| `Assets/Editor/ArtTools/ImageModifierTool.cs:33` `ModifyImages` / `ModifyImages1` | 两个菜单与窗口按钮；对 `Selection.GetFiltered(typeof(Texture), DeepAssets)` 逐个取 `TextureImporter` 设 `NormalMap` 或 `Default`，`ImportAsset` 后全局 `SaveAssets`/`Refresh` | 直接改选中贴图 Importer；递归选择目录内资产 | `as TextureImporter` 未判空，遇到非 `TextureImporter`（如 Texture2D 子资产）会空引用，之前项可能已修改；无范围确认/Undo |
| `Assets/Editor/ArtTools/StarMaterialimporter.cs:17` `GpuInstance` | 菜单 `Assets/一键勾选GPU Instance`；取所选对象路径，含 `.` 时取目录，`FindAssets("t:Material", path)` 递归，将材质 `enableInstancing = true`、`SetDirty`，最后全局 `SaveAssets` | 修改选中目录下全部 Material 资产并立即保存 | 不校验 Shader/渲染兼容；路径含点号目录会误判；有效选区无材质也会执行全局保存；空路径提前返回；无 Undo/确认 |
| `Assets/Editor/ArtTools/SpriteResizeTool.cs:118` `ResizeTexture` | 菜单窗口；读取 `originalTexture`，按 Center（填充色）或 Large（双线性）生成新 `Texture2D`，写同目录 `<原名>_ReSize.png`，并复制原图 Importer 设置到新图 | 新文件归生成位置；原图先强制 `isReadable = true` 再 Import，完成后设为 `false` 再 Import（会改原图 Importer/meta） | 原图 null 时 `LogError` 返回；Importer 非 `TextureImporter` 未判空；同名 `_ReSize.png` 直接覆盖；强制关闭原图 Read/Write；尺寸未校验；无 Undo |
| `Assets/Editor/ArtTools/TextureReferenceViewerWindow .cs:50` `FindPrefabReferences` | 菜单窗口；全库扫描两路：Prefab Renderer 的 `sharedMaterials[].mainTexture == texture`，以及资产直接依赖 GUID 等于贴图 GUID；去重后列出，点击定位 Prefab | 只读查询，结果仅在窗口列表；不保存资产 | 只覆盖主贴图与直接依赖，非主贴图/间接引用会漏报；每次全量 `GetAllAssetPaths`/依赖查询，大工程耗时；`texture` 为空直接返回 |
| `Assets/Editor/ArtTools/SetTerrainMaterialColor.cs:10` `ExtractMaterials` | 菜单 `自动化工具/TA工具/给所有Terrain材质刷新Color的数值`；扫描所有 Material，过滤路径/名称同时含 `Map` 与 `Terrain` 且 Shader 名含 `SGame/Terrain/TerrainLit_TArray`，把 `_Color0..3` 复制到 `_DiffuseRemapScale0..3` | 全库材质扫描；直接改材质对象内存值 | 无显式 `SetDirty`/保存（代码中已注释）、无 Undo、无预览；依赖目标 Shader 存在；另有一次未使用的场景对象查找 |
| `Assets/Editor/ArtTools/ResourcePreProcessing.cs:9` `ClearTransformFloat` | 菜单 `自动化工具/浮点数点高管/处理浮点数Scale #&C`（优先级 10）；对 `Selection.gameObjects` 的 `localScale` 三轴 `Math.Round(..., 3)`（中点取偶） | 只改所选 Transform 内存值；不标脏、不保存、无 Undo | 空选区无操作；未验证物理快捷键；不处理 position/rotation |

## 3. 缺失契约设计（建议，未实现）

当前模块没有统一契约，以下为建议补齐项，不代表已批准实现：

1. **范围与输入契约**：每个工具声明输入来自 Selection、目录还是文本；文本路径逐行解析并 `Trim`，禁止用宽松正则从自由文本截取路径；全库/场景扫描须显式确认；返回“命中/跳过/失败”清单。
2. **写入与保存契约**：逐资产修改、逐资产 `SetDirty`/导入；工具循环内禁止全局 `AssetDatabase.SaveAssets`/`Refresh`；取消对话框必须在任何写入前返回；文件输出格式须与 `EncodeToPNG` 等编码一致，覆盖同名文件前确认。
3. **既有资产与 Importer 契约**：默认不改源图 Importer/`.meta`；确需改动时（如 `SpriteResizeTool` 的 Read/Write、AlphaSource 重导）在验收中列为副作用；不手改 GUID。
4. **状态与预览契约**：`GrassColorMap.OnEnable`、`RampGenerator.OnValidate` 不得无提示清空已序列化数据；预览写入共享材质需可撤回或明确标脏；`BindDummy` 覆盖旧挂点前需确认或可恢复，并明确属性修改的 Undo 范围。
5. **失败语义**：移除无判空强转与静默跳过；按项失败时停止或跳过并报告，声明是否允许部分写入；空列表、空选区、无效路径分别给出明确结果。
6. **只读与写入分离**：`TextureReferenceViewerWindow` 保持只读；批改工具不注册自动调度。
7. **测试与索引**：新增专属 EditMode 测试路径并登记 `testPaths`；当前 `LGame.Game.Tests.EditMode` 未引用 `LGame.Game.Editor`，需要时显式加入；本文件尚未登记到 `MODULES.json` 的 `docsPaths`（索引另行协调）。

## 4. 扩展方式（示例，未创建文件）

以在 `Assets/Editor/ArtTools/` 新增一个只读材质检查窗口为例：

1. 新建 `Assets/Editor/ArtTools/ExampleMaterialAuditWindow.cs`，Unity 自动生成 `.meta`；该目录由现有 `LGame.Game.Editor.asmref` 编入 `LGame.Game.Editor`，无需新增 asmdef/asmref，也不得被 Runtime 引用。
2. 若新增运行时组件（仅数据/预览）：放 `Assets/Game/Runtime/ArtTools/`，只引用 `UnityEngine`，进入 `LGame.Game`；对应 Inspector 放 `Assets/Editor/ArtTools/` 并用 `[CustomEditor]` 接线，避免 `Runtime` 使用 `UnityEditor`。
3. 菜单沿用现有前缀之一（`自动化工具/...` 或 `Tools/...`）并在 README 记录；本任务不重命名旧菜单。
4. 按第 3 节契约实现：Selection 范围、只读/预览不落盘、逐项跳过报告、无全局 `SaveAssets`、取消不写入。
5. 验收：在 `Assets/Game/Tests/EditMode/` 新增该工具的真实 Unity Editor 用例（需给测试 asmdef 添加 `LGame.Game.Editor` 引用），覆盖正常、空选区、无效输入和“不写资产”断言；按已授权的正常项目测试/验收入口执行（先确认目标工程未被占用、不关闭用户现有 Editor）；隔离验收仅在用户明确要求时使用。
6. 同步索引：单独更新 `MODULES.json` 的 `docsPaths`（加入本文）及有测试后的 `testPaths`。

## 5. 测试与历史证据

以下均为仓库既有记录；本轮仅静态阅读，未运行命令、Unity 或测试。

| 场景 | 入口/断言 | 源版本与环境 | 证据 | 状态 |
| --- | --- | --- | --- | --- |
| 本模块当前代码核对 | 类型、成员、入口与写入路径 | `08d90f7` Mac 源码；静态阅读 | 本文图与表 | 静态核对；未编译、未运行 |
| BindDummy / `ViewSocketMapEditor` | 挂点查找顺序、Root/Top_D 高度、覆盖与失败路径 | 当前源码与 README | [README](../../../Assets/Editor/ArtTools/README.md#美术约定与输出) | 无专属测试与独立验收记录；未运行 |
| 已接入的 12 项 Stars 工具 | 各自隔离 Unity 行为断言 | 强子独立临时工程（同版本 Unity）；历史记录结论如上表 | [MIGRATION-TODO 当前接入范围](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md#当前接入范围)、[独立验收矩阵](../../../Tools/ArtToolsMigration/Independent-Acceptance-Matrix.md) | 历史（隔离 Unity）；#10/19/20/22/23/35 曾核主项目编译清单与 DLL；#21/27/28/29/39/40 登记主项目待刷新；本轮未复跑 |
| 其余 30 项 Stars 工具 | 无 Project3D 入口，仅固定源存档 | — | [MIGRATION-TODO](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md#当前接入范围) | 未接入，不计入实现；[依赖替代候选](../../../Assets/Editor/ArtTools/MIGRATION-TODO.md)未装入主工程、未确认等价 |
| `RampGenerator` / `GrassColorMap` 运行时组件 | 隔离算法/材质验收历史 | 强子隔离 Unity（对应 #28/#40） | [独立验收矩阵](../../../Tools/ArtToolsMigration/Independent-Acceptance-Matrix.md) | 历史部分验收；原 Shader、旧资产 GUID、真实 Inspector 按钮/预览未全验；仓库未发现场景/Prefab 引用 |

## 6. 已知限制、未验证项与下一步

- **已知实现限制**：`RampGeneratorEditor` 字段名不匹配、`RampGenerator.OnValidate` 重置列表、`setFinalTex`/`setFinalTexGammas` 渐变数大于 `rampTexSize` 时整数除法为 0、`RampControllerList` 与 `RampList` 数量不一致时删减可能越界；`GrassColorMap.OnEnable` 清空列表；`GradientCreator` 扩展名与编码不一致、取消仍可能写入；`SpriteResizeTool` 改动原图 Importer；批量工具存在全局 `SaveAssets` 与无判空强转；`LightmapBaker` 中断不自动恢复且手动恢复覆盖 override；`SetTerrainMaterialColor` 依赖特定 Shader 且不显式保存；`TextureReferenceViewerWindow` 只覆盖主贴图/直接依赖。
- **未验证项**：本模块无专属测试；当前源码未在本轮编译或运行；Editor 工具对生产资产的写入、Shader 表现、Prefab override、Undo 实际范围均未验证。
- **下一步**：先按第 3 节冻结最小契约并补真实 Editor 用例；测试通过后再考虑把对应工具从 `legacy` 提升；修复行为偏差需单独批准，避免破坏 Stars 迁移一致性。
- **索引缺口**：`MODULES.json` 目前仅列 README 与 MIGRATION-TODO，未列本文；`testPaths` 为空，按交付规范另行更新。
