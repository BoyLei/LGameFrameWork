# stars-compatibility-windows 模块交接（临时）

> **证据边界**：本文依据 2027-01-01 Windows P3D Phase5 stable snapshot 的选定源码方法体与历史报告（`coverage-v2/phase5-compat-source.txt`），并沿用此前声明/asmdef 摘录（`coverage-v2/windows-evidence.txt`）。快照不是完整源码：`StarsArtParityRendererFeature.cs` 仅提供 1–113 行、`Docs/Starfall/phase5-evidence.md` 仅提供 1–10 行；`StarsArtParityCamera`、`FogPass`、`TerrainProducerPass` 完整体及 Shader/场景/Prefab/GUID 均未提供。未执行新运行：未打开 Unity、未编译、未运行 EditMode/PlayMode/Player、未做视觉 A/B 或网络检查；Mac 工作区无 `Assets/StarsCompatibility`。以下“已证实”仅指所给源码片段与历史报告，**不构成完整源码审阅、Unity 运行时验收或当前快照验收通过**。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `stars-compatibility-windows` |
| 状态 | `legacy`；Windows-only，活跃未冻结的本地工作快照（此前证据标 HEAD `08d90f7`，可变；本页引用 Phase5 stable snapshot 2027-01-01 的选定方法体与历史报告） |
| 负责人 | 待指定 |
| 基线 | Windows 2027-01-01 Phase5 快照选定方法体 + 历史报告；其余来自早期声明/asmdef 摘录。本机 Mac 无此目录，未核实完整源码或 Unity 当前运行 |
| 职责 | 承载 `Assets/StarsCompatibility/**` 自研适配目录：URP 14 会话级临时管线/相机设置与 Volume profile 克隆（`StarsArtParitySession`）、按相机 marker 启用的渲染 Pass 编排（`StarsArtParityRendererFeature`）、显式 opt-in 的 legacy Bloom/film 后处理（`StarsLegacyPostPass`）、自定义阴影包装及软阴影/临时深度纹理兼容（`StarsCustomShadowRendererFeature`、`StarsUrpQualityAdapter`、`StarsUrpShadowTextureAdapter`）、Animancer 图形释放、Timeline 剪辑颜色显示。Starfall 是本地单机演示，不是原 Stars 服务器逻辑的验证，也不是未来网络/多人架构的实现依据 |
| 源码目录 | `Assets/StarsCompatibility/**`：已见实际方法体 `Animation/AnimancerGraphAdapter.cs`、`Rendering/StarsArtParitySession.cs`、`Rendering/StarsArtParityRendererFeature.cs`（1–113 行）、`Rendering/StarsLegacyPostPass.cs`、`Rendering/StarsCustomShadowRendererFeature.cs`、`Rendering/StarsUrpQualityAdapter.cs`、`Rendering/StarsUrpShadowTextureAdapter.cs`、`Timeline/Editor/BattleDebugClipEditor.cs`、`Timeline/Editor/StageClipEditorAdapter.cs`；仅声明 `Rendering/StarsArtParityCamera.cs`、`Rendering/Editor/StarsArtParityAssetBuilder.cs`、`Rendering/LegacyCustomShadowManagerAndPass.cs`（仅 `ShadowMapNode`） |
| 程序集 | asmdef 仍只证实 `Stars.Rendering.Compatibility`（引用 URP Core/Universal Runtime，`autoReferenced: true`）与 Editor-only `Stars.Rendering.Compatibility.Editor`；`Animation` 与 `Timeline` 的 asmdef/平台限制在证据中仍未出现。源码实际命名空间：`Stars.Rendering.Compatibility`（Session、两 RendererFeature、LegacyPostPass、QualityAdapter）、`UnityEngine.Rendering.Universal.Internal`（ShadowTextureAdapter）、`Stars.Compatibility.Animation`（AnimancerGraphAdapter）、`Stars.Timeline.Compatibility`（Timeline 编辑器） |
| 配置/资源 | 代码层仅证实 Shader 回退名：`Hidden/Stars/ArtParity/Bloom`、`Hidden/Stars/ArtParity/Composite`、`SGAME/Screen Fog And Cloud Shadow`；Session 运行时创建子物体 `Stars parity session volume`。历史方案另称 `StarsLegacyBloom.shader`、`StarsLegacyComposite.shader`、菜单 `Starfall/Create isolated Stars parity renderer` 及 `Rendering/Starfall/StarfallParityPipeline.asset`、`StarfallParityRenderer.asset`，但这些资产路径、GUID、实际挂载与 `StarsArtParityAssetBuilder.Create` 方法体本次未提供，仍属缺口 |
| 直接依赖 | `MODULES.json` 中 `dependencies` 留空（[模块索引](../MODULES.md)）。本模块 asmdef 无 LGame/Addressables 引用，外部包为 URP Core/Universal Runtime；方法体证实实际调用 URP、Animancer（`AnimancerComponent.IsPlayableInitialized`/`Playable.DestroyGraph`）、Unity Timeline/UnityEditor.Timeline 及业务类型 `BattleDebugAsset`、`ClipStage*Asset`/`TriggerStageAsset` 等；Animation/Timeline 的编译归属和 Animancer 外部依赖归属仍待核实 |
| 现有文档 | 已读正文：`Docs/StarsMigration/final-validation-summary.md:1–10`、`Docs/StarsMigration/Starfall-ArtParity-Integration.md:1–34`、`Docs/Starfall/phase5-evidence.md:1–10`（仅前 10 行）；仅见标题/部分目录：Starfall 的 [README](../../Starfall/README.md)、[后续优先事项](../../Starfall/next-round.md)、[配置映射](../../Starfall/source-map.md)、[验收索引](../../Starfall/module-tests.md) |
| 测试入口 | 缺口：未提供任何自动化测试文件、命令或当前可运行入口，`testPaths` 为空；仅有历史 Windows Editor 报告与 `phase5-evidence.md` 所述 `Starfall/Play Game` 入口记录，未在本会话复跑 |

## 1. 设计

### 1.1 程序集与编译引用

```mermaid
flowchart LR
    SFE["LGame.Game.Starfall.Editor<br/>（入站 asmdef 引用）"] --> SRC
    SF["LGame.Game.Starfall<br/>（入站 asmdef 引用）"] --> SRC["Stars.Rendering.Compatibility<br/>Assets/StarsCompatibility/Rendering"]
    SRE["Stars.Rendering.Compatibility.Editor<br/>Rendering/Editor · Editor-only"] --> SRC
    SRC --> URPC["Unity.RenderPipelines.Core.Runtime（外部）"]
    SRC --> URPU["Unity.RenderPipelines.Universal.Runtime（外部）"]
    SRE --> URPC
    SRE --> URPU
    UNK["Animation/ 与 Timeline/<br/>证据未见 asmdef"]
```

- 入站引用仍只证明 Starfall 两个程序集在编译期引用 `Stars.Rendering.Compatibility`；方法体给出 Session/Feature/Pass 行为，但本次源码摘录未含 Starfall 调用点或场景/Prefab 挂载证据。
- `AnimancerGraphAdapter.cs` 实际使用 Animancer，`BattleDebugClipEditor.cs`/`StageClipEditorAdapter.cs` 实际位于 `Stars.Timeline.Compatibility` 并引用 Timeline 编辑器类型；但 `Animation/`、`Timeline/` 的 asmdef、平台限制及 Animancer 包来源仍未提供，不推断编译归属。
- 本模块 asmdef 无 LGame/Addressables 引用；与 `starfall-windows` 的已证实关联仅为索引导航、上述入站编译引用，以及历史方案中的接线说明。

### 1.2 声明层关系（保留原声明图）

```mermaid
classDiagram
    class MonoBehaviour
    class ScriptableRendererFeature
    class ScriptableRenderPass
    class CustomShadowCasterPass
    class IDisposable
    class AnimancerComponent

    class StarsArtParityCamera {
        +Vector4 FilmA
        +Vector2 FilmB
    }
    MonoBehaviour <|-- StarsArtParityCamera

    class StarsArtParityRendererFeature {
        +Create() void
        +AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) void
    }
    ScriptableRendererFeature <|-- StarsArtParityRendererFeature

    class StarsArtParitySession {
        +StarsArtParitySession(Camera target, UniversalRenderPipelineAsset isolatedPipeline)
        +ApplyProfile(VolumeProfile originalProfile, string mapId) void
        +Dispose() void
    }
    IDisposable <|.. StarsArtParitySession

    class StarsCustomShadowRendererFeature {
        +Create() void
        +AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) void
    }
    ScriptableRendererFeature <|-- StarsCustomShadowRendererFeature

    class LegacyShadowPass
    CustomShadowCasterPass <|-- LegacyShadowPass

    class StarsLegacyPostPass {
        +StarsLegacyPostPass(Shader bloom, Shader compositeShader)
        +Setup(StarsArtParityCamera value) bool
        +OnCameraSetup(CommandBuffer cmd, ref RenderingData data) void
    }
    ScriptableRenderPass <|-- StarsLegacyPostPass
    IDisposable <|.. StarsLegacyPostPass
    StarsLegacyPostPass ..> StarsArtParityCamera : Setup 参数

    class ShadowMapNode {
        +ShadowMapNode(int size, int index)
        +Insert(CustomShadowMgr._ShadowParams quad) bool
        +Build(List~CustomShadowMgr._ShadowParams~ quads) ShadowMapNode$
    }

    class StarsUrpQualityAdapter {
        +SetSoftShadows(UniversalRenderPipelineAsset asset, bool enabled) void
    }
    class StarsUrpShadowTextureAdapter {
        +AllocateTemporary(int width, int height, int depthBits) RenderTexture
    }
    class StarsArtParityAssetBuilder {
        +Create() void
    }
    class AnimancerGraphAdapter {
        +Release(AnimancerComponent component) void
    }
    AnimancerGraphAdapter ..> AnimancerComponent : 参数类型
```

```mermaid
classDiagram
    class ClipEditor
    class BattleDebugClipEditor {
        +GetClipOptions(TimelineClip clip) ClipDrawOptions
    }
    ClipEditor <|-- BattleDebugClipEditor
```

- 上图中 `MonoBehaviour`、`ScriptableRendererFeature`、`ScriptableRenderPass`、`CustomShadowCasterPass`、`IDisposable`、`ClipEditor`、`AnimancerComponent` 等基类/外部类型定义不在本次证据内。
- 方法体已确认 `LegacyShadowPass` 是 `StarsCustomShadowRendererFeature` 内 `private sealed class`，基类 `CustomShadowCasterPass`；`CopyPass` 是同文件内嵌 `sealed class CopyPass : ScriptableRenderPass, IDisposable`；`StageClipEditorAdapter` 是公开抽象 `ClipEditor` 适配器并有六个显示颜色子类。旧声明图未展开这些新增类，实际字段/调用关系见 1.2b。
- `StarsArtParityCamera.cs` 仍只有声明摘录（`StarsArtParityCamera : MonoBehaviour`、`FilmA`、`FilmB`），其他被 Session/Pass 引用的 marker 字段（`Enable*`、`Profile`、`LegacyBloom`、`Bloom*` 等）定义位置在本次快照中未提供。
- 静态类型的方法均为 `static`；`ShadowMapNode` 仅来自早期声明（`Rendering/LegacyCustomShadowManagerAndPass.cs:15,59,83,281`），方法体未提供；`StarsArtParityAssetBuilder` 仅见 `Rendering/Editor/StarsArtParityAssetBuilder.cs:19` 的 `Create()` 声明，方法体未提供。
- Mermaid 未实际渲染预览，仅静态编写。

### 1.2b 方法体证实的实际类关系与字段

渲染适配主关系（`StarsArtParitySession` 持有相机 marker/Volume/profile 所有权；Feature 持有各 Pass 并按其开关编排）：

```mermaid
classDiagram
    class StarsArtParitySession {
        -StarsArtParitySession active$
        -RenderPipelineAsset previousPipeline
        -Camera camera
        -UniversalAdditionalCameraData cameraData
        -StarsArtParityCamera marker
        -bool createdMarker
        -GameObject volumeObject
        -Volume volume
        -VolumeProfile ownedProfile
        -bool disposed
        +StarsArtParityCamera Settings
        +StarsArtParitySession(Camera target, UniversalRenderPipelineAsset isolatedPipeline)
        +ApplyProfile(VolumeProfile originalProfile, string mapId) void
        +Dispose() void
    }
    class StarsArtParityCamera
    class Volume
    class VolumeProfile
    class Camera
    class QualitySettings

    StarsArtParitySession ..> StarsArtParityCamera : GetComponent/AddComponent；Settings
    StarsArtParitySession *-- Volume : 子物体上的全局 Volume
    StarsArtParitySession ..> VolumeProfile : 克隆并持有 ownedProfile
    StarsArtParitySession ..> Camera : 临时修改并恢复
    StarsArtParitySession ..> QualitySettings : 保存/恢复 renderPipeline
```

```mermaid
classDiagram
    class StarsArtParityRendererFeature {
        -Shader fogShader
        -Shader compositeShader
        -Shader bloomShader
        -CopyPass copy
        -TagPass outline
        -TagPass distortion
        -TagPass after
        -FogPass fog
        -StarsLegacyPostPass legacy
        -TerrainProducerPass terrain
        +Create() void
        +AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) void
        #Dispose(bool disposing) void
    }
    class CopyPass {
        -RTHandle copy
        +CopyPass()
        +OnCameraSetup(CommandBuffer cmd, ref RenderingData data) void
        +Execute(ScriptableRenderContext context, ref RenderingData data) void
        +OnCameraCleanup(CommandBuffer cmd) void
        +Dispose() void
    }
    class TagPass {
        -ShaderTagId tag
        -FilteringSettings filtering
        -bool transparent
        +TagPass(string name, RenderPassEvent when, RenderQueueRange queue, int layers)
        +Execute(ScriptableRenderContext context, ref RenderingData data) void
    }
    class FogPass
    class TerrainProducerPass
    class StarsLegacyPostPass {
        -RTHandle result
        -RTHandle[] down
        -RTHandle[] up
        -Material bloomMat
        -Material composite
        -StarsArtParityCamera marker
        -int count
        -bool bloomEnabled
        -bool filmEnabled
        +Setup(StarsArtParityCamera value) bool
        +OnCameraSetup(CommandBuffer cmd, ref RenderingData data) void
        +Execute(ScriptableRenderContext context, ref RenderingData data) void
        +OnCameraCleanup(CommandBuffer cmd) void
        +Dispose() void
    }
    class StarsArtParityCamera

    StarsArtParityRendererFeature *-- CopyPass : copy
    StarsArtParityRendererFeature *-- TagPass : outline/distortion/after
    StarsArtParityRendererFeature *-- FogPass : fog
    StarsArtParityRendererFeature *-- StarsLegacyPostPass : legacy
    StarsArtParityRendererFeature *-- TerrainProducerPass : terrain
    StarsArtParityRendererFeature ..> StarsArtParityCamera : Game 相机 + 活跃 marker 过滤/传参
    StarsLegacyPostPass --> StarsArtParityCamera : 读取开关与参数
```

- `StarsArtParitySession.cs:10–149` 确认字段与所有权：`active` 为唯一活动会话；`previousPipeline`/相机字段用于恢复；`marker` 可复用已有组件或由本会话创建；`volumeObject`/`volume` 为会话创建的子物体全局 Volume；`ownedProfile` 为 `volume.profile` 克隆及其组件所有者；`LegacyBloom`/`LegacyVignette` 副本赋给 `marker.LegacyBloom`/`marker.LegacyVignette`（`:93–108`），并在 `DestroyOwnedProfile` 中通过 marker 销毁（`:115–117`）。
- `StarsArtParityRendererFeature.cs:10–53` 确认字段与创建/释放：三个 `[SerializeField] Shader`；`Create` 实例化 `copy`、三个 `TagPass`（`outline`/`distortion`/`after`）、`fog`、`legacy`、`terrain`；`Dispose(bool)` 仅对 `copy`、`fog`、`legacy`、`terrain` 调用 `Dispose`。
- `CopyPass` 在 `StarsArtParityRendererFeature.cs:55–87`：持有 `RTHandle copy`，实现 `IDisposable`，`Dispose` 释放 RTHandle。`TagPass` 在 `:89–106`：持有 tag/filtering/transparent，仅绘制，未实现 `IDisposable`。
- `FogPass` 与 `TerrainProducerPass` 仅在 `StarsArtParityRendererFeature.cs:17,19,27,29,38,46,52` 出现创建/条件入队/Setup/Dispose；`FogPass` 定义未包含在快照摘录中，`TerrainProducerPass` 仅到 `:108–113` 的类声明与字段注释，其方法体未提供。`StarsLegacyPostPass.cs:10–124` 确认其 marker 引用、RTHandle 数组与材质所有权。

自定义阴影与静态适配实际关系：

```mermaid
classDiagram
    class StarsCustomShadowRendererFeature {
        -LegacyShadowPass _pass
        +Create() void
        +AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) void
        #Dispose(bool disposing) void
    }
    class LegacyShadowPass {
        +LegacyShadowPass()
        +Execute(ScriptableRenderContext context, ref RenderingData renderingData) void
    }
    class CustomShadowCasterPass
    StarsCustomShadowRendererFeature *-- LegacyShadowPass : _pass
    CustomShadowCasterPass <|-- LegacyShadowPass
```

- `StarsCustomShadowRendererFeature.cs:10–29` 持有 `_pass`，`Create` 新建 `LegacyShadowPass`，`AddRenderPasses` 只要 `_pass != null` 就 `EnqueuePass`（没有 ArtParity 的 marker 过滤），`Dispose` 调用 `_pass.OnPassDestroy()` 后置空；`LegacyShadowPass` 位于 `:32–41`，构造基类为 `RenderPassEvent.BeforeRenderingShadows`，`Execute` 仅在 `Setup(context, ref renderingData)` 返回真时调用 `base.Execute`。`OnPassDestroy`/`Setup` 的定义不在摘录内。
- `AnimancerGraphAdapter.cs:4–11`：`Stars.Compatibility.Animation` 静态类调用 `AnimancerComponent.IsPlayableInitialized` 后 `component.Playable.DestroyGraph()`。
- `StarsUrpShadowTextureAdapter.cs:7–16`：位于 `UnityEngine.Rendering.Universal.Internal` 的 `internal static` 类，`AllocateTemporary` 返回 `ShadowUtils.GetTemporaryShadowTexture(width, height, depthBits)`（屏蔽 CS0618 警告），注释要求保持旧管理器的 `RenderTexture.ReleaseTemporary` 配对。
- `StarsUrpQualityAdapter.cs:6–14`：通过反射缓存 `UniversalRenderPipelineAsset.supportsSoftShadows` 的非公开 setter（`GetSetMethod(true)`），`SetSoftShadows` 检查空后 `Setter.Invoke(asset, new object[] { enabled })`。

Timeline 编辑器实际类关系（`Stars.Timeline.Compatibility`，均为 `ClipEditor` 派生，`GetClipOptions` 返回 `ClipDrawOptions`）：

```mermaid
classDiagram
    class ClipEditor
    class BattleDebugClipEditor {
        +GetClipOptions(TimelineClip clip) ClipDrawOptions
    }
    class StageClipEditorAdapter {
        #Color Color
        +GetClipOptions(TimelineClip clip) ClipDrawOptions
    }
    class NormalStageClipEditor
    class TriggerStageClipEditor
    class AddBuffStageClipEditor
    class BuffEndStageClipEditor
    class BulletStageClipEditor
    class PassiveEndStageClipEditor
    ClipEditor <|-- BattleDebugClipEditor
    ClipEditor <|-- StageClipEditorAdapter
    StageClipEditorAdapter <|-- NormalStageClipEditor
    StageClipEditorAdapter <|-- TriggerStageClipEditor
    StageClipEditorAdapter <|-- AddBuffStageClipEditor
    StageClipEditorAdapter <|-- BuffEndStageClipEditor
    StageClipEditorAdapter <|-- BulletStageClipEditor
    StageClipEditorAdapter <|-- PassiveEndStageClipEditor
```

- `Timeline/Editor/BattleDebugClipEditor.cs:7–17`：`[CustomTimelineEditor(typeof(BattleDebugAsset))]`，当 `clip.asset is BattleDebugAsset asset` 时把 `asset.CustomCorlor` 写入 `options.highlightColor`（保留源码拼写 `CustomCorlor`）。
- `Timeline/Editor/StageClipEditorAdapter.cs:8–23`：抽象属性 `protected abstract Color Color { get; }`；六个子类分别标注 `[CustomTimelineEditor(...)]`：`ClipStageAsset` 蓝色、`TriggerStageAsset` 绿色、`AddBuffStageAsset` 青色、`BuffEndStageAsset` 红色、`BulletStageAsset` 黄色、`PassiveEndStageAsset` 白色。编辑器程序集归属与平台约束仍见 1.1 缺口。

### 1.3 关键运行时流程（mermaid 与实际调用链）

**会话生命周期**（调用点本身不在本次源码摘录内；历史方案称在远征 Start 创建、异常/OnDestroy/退出 Dispose）：

```mermaid
flowchart TD
    A["调用方 new StarsArtParitySession(target, isolatedPipeline)"] --> B{"target 或 isolatedPipeline 空?"}
    B -- 是 --> B1["ArgumentNullException"]
    B -- 否 --> C{"active != null?"}
    C -- 是 --> C1["InvalidOperationException<br/>A Stars parity session is already active."]
    C -- 否 --> D["保存 QualitySettings.renderPipeline<br/>相机 depth/color/post/AA/AAQuality/MSAA/HDR"]
    D --> E["查找或 AddComponent StarsArtParityCamera<br/>记录 createdMarker<br/>创建子物体全局 Volume priority=1000 weight=1"]
    E --> F["try: 设置隔离 renderPipeline 与相机参数<br/>active = this"]
    F -- 异常 --> F1["Dispose() 后重新抛出"]
    F -- 成功 --> G["会话就绪"]
    G --> H["ApplyProfile(originalProfile, mapId)"]
    H --> I{"disposed?"}
    I -- 是 --> I1["ObjectDisposedException"]
    I -- 否 --> J["DestroyOwnedProfile()"]
    J --> K{"originalProfile 为空?"}
    K -- 是 --> K1["volume.sharedProfile = null 并返回"]
    K -- 否 --> L["volume.sharedProfile = originalProfile<br/>ownedProfile = volume.profile 克隆<br/>marker.Profile = ownedProfile"]
    L --> M["按 mapId 设置 marker 参数<br/>tonemap mode==3 -> None<br/>EnableGenshin/EnableLegacyBloom 处理副本与 stock 抑制"]
    G --> N["Dispose()"]
    M --> N
    N --> O{"disposed?"}
    O -- 是 --> O1["直接返回（幂等）"]
    O -- 否 --> P["disposed = true; DestroyOwnedProfile()<br/>销毁 volumeObject<br/>if (camera == null): 跳过相机恢复与 marker 销毁<br/>else: 恢复相机字段；仅销毁 createdMarker 标记<br/>恢复 QualitySettings.renderPipeline；清理 active"]
```

- `StarsArtParitySession.cs:28–64`：构造前用 `active` 禁止并发/重入；`previous*` 字段保存初始状态；在 try 内设置 `QualitySettings.renderPipeline = isolatedPipeline`、`requiresDepthOption/ColorOption = On`、`renderPostProcessing = true`、`antialiasing = FastApproximateAntialiasing`、`antialiasingQuality = High`、`allowMSAA = false`、`allowHDR = true`，失败路径 `catch { Dispose(); throw; }`。
- `StarsArtParitySession.cs:69–111`：`ApplyProfile` 先 `DestroyOwnedProfile`，空 profile 清空后直接返回；否则克隆 `volume.profile` 到 `ownedProfile` 并赋给 marker。`BloomSkipIterations = mapId == "Map_XinSC" ? 2 : 1`、`BloomSaturationIntensity = mapId == "Map_FB_ZUD" ? 0f : .6f`、阈值 `.45`、`BloomFast = false`、固定 `FilmA/FilmB` 写入 marker；`tonemap.mode == 3` 强制 `TonemappingMode.None`；`EnableGenshin` 为真时，若 `TryGet(out Vignette)` 成功则克隆 `Vignette` 并将 stock intensity 置 0，若 `TryGet(out ColorAdjustments)` 成功则计算 `LegacyExposure = 2^postExposure` 并将 stock postExposure 置 0（缺少对应组件时跳过该操作）；有 `Bloom` 时克隆 `LegacyBloom`，`EnableLegacyBloom` 时把 stock Bloom intensity 置 0 防重复。
- `StarsArtParitySession.cs:113–149`：`DestroyOwnedProfile` 销毁克隆的 `LegacyBloom`/`LegacyVignette`、ownedProfile 各组件与 profile，清空 marker 引用并把 `LegacyExposure` 恢复为 1f、`Profile` 置空，最后 `volume.profile = null`。`Dispose` 幂等，销毁会话创建的 volume 子物体；若 `camera` 存在才恢复相机字段并仅在 `createdMarker` 为真时销毁 marker；无论 camera 是否存在都恢复 `QualitySettings.renderPipeline` 并在 `active == this` 时清空。注释声明不改全局资产文件或 QualitySettings 质量级别索引（`:8–9`）。

**按相机渲染与 pass 清理**（`StarsArtParityRendererFeature.cs:21–87`）：

```mermaid
flowchart TD
    A["RendererFeature.Create()"] --> B["new CopyPass<br/>new TagPass OutLine/Distortion/AfterPostProcess<br/>new FogPass(fogShader 或 Shader.Find 回退)<br/>new StarsLegacyPostPass(bloomShader, compositeShader)<br/>new TerrainProducerPass"]
    C["AddRenderPasses(renderer, ref data)"] --> D{"camera 存在 且 CameraType.Game<br/>且 TryGetComponent StarsArtParityCamera<br/>且 marker.isActiveAndEnabled?"}
    D -- 否 --> E["直接 return，不入队任何 Pass"]
    D -- 是 --> F["EnableFullResolutionTerrainProducer -> Enqueue terrain"]
    D -- 是 --> G["EnableOutline -> Enqueue outline"]
    D -- 是 --> H["EnableScreenColor -> Enqueue copy, distortion, after"]
    D -- 是 --> I["EnableFog 且 fog.Setup(marker) -> Enqueue fog"]
    D -- 是 --> J["legacy.Setup(marker) -> Enqueue legacy"]
    K["RendererFeature.Dispose(bool)"] --> L["copy?.Dispose(); fog?.Dispose();<br/>legacy?.Dispose(); terrain?.Dispose()"]
```

- `AddRenderPasses` 在 `StarsArtParityRendererFeature.cs:32–48` 先做相机存在、`CameraType.Game`、`StarsArtParityCamera` 存在且 enabled 的过滤，再按 marker 开关条件 `renderer.EnqueuePass(...)`；`FogPass` 与 `StarsLegacyPostPass` 还需各自 `Setup(marker)` 返回真。
- `CopyPass`（`:55–87`）：构造设 `AfterRenderingTransparents` 并 `ConfigureInput(Color)`；`OnCameraSetup` 将相机目标描述尺寸各减半（最小 1）、MSAA 1、`depthBufferBits = 0`，`ReAllocateIfNeeded` 到 `_StarsParityAfterTransparent`（Bilinear/Clamp）；`Execute` 用 CommandBuffer 将 `cameraColorTargetHandle` blit 到 `copy` 并设置全局 `_CameraOpaqueAndTransparentTexture`；`OnCameraCleanup` 将该全局恢复为 `Texture2D.blackTexture`；`Dispose` 释放 `copy` RTHandle。
- `TagPass`（`:89–106`）：按构造传入的 tag/`RenderPassEvent`/队列与 layer 建立 `FilteringSettings`，`Execute` 用 `CreateDrawingSettings` 和 `DrawRenderers` 绘制对应 tag。
- `StarsLegacyPostPass`（`StarsLegacyPostPass.cs:19–123`）：构造在 Shader 为空时用 `Shader.Find("Hidden/Stars/ArtParity/Bloom")` 与 `Hidden/Stars/ArtParity/Composite` 回退，找到才 `CoreUtils.CreateEngineMaterial`，设 `renderPassEvent = BeforeRenderingPostProcessing + 1` 与 Color 输入；`Setup` 决定 `bloomEnabled`（`EnableLegacyBloom`、`LegacyBloom` 存在且 active、intensity>0、`bloomMat` 存在、`passCount >= 6`）和 `filmEnabled = EnableGenshin`，返回 `composite && (bloomEnabled || filmEnabled)`；`OnCameraSetup` 分配全分辨率 `_StarsParityComposite` 结果并计算/分配 Bloom 降采样与升采样 RTHandle 链；`Execute` 将 Bloom 级联与 composite（bloom/vignette/exposure/film 参数）应用到相机颜色后写回来源；`OnCameraCleanup` 将 `_StarsLegacyBloomTexture`、`_SourceTexLowMip` 恢复黑贴图；`Dispose` 释放 result/down/up RTHandle 并销毁两个材质。注释标注该 pass 为 A/B 前显式 opt-in 的适配六 pass Bloom 与 Genshin 曲线。
- `StarsCustomShadowRendererFeature.cs:12–41`：`Create` 新建 `LegacyShadowPass`；`AddRenderPasses` 无条件入队当前 pass；`LegacyShadowPass` 以 `BeforeRenderingShadows` 构造，`Execute` 在 `Setup(...)` 为真时调用 `base.Execute`；`Dispose` 在 `disposing && _pass != null` 时调用 `_pass.OnPassDestroy()` 并置空。其旧管理器资源/深度纹理释放配对见 2。

## 2. 接口契约（输入/输出/生命周期/失败）

| 类型/API | 输入 → 输出 | 生命周期与副作用 | 失败/边界 |
| --- | --- | --- | --- |
| `StarsArtParitySession(Camera target, UniversalRenderPipelineAsset isolatedPipeline)`（`StarsArtParitySession.cs:28–64`） | 目标相机 + 隔离 URP 资产 → 会话实例；`Settings` 暴露 `StarsArtParityCamera` | 保存/恢复 `QualitySettings.renderPipeline`、相机 depth/color/post/AA/AAQuality/MSAA/HDR；查找或添加 marker；创建全局子 Volume；加入静态 `active` | target/pipeline 空抛 `ArgumentNullException`；已有活动会话抛 `InvalidOperationException`；try 中任何异常执行 `Dispose()` 后重抛 |
| `ApplyProfile(VolumeProfile originalProfile, string mapId)`（`:69–111`） | 原始 profile + 地图 ID → void；写入 marker 参数并克隆 profile | 先释放旧 ownedProfile；共享 profile 不写回，`volume.profile` 克隆为 `ownedProfile`；mapId 为 `Map_XinSC`/`Map_FB_ZUD` 时应用硬编码参数；读取 `EnableGenshin`/`EnableLegacyBloom` 决定参数与副本处理，不修改 `Enable*` 开关本身；销毁时清理副本 | disposed 后抛 `ObjectDisposedException`；`originalProfile` 为空则清理后返回，`volume.sharedProfile = null`；未验证对其他地图/其他 Volume 组件的通用性 |
| `Dispose()`（`:128–147`） | 无 → void | 幂等；销毁 ownedProfile/组件、会话子 Volume；若 `camera` 存在则恢复相机字段，且仅在 `createdMarker` 时销毁自建 marker（复用 marker 保留）；无论 camera 是否存在都恢复 `renderPipeline` 并清理 `active` | `disposed` 时直接返回；不修改全局资产文件/质量索引（代码注释） |
| `StarsArtParityRendererFeature.Create()` / `AddRenderPasses` / `Dispose`（`StarsArtParityRendererFeature.cs:21–53`） | 序列化 Shader + renderer/data → 创建 pass；按 Game 相机与活跃 marker 开关条件入队；Dispose 调用四个可空 pass 的 Dispose | `Create` 每次构造新 pass；`AddRenderPasses` 仅在相机过滤通过后按 `EnableFullResolutionTerrainProducer`、`EnableOutline`、`EnableScreenColor`、`EnableFog && fog.Setup`、`legacy.Setup` 入队；Dispose 调 `copy/fog/legacy/terrain` 的 `?.Dispose()`；`FogPass`/`TerrainProducerPass` 内部实际释放什么资源未核实 | 无 camera 或相机非 Game、无 marker/未启用直接 return，不入队；Fog/Legacy 的 Setup 返回 false 时不入队；`FogPass` 与 `TerrainProducerPass` 完整体未提供，不能推断其全部契约 |
| `StarsLegacyPostPass(Shader bloom, Shader compositeShader)` / `Setup` / 生命周期（`StarsLegacyPostPass.cs:19–123`） | 两个 Shader（可为空→`Shader.Find` 回退）+ marker → `Setup` 返回是否可入队；各相机阶段分配/执行/清理 | 创建可选材质；Setup 记录 marker 与 bloom/film 启用状态；OnCameraSetup 分配结果和 Bloom 链；Execute blit+写 composite；OnCameraCleanup 清全局；Dispose 释放全部 RTHandle/材质 | Shader 缺失时材质为空；仅 `composite && (bloomEnabled || filmEnabled)` 为真才入队；Bloom 需 `EnableLegacyBloom`、LegacyBloom active 且 intensity>0、材质存在且 `passCount >= 6`；内部 `_USE_RGBM` 固定 false（注释称 RGBM fallback 未认证） |
| `CopyPass` / `TagPass`（`StarsArtParityRendererFeature.cs:55–106`） | CopyPass 复制相机颜色到半尺寸 RTHandle 并设全局；TagPass 按 tag/filter 绘制 | CopyPass 在 Execute 后清理全局为黑贴图，Dispose 释放 RTHandle；TagPass 无状态资源释放项 | CopyPass 半尺寸最小 1、MSAA 1、depth 0；TagPass 仅绘制，不拥有 RTHandle |
| `StarsCustomShadowRendererFeature` / `LegacyShadowPass`（`StarsCustomShadowRendererFeature.cs:12–41`） | 创建并持有 `_pass`，入队旧阴影 pass；pass 在 `Setup` 为真时执行基类 | `Dispose` 调用 `OnPassDestroy` 后清引用；`LegacyShadowPass` 使用 `RenderPassEvent.BeforeRenderingShadows` | `AddRenderPasses` 没有 marker/相机过滤（与 ArtParity Feature 不同）；`OnPassDestroy`/`Setup`/基类执行细节不在摘录；历史报告称新 ArtParity 不启用该旧自定义阴影，缺 ESM 编码器时以标准深度回退，不能虚构 ESM |
| `StarsUrpShadowTextureAdapter.AllocateTemporary(width, height, depthBits)`（`StarsUrpShadowTextureAdapter.cs:9–16`） | 尺寸与深度位 → 临时阴影 `RenderTexture`（`ShadowUtils.GetTemporaryShadowTexture`） | 注释约定由旧管理器用 `RenderTexture.ReleaseTemporary` 配对释放，直到有意迁移到 RTHandle 所有权 | 使用已标过时 API 并屏蔽 CS0618；调用方释放位置不在本次源码中；不得在未获取完整管理器前改变配对方式 |
| `StarsUrpQualityAdapter.SetSoftShadows(asset, enabled)`（`StarsUrpQualityAdapter.cs:8–13`） | URP Asset + bool → void | 静态缓存 `supportsSoftShadows` 的 `GetSetMethod(true)` 结果并反射调用 | `Setter == null` 抛 `NotSupportedException("Installed URP has no soft shadow setter.")`；反射调用的其他异常由 `Invoke` 传播，源码未额外处理 |
| `AnimancerGraphAdapter.Release(AnimancerComponent component)`（`AnimancerGraphAdapter.cs:6–10`） | Animancer 组件（可空）→ void | 仅当组件非空且 `IsPlayableInitialized` 为真时调用 `component.Playable.DestroyGraph()` | 空组件或未初始化时无操作（no-op）；无返回值 |
| Timeline `BattleDebugClipEditor` / `StageClipEditorAdapter`（`Timeline/Editor/*.cs`） | TimelineClip → ClipDrawOptions（复制基类结果并覆盖 `highlightColor`） | 仅编辑器 `CustomTimelineEditor` 回调；BattleDebug 用资产 `CustomCorlor`，Stage 适配器用子类固定颜色 | 非目标资产类型（BattleDebug）保留基类颜色；`BattleDebugAsset`/`SkillEditor` 类型定义与程序集归属未提供 |

## 3. 扩展方式

仅在已核实的兼容边界内扩展；下列均以先核对完整源码/资产和 Unity 授权验收为前提：

- **新增/调整渲染 Pass**：按 `StarsArtParityRendererFeature` 现有模式，在 `Create` 中构造并持有 pass，在 `AddRenderPasses` 的相机/marker 过滤之后按 marker 开关条件 `EnqueuePass`，在 `Dispose` 中释放其拥有的 RTHandle/材质（`StarsArtParityRendererFeature.cs:21–53`）；pass 内按需实现 `OnCameraSetup`/`Execute`/`OnCameraCleanup` 并在清理阶段重置自定义全局纹理（参考 `CopyPass` `:64–86`、`StarsLegacyPostPass` `:112–123`）。
- **新增地图 Profile 适配**：当前 `ApplyProfile` 的 `Map_XinSC`/`Map_FB_ZUD` 参数、固定阈值/胶片参数是硬编码（`StarsArtParitySession.cs:77–90`）；历史方案只对三份原 profile 验证并明确不把常量当通用 Volume 动态属性（`Starfall-ArtParity-Integration.md:23`）。扩展需增加经核实的配置入口和用例，保留“共享 profile 不写回、克隆 ownedProfile、Dispose 清理副本”的契约。
- **接入新开关/组件**：marker 开关由 Feature 和 `ApplyProfile` 在运行时读取；历史方案要求开关调整在 `ApplyProfile` 前完成或重新 `ApplyProfile`（`Starfall-ArtParity-Integration.md:22`），因为 `EnableGenshin`/`EnableLegacyBloom` 在 ApplyProfile 时决定副本和 stock 抑制。新增 marker 字段需在 `StarsArtParityCamera` 完整体中核对并同步 Session/Feature/Pass，不改动全局 URP 资产。
- **新旧渲染兼容缺口**：旧 Bloom/film 路径是显式 opt-in 的独立 pass（`StarsLegacyPostPass.cs:8–9,28–35`），自定义阴影由独立 `StarsCustomShadowRendererFeature` 包装，默认不由 ArtParity Feature 启用（`Starfall-ArtParity-Integration.md:9,29`）；Fog 使用显式 Player Transform、移除旧 GameManager 业务依赖和 Desktop 独立源/目标（`:28`），但原 Shader 仍需实际编译/渲染验证。不要以“适配层已存在”推导像素等价或 ESM 已恢复。
- **阴影适配**：临时深度纹理必须保持 `AllocateTemporary` 与旧管理器 `RenderTexture.ReleaseTemporary` 配对（`StarsUrpShadowTextureAdapter.cs:11–15`）；如需迁到 RTHandle 所有权，应整体迁移调用方并验证释放。软阴影 setter 通过反射访问，缺失时显式 `NotSupportedException`；不要静默吞掉（`StarsUrpQualityAdapter.cs:8–13`）。
- **动画/Timeline 扩展**：Animancer 清理沿用 `Release` 的空安全和 `IsPlayableInitialized` 守卫（`AnimancerGraphAdapter.cs:8–9`）；Timeline 新阶段编辑器按 `StageClipEditorAdapter` 的 `CustomTimelineEditor` + `Color` 模式扩展（`StageClipEditorAdapter.cs:8–23`），并在核实 Timeline asmdef/Editor-only 归属后再接入。
- **资产创建**：历史方案记载调用 `StarsArtParityAssetBuilder.Create` 或菜单 `Starfall/Create isolated Stars parity renderer` 生成隔离 Pipeline/Renderer 资产并克隆 HighFidelity（`Starfall-ArtParity-Integration.md:17`），但本次快照无 `Create` 方法体、资产路径/GUID 或现有文件证据；不能据此直接操作现有资产或宣称资产已存在。涉及 `Assets/StarsCompatibility` 之外的修改须另行确认。

## 4. 环境、历史证据与限制（非本次新运行）

### 4.1 Phase5 快照与本页证据范围

- Windows P3D Phase5 stable snapshot 2027-01-01 仅提供选定方法体和历史报告（`coverage-v2/phase5-compat-source.txt`）；不是完整仓库源码，也不是 Unity 运行记录。实际提供完整方法体的文件：`StarsArtParitySession.cs`、`StarsLegacyPostPass.cs`、`StarsCustomShadowRendererFeature.cs`、`StarsUrpQualityAdapter.cs`、`StarsUrpShadowTextureAdapter.cs`、`AnimancerGraphAdapter.cs`、`BattleDebugClipEditor.cs`、`StageClipEditorAdapter.cs`；部分提供：`StarsArtParityRendererFeature.cs:1–113`、`Docs/Starfall/phase5-evidence.md:1–10`。完整报告：`Docs/StarsMigration/final-validation-summary.md:1–10`、`Docs/StarsMigration/Starfall-ArtParity-Integration.md:1–34`。
- 本页只做了静态阅读与文档更正；未编译、未运行 Unity、未验证任何 Shader/资产/GUID、未做视觉 A/B、未联网、未改其他文件。早期声明摘录仅用于 asmdef 和未提供方法体的类型声明，不作为行为证据。

### 4.2 历史报告记录（Windows Editor，未在本会话复跑）

`Docs/StarsMigration/final-validation-summary.md:3–10` 记载：

- 使用现有 Windows Editor 2022.3.42f1c1 与 Project3D URP manifest 14.0.12，未删除 Library、未安装/下载、未修改源 Stars、未发布 Git（`:3`）。
- 历史编译记录：`dependency-final-recompile.json` 成功、0 error/0 warning；后续编辑器配置修复与 PlayMode 后 `stars-final-console.json` 记 `compilationFailed=false`、`compiling=false`、`consoleErrors=0`、`consoleWarnings=14`，`stars-final-editor-status.json` 为 Editor ready；Console 未手动清空（`:4`）。
- 代表场景 `Map_FB_ZUD`（AoZ monster + Circle01 effect）：6052 GameObjects、4252 renderers、0 missing scripts、0 bad shaders、0 actual render errors；`stars-validation-render.png` 为实际 URP SingleCameraRequest；61 个空槽位是原作者禁用的 ParticleSystemRenderer（`empty-material-slot-origin.json` 核对原 YAML/hash），未替换材质（`:5`）。
- 短 Play Mode：`Application.isPlaying=True`、`FrameCount=30`、`Map_FB_ZUD` active、preview scene 已加载、Wwise 已初始化；本次 Play Console 0 error/13 warning；preview 为加载式且关闭不保存，无旧 `AppMain`/`GamePrepare`/`GameUpdate` 启动类（`:6`）。
- `SceneNameListConfig` 加载原源全部 20 项；Bloom 报告“all 5 passes real GPU draw”、`ShaderHasError=False`、`ActualDrawErrors=0`；Wwise Windows `Init.bnk` 存在且 `AkSoundEngine.IsInitialized=True`；可选 authoring project 缺失，保留 editor-only warning/TODO，未伪造 Wwise 工程（`:7`）。
- 历史报告明确限制（`:8`）：代表场景闭合中缺一个旧 Timeline asset GUID；阴影深度兼容对缺失的原 ESM 编码器改用标准 depth-only fallback；stock URP14 上不可用的旧自定义 Bloom/Tonemapping 额外参数仍标记，视觉等价未认证；保留 90 个实际 script GUID 引用及紧耦合旧业务模块，待专门适配器；架构与全局资产/变体审计另行处理；不声称验证所有资产/场景或完整 Stars 商业游戏。
- 证据文件名：`stars-validation-render.txt`、`stars-validation-render.png`、`empty-material-slot-origin.json`、`stars-play-measurement.txt`、`stars-play-console-during.json`、`stars-play-cleanup.json`、`bloom-five-passes-validation.txt`、`reopen-config-and-wwise-validation.txt`、`stars-final-editor-status.json`、`stars-final-console.json`（`:10`）。上述结果均为历史记录，本次未打开报告附件或复跑，不能转述为本会话验收。
- 注意历史报告写“Bloom all 5 passes”，而源码 `StarsLegacyPostPass.Setup` 要求 `bloomMat.passCount >= 6`（`StarsLegacyPostPass.cs:31–32`）；报告未说明该 5 pass 绘制是否对应 `StarsLegacyPostPass` 或六 pass 路径，不能据此声称 legacy Bloom 全路径已重测。

`Docs/StarsMigration/Starfall-ArtParity-Integration.md:1–34` 是标题为“待编译/视觉验收”的源码证据与独立适配方案，记录设计边界而非完成证明：

- 原 Stars 高配渲染差异、三地图 Profile 静态差异、Starfall/Camera 默认 URP 设置及源 `CustomShadowMgr` 缺 `ShadowDepthInclude.hlsl` 导致 ESM 无法完整恢复（`:3–11`）；原资源、新旧场景静态 GUID 一致不等于实际光照求值一致，`Map_XinSC` global Volume 来源未确认（`:7–8`）。
- 接线方案（`:16–24`）：生成隔离 Pipeline/Renderer 资产，不覆盖已有生成资产、不切工程级设置；仅在远征 Start 创建 `StarsArtParitySession`，异常/OnDestroy/退出负责 `Dispose`；地图加载完调用 `ApplyProfile`；P0 默认 `EnableFullResolutionTerrainProducer`、`EnableLegacyBloom`、`EnableGenshin` 为 false；开关在 `ApplyProfile` 前调整或重新 `ApplyProfile`；历史方案称其他相机在会话期也使用临时管线标准渲染器，这是 URP14 单活动管线限制，故不得在编辑器其他场景运行，退出必须恢复。
- 兼容风险（`:26–30`）：Genshin 曲线与原 Bloom 六 pass 为原代码适配，独立 pass 复用主要顺序后由 stock URP14 做剩余 LDR grading，但 DOF、FXAA、chromatic aberration、dirt、RGBM、XR 及 URP14 动态缩放/RTHandle 全序列未实现等价；禁止声称像素完全一致；P0 不启用自定义 Bloom/Genshin 是为先确认 stock Volume，不是原效果已恢复；Fog 去除旧 GameManager 业务依赖并显式传 Player Transform，旧 Shader 仍需实际编译/渲染验证且未认证 XR；原 custom shadow 不启用；地表全尺寸 producer 为显式实验开关，可能增加双绘制开销；如编译/Shader 报错须修独立兼容层，不能静默禁功能假装成功。
- A/B 验收要求（`:32–34`）：必须实际画面，使用同地图/相机姿态/FOV、1920×1080（或严格相同原始分辨率）、renderScale 1、同截图条件等；原工程不可运行/缺参考时不宣称原版等价；静态 art scene 画面不等于原游戏完整运行；不得用编译成功代替视觉验收。本次未执行任何 A/B 或视觉验收，历史方案也不替代验收结果。

`Docs/Starfall/phase5-evidence.md:5–10`（快照仅到第 10 行）记录本轮 Editor 验收与边界：

- 正式入口为 Unity 2022.3.42f1c1 + 现有 URP 14.0.12，通过 `EditorApplication.ExecuteMenuItem` 选择 `Starfall/Play Game`；`manual5.txt` 记录实例 4921708 在主城，`probing=false`、`tracking=false`、`timeScale=1`，读取 `Project3D.Starfall.v1`，初始 1846 生命、27 攻击；通过正常 `HUD.Command` 开关职业页、启动追踪到城门、交互查看委托，选择 3 暂不出发；正式档未补奖励。相机采用与滚轮/中键相同的 `AdjustExpeditionCamera` 输入方法，实测距离 10、12、3、14 并回到 10，方向 0°，初始俯角 43°，中键预设 41°，垂直 FOV 45°，近远裁面 0.3/1000；退出清理与管线恢复见 `manual5-cleardown.txt`（`:7`）。
- 这些检查覆盖真实菜单及下游界面/游戏/相机调用；没有模拟物理键鼠，也没有真人在正式存档手动走完 15–30 分钟路线（`:9`）。完整路线与逐招回归均为同一 Editor 内隔离档、静音、原时间流速的脚本操作（`:9`）。
- **历史范围限制**：快照仅提供本页前 10 行，未提供全部技能或最终完整路线复测的记录；不能据此声称全部技能均已验证，也不能声称最终版本完整路线已复测。其余逐帧/覆盖/技能等正文未包含在本次证据中。

### 4.3 Starfall 本地单机与外部范围的区分

- 证据所见 Starfall 在 **本地单机** 口径下运行：本地档键 `Project3D.Starfall.v1`、Editor 内隔离存档、静音与原时间流速脚本路线（`phase5-evidence.md:7,9`）；正式入口记录覆盖主城到城门/委托的菜单与相机调用。
- 这不等于 **原 Stars 服务器/服务端逻辑** 的验证，也不等于 **未来网络/多人框架**（AGENTS 中未来网络方向仍为 TODO，本模块与快照均无网络实现或验证证据）。“原 Stars 商业画面”仅是历史 A/B 方案的参考对象，不是本地 Starfall 已接入服务器或已复刻完整服务端的证明。
- 本地单机路线也不是全部技能或最终完整路线复测的证据：`phase5-evidence.md:1–10` 只记录脚本路线/逐招回归的边界，未提供最终全量复测结果。

### 4.4 兼容层区别（会话恢复 / marker / passes / legacy）

- **会话恢复（已由源码方法体证实）**：`StarsArtParitySession` 保存 `QualitySettings.renderPipeline` 与相机 depth/color/post/AA/AAQuality/MSAA/HDR；`Dispose` 恢复相机字段与自建 marker 销毁仅在 `camera` 仍存在时执行，目标相机已销毁时跳过这些步骤，但仍恢复 `renderPipeline` 并清理 `active`；仅一个活动会话，复用的既有 marker 不销毁；profile 与 `LegacyBloom`/`LegacyVignette` 副本随会话销毁（`StarsArtParitySession.cs:8–9,28–149`）。历史方案要求仅在远征会话使用、退出/异常必须 Dispose，其他场景不要运行（`Starfall-ArtParity-Integration.md:19–22,29`）。
- **渲染器 marker 与 passes（已由源码方法体证实）**：`StarsArtParityRendererFeature` 只对 `CameraType.Game` 且带活跃 `StarsArtParityCamera` 的相机入队；marker 开关分别控制 `terrain`、`outline`、`copy+distortion+after`、`fog`、`legacy` 五组；`CopyPass` 半分辨率颜色拷贝并设置/清理 `_CameraOpaqueAndTransparentTexture`，`TagPass` 按 tag 绘制，`StarsLegacyPostPass` 按 Setup 条件启用 Bloom/film 并在 cleanup 清全局（`StarsArtParityRendererFeature.cs:21–123`；`StarsLegacyPostPass.cs:19–123`）。`FogPass`/`TerrainProducerPass` 完整实现未提供，不能把它们的行为当作已核实。
- **遗留限制（源码注释 + 历史报告）**：旧自定义阴影由独立 feature 包装且新 ArtParity 不启用；缺失 ESM 时历史报告使用标准 depth-only 回退，不是恢复 ESM；`StarsLegacyPostPass` 为 A/B 前 opt-in、RGBM fallback 未认证、Bloom 需 `passCount>=6`；DOF/FXAA/chromatic aberration/dirt/RGBM/XR 等原完整序列未等价；stock URP14 不支持原自定义 Bloom/Tonemapping 额外字段；历史报告保留的旧 Timeline GUID、90 个 script GUID 与紧耦合业务模块仍属已知限制；地表全尺寸 producer 为实验性开关。
- **历史报告地位**：4.2 所述编译、Map_FB_ZUD 检查、短 Play Mode、Bloom GPU draw、Wwise 与 phase5 入口路线均为 Windows Editor/历史快照记录（部分仅到 phase5 前 10 行），不是本次新运行，也不是完整全局资产/场景/全技能/最终路线验证。

## 5. 已知限制、未验证项与下一步

**仍缺的完整源码与运行时（缺口，均未验证）**：

1. `Assets/StarsCompatibility` 全量源码未提供：缺 `StarsArtParityCamera.cs` 完整体及 marker 字段定义、`FogPass` 完整体、`TerrainProducerPass` 方法体余下部分、`StarsArtParityAssetBuilder.Create` 方法体、`LegacyCustomShadowManagerAndPass.cs` 其余实现（含 `CustomShadowMgr` 及临时阴影纹理释放调用点）、Shader 文件内容与全部资产/场景/Prefab/GUID。
2. Animation/Timeline 的 asmdef、平台限制、Animancer 包来源和编译归属未知；Timeline 相关资产（如 `BattleDebugAsset`、`SkillEditor` 的 `ClipStage*Asset` 等）定义位置未提供；这些目录是否 Editor-only 只能由 API/目录现象推测，不能当作已证实部署契约。
3. Starfall 对 `StarsArtParitySession`/Feature/AssetBuilder 的实际调用点、场景与 URP 资产挂载、隔离 Pipeline/Renderer 是否生成及当前是否仍匹配 Phase5 证据均未在当前快照中提供；会话/Pass 的调用链前端只按历史方案描述，不能证明与当前 Windows 工程一致。
4. Unity 运行时未验证：未重新编译、未运行 EditMode/PlayMode/Player、未打开场景/检查 GUID/Shader 编译、未执行视觉 A/B 或性能测量；历史报告附件未复读；Bloom 报告 5 passes 与 legacy pass 要求的 6 passes 关系未核对；无自动化测试文件/命令。
5. 历史范围缺口仍成立：旧 Timeline GUID 缺失、ESM 回退与自定义阴影未恢复、legacy Bloom/Tonemapping 视觉等价未认证、DOF/FXAA/chromatic/dirt/RGBM/XR/动态缩放与 RTHandle 全序列不等价、可选 Wwise authoring 缺失/TODO、90 个 script GUID/旧业务耦合、全地图/资产/变体审计未完成、全部技能与最终完整路线未验证（现有证据仅到 `phase5-evidence.md` 前 10 行，未提供最终全量复测结果）；Starfall 本地单机不等于原 Stars 服务端或未来网络框架。

**下一步最小核查清单（在 Windows 侧、获得授权后）**：

1. 核对当前 Windows 工作区/HEAD 与 Phase5 stable snapshot 差异，补齐上述缺失方法体、asmdef、marker 字段、`FogPass`/`TerrainProducerPass`/AssetBuilder 与自定义阴影管理器源码。
2. 查清 Starfall 实际调用和资源接线：`StarsArtParitySession` 创建/Dispose、`ApplyProfile` 调用时机、Feature 挂载的 renderer/URP 资产、Shader 路径/GUID、`StarsLegacyBloom/Composite.shader` 与 `StarsArtParityAssetBuilder.Create` 产物及所有权；确认 session 退出恢复与异常清理路径。
3. 在 Unity 中经授权复跑完整编译、相关 EditMode/PlayMode/Player 与真实入口 `Starfall/Play Game`，单独验证 legacy Bloom/film、Fog、TerrainProducer、自定义阴影包装与软/临时纹理适配；按历史 A/B 条件补齐视觉证据，明确未恢复模块与不确定性。
4. 基于完整源码与运行结果补全逐项测试证据（尤其全部技能、最终完整路线、错误路径与资源释放），在此之前维持 `legacy`、能力边界和缺口标注，不宣称完整验证通过。Windows 快照持续变化，接手时先核对最新状态。

## 维护检查

- [x] Phase5 快照选定方法体、历史报告与早期声明/asmdef 按证据核对；未编造类型、路径、行号或运行结果。
- [x] 仅修改本页；未改 `MODULES.json`、索引或其他文件。
- [x] 区分历史报告与本次静态检查、Starfall 本地单机与外部范围、会话恢复/marker/passes/legacy 限制；未声称完整验证或验收通过。
- [ ] 完整源码、资产/GUID、Unity 运行时与 Mermaid 渲染预览待后续核实后补齐。
