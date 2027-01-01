# Project3D 模块导航

> 人类入口；CI/工具以 [MODULES.json](MODULES.json) 为路径与契约唯一事实来源。规则见 [AGENTS.md](../../AGENTS.md)、[模块交付规范](MODULE_DELIVERY.md) 和 [模块文档模板](MODULE_TEMPLATE.md)。本文只做项目导航，不重复改写各模块现有文档。

## 2027-01-01 第二轮：模块完整性及接手入口

本轮逐模块复用原有文档，缺项新增导航和真实源码设计补页；每个新增模块页由独立免费作者、独立免费复审者审核，发现事实偏差返回修正。下表覆盖状态优先于后文初版路径导航中的历史缺口描述。**未更改任何模块的 pilot/legacy CI 状态**。

| 模块 | 新接手入口 | 职责/导航 | UML | 关键流程 | 契约 | 扩展 | 测试证据与缺口 | 静态复审 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `game-bootstrap` | [Bootstrap](Modules/Bootstrap.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 共享启动/FX 探针；无专属测试 | PASS |
| `game-arttools` | [ArtTools](Modules/ArtTools.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；保留历史迁移验收 | PASS |
| `game-settings` | [Settings](Modules/Settings.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 配置/启动测试，未复跑 | PASS |
| `game-animation` | [Animation](Modules/Animation.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；旧验收记录 | PASS |
| `game-aoi` | [AOI](Modules/AOI.md) | 已核 | 已核 | 已核 | 已核 | 已核 | C2/AOI 实际测试，未复跑 | PASS |
| `game-audio` | [Audio](Modules/Audio.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；旧契约样例无项目文件 | PASS |
| `game-bullets` | [Bullets](Modules/Bullets.md) | 已核 | 已核 | 已核 | 已核 | 已核 | S10 销毁测试，未复跑 | PASS |
| `game-camera` | [Camera](Modules/Camera.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；原需求与实装区分 | PASS |
| `game-entities` | [Entities](Modules/Entities.md) | 已核 | 已核 | 已核 | 已核 | 已核 | EditMode/PlayMode/移动仲裁，未复跑 | PASS |
| `game-views` | [Views](Modules/Views.md) | 已核 | 已核 | 已核 | 已核 | 已核 | ViewFactory/FX 测试，未复跑 | PASS |
| `game-editor` | [GameEditor](Modules/GameEditor.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；测试监听器使用证据 | PASS |
| `framework-core` | [FrameworkCore](Modules/FrameworkCore.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 核心测试及跨模块测试，未复跑 | PASS |
| `framework-resource` | [FrameworkResource](Modules/FrameworkResource.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 资源/实体会话测试，未复跑 | PASS |
| `framework-editor` | [FrameworkEditor](Modules/FrameworkEditor.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；编辑器验证待做 | PASS |
| `framework-samples` | [FrameworkSamples](Modules/FrameworkSamples.md) | 已核 | 已核 | 已核 | 已核 | 已核 | 无专属测试；示例运行待做 | PASS |
| `starfall-windows` | [StarfallWindows](Modules/StarfallWindows.md) | 已核（节选） | 部分 | 已核关键链 | 已核关键契约 | 建议 | Phase5 历史 Editor 证据；完整源码/运行未重验 | PASS（定向） |
| `stars-compatibility-windows` | [StarsCompatibilityWindows](Modules/StarsCompatibilityWindows.md) | 已核（节选） | 部分 | 已核关键链 | 已核关键契约 | 建议 | 历史迁移/Editor 证据；完整渲染与运行未重验 | PASS（定向） |

说明：已核 = 文档与 Mac HEAD `08d90f7` 实际源码静态复审，非 Unity 运行验收或渲染效果证明；Windows 两页在 Phase5 稳定后补充实际关键方法体、调用/生命周期与历史测试报告节选，并独立静态复审通过；仍只覆盖所列源码节选，其他方法体、服务端原始规则、资产/GUID 与最终运行未全面验收。定向 PASS 不等于全模块静态或动态验收。所有模块均未在本轮运行 Unity、性能测试或 Mermaid 渲染器；测试证据现状详见各模块页。

本轮额外 74 次免费 CLI 初审/返修/复审调用，工具返回 credit=0；原始审查回执保留本地。 Phase5 Windows 两页另经 9 次独立定向作者/复审调用，同样返回 credit=0。

> 以下为首轮冻结的路径导航和历史证据，若该处缺口已在上表对应页补齐，以新版入口为准。

```mermaid
flowchart TD
    GOV["工程规则、工具与文档治理（非业务模块）<br/>AGENTS.md · Docs/Standards · Docs/Engineering 规则文件<br/>Tools 脚本与现有 recycle-lint CI<br/>模块文档 Skill 与官方架构参考摘要"]

    subgraph FW["LGameFramework"]
        FC["framework-core<br/>Runtime/Core + LGameFramework.Runtime.asmdef"]
        FR["framework-resource<br/>Runtime/Resource + AddressableResources-Source/Runtime"]
        FE["framework-editor<br/>Editor"]
        FSAM["framework-samples（legacy）<br/>Samples/ResourceDemo（示例，非生产业务）"]
    end
    FR --> FC
    FE --> FC
    FSAM --> FC
    FSAM --> FR

    subgraph GAME["LGame.Game（同一运行时程序集 LGame.Game）"]
        BOOT["game-bootstrap（legacy）<br/>Bootstrap + 程序集入口"]
        SET["game-settings（legacy）<br/>Settings + ResourceQuality.json"]
        ART["game-arttools（legacy）<br/>Runtime/ArtTools + Assets/Editor/ArtTools"]
        ANI["game-animation（legacy）<br/>Animation + AnimancerPro 子程序集"]
        AOI["game-aoi（legacy）<br/>AOI"]
        AUD["game-audio（legacy）<br/>Audio"]
        BUL["game-bullets（pilot）<br/>Bullets"]
        CAM["game-camera（legacy）<br/>Camera"]
        ENT["game-entities（legacy）<br/>Entities"]
        VIEW["game-views（legacy）<br/>Views"]
        GED["game-editor（legacy）<br/>Game/Editor"]
    end

    BOOT --> SET
    BOOT --> ENT
    BOOT --> VIEW
    BOOT --> FC
    BOOT --> FR
    SET --> FR
    ENT --> VIEW
    VIEW --> ENT
    ENT --> FC
    ENT --> FR
    VIEW --> FC
    VIEW --> FR
    BUL --> ENT
    AOI --> ENT
    ANI --> ENT
    ANI --> VIEW
    GED -->|"编译引用 LGame.Game 程序集（非启动链调用）"| BOOT
    ART --> VIEW

    EXT_AOI["外部 WorldSpatial.V1.*<br/>本机未见定义或程序集声明"]
    EXT_ANIM["第三方 Animancer<br/>Assets/Plugins（ignored）"]
    AOI -.-> EXT_AOI
    ANI -.-> EXT_ANIM

    subgraph WIN["Windows-only · legacy · 活跃未冻结"]
        SF["starfall-windows<br/>Runtime/Features/Starfall · Editor/Starfall · StarfallAudio/** · Content/Modules/Starfall · Scenes/Starfall<br/>Mac 工作区无此模块；依赖待按 Windows asmdef 核实"]
        SC["stars-compatibility-windows<br/>Assets/StarsCompatibility/** 整个自研适配目录<br/>Animation / Rendering / Timeline；成熟度与依赖未知"]
        SF -.->|"懒读导航关联（非直接依赖）"| SC
    end
```

## 1. 状态与使用方式

- **pilot**：仅 `game-bullets`。它是已稳定的小战斗模块试点，模块文档 [Bullets.md](Modules/Bullets.md) 记录了实际源码契约、类图、销毁与渲染流程、测试入口和缺口。
- **legacy**：除 `game-bullets` 外，本文列出的真实目录均未达到完整模块门禁，按 legacy 索引；有文档不代表当前语义与验收已审核。
- 接手顺序：读 `AGENTS.md` 与 [MODULE_DELIVERY.md](MODULE_DELIVERY.md) → 查本页定位模块 → 用 `MODULES.json` 确认唯一归属路径与测试路径 → 读模块现有文档/源码/测试 → 做局部修改与证据。不要把本次索引当成全项目重写或全量验收。
- 文档治理与参考入口（非业务模块）：`.agents/skills/project3d-module-documentation/SKILL.md` 是项目模块文档工作流 Skill 入口，只作按需加载规则，不另建第二套规则；`Docs/References/Official/Unity-OpenProject-Architecture.md` 是 Unity 官方开放项目架构的阅读摘要与导航，属于官方参考资料，不是 Project3D 当前实现，且与 [MODULE_DELIVERY.md](MODULE_DELIVERY.md) 第 5 节的第三方 Skill 调研分开。
- 基线：本索引按任务给定基线 `08d90f7` 及当前工作区有限核查编写；本轮按独立审核意见修订索引并有限核对相关源码，仍未运行 Unity、EditMode、PlayMode、Player 或 CI，也没有提交。

## 2. 模块清单

### Framework

| 模块 ID | 状态 | 职责与真实入口 | 直接依赖 | 文档与测试现状 |
| --- | --- | --- | --- | --- |
| `framework-core` | legacy | `Assets/LGameFramework/Runtime/Core`：`Module`/`ServiceModule`、`PoolManager`、`RecycleFactory`、`IRecycle`/`Recyclable`/`RecycleFrameDriver`、`ExceptionService`、工厂基类。程序集定义 `LGameFramework.Runtime.asmdef`。 | 无 | 文档复用 [回收对象提交检查](../Entities/recycle-lint.md)、[Stars 设计参考](../Stars/README.md)。测试：`ExceptionServiceTests.cs`、`RecycleFrameDriverTests.cs`（本轮未运行）。 |
| `framework-resource` | legacy | 两套并存资源代码：旧 `Assets/LGameFramework/Runtime/Resource`（`IResourceService`/`ResourceService`/`ResourceScope`，供示例与旧测试）；游戏使用的 `Assets/LGameFramework/AddressableResources-Source/Runtime`（`ResourceManager`、`ResourceRuntime`、`PrefabRecord`、`GameObjectPool`，独立程序集 `AddressableResources.Runtime`）。 | `framework-core` | 文档：[资源系统交接](../ResourceSystem/next-round.md)、[现行设计](../ResourceSystem/current-design.md)、[DESIGN](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)、[HANDOFF](../../Assets/LGameFramework/AddressableResources-Source/HANDOFF.md)。测试：`ResourceServiceTests.cs`、`Tools/test_resource_lifecycle.py`（替身验证，非 Unity 验收）。 |
| `framework-editor` | legacy | `Assets/LGameFramework/Editor`：`Resource/ResourceDemoBuilder.cs` 与 `LGameFramework.Editor.asmdef`；asmdef 直接引用 `LGameFramework.Runtime`（`framework-core` 的程序集定义），源码没有 `LGameFramework.Resource` 类型引用；创建示例 Prefab/Addressable 条目只是工具目标，不构成对示例模块的代码依赖。 | `framework-core` | 无模块专属 Markdown；无专属测试路径（缺口）。 |
| `framework-samples` | legacy | `Assets/LGameFramework/Samples/ResourceDemo`：`ResourceDemo.cs`（`LGameFramework.Samples` 程序集，示例入口 `MonoBehaviour`，使用 `ResourceService`/`ResourceScope`）与 `LGameFramework.Samples.asmdef`（引用 `LGameFramework.Runtime`）；`Prefabs/README.md` 只是占位说明。示例代码而非生产业务模块。 | `framework-core`、`framework-resource` | 无模块专属文档（`Prefabs/README.md` 仅为占位说明，不冒作模块正文）；无专属测试路径（缺口）。 |

### Game Runtime 与编辑器

| 模块 ID | 状态 | 职责与真实入口 | 直接依赖 | 文档与测试现状 |
| --- | --- | --- | --- | --- |
| `game-bootstrap` | legacy | `Assets/Game/Runtime/Bootstrap`：`UnityAppEntry` 调 `AppMain.TryInit`，`AppMain` 按顺序初始化异常、配置、回收、池、资源与 `SessionManager`，`Update/Tick` 驱动池、资源与 FX，退出逆序释放；`AppMain.cs:158` 调 `Sessions?.Fx.Tick(Time.deltaTime)`，`UnityAppEntry.cs:38` 调 `Sessions?.Fx.UpdateActivePose()`，`SessionManager.Fx` 类型为 `game-views` 的 `FxPlayer`，因此直接依赖 `game-views`。同时拥有 `LGame.Game.asmdef` 和 `AssemblyInfo.cs`。 | `game-settings`、`game-entities`、`game-views`、`framework-core`、`framework-resource` | 无独立模块文档（启动链见 [资源系统交接](../ResourceSystem/next-round.md) 与 [工程规范](../Standards/ProjectConventions.md)）；无专属测试路径，`QualityResourceConfigTests` 归 `game-settings`（缺口）。 |
| `game-arttools` | legacy | 运行时 `Assets/Game/Runtime/ArtTools`（`GrassColorMap`、`RampGenerator`）与编辑器 `Assets/Editor/ArtTools`（`ViewSocketMapEditor`、`RampGeneratorEditor`、`ResourcePreProcessing` 等，通过 `LGame.Game.Editor.asmref` 编入 Game Editor 程序集）。 | `game-views` | 文档：[BindDummy 使用说明](../../Assets/Editor/ArtTools/README.md)、[MIGRATION-TODO](../../Assets/Editor/ArtTools/MIGRATION-TODO.md)。无专属测试路径（缺口）。 |
| `game-settings` | legacy | `Assets/Game/Runtime/Settings`：`GameQualityLevel`、`GameQualitySettings`、由配置生成的 `ResConfig`；配置源 `Assets/Game/Config/ResourceQuality.json`。 | `framework-resource` | 文档：[全局品质与资源配置](../ResourceSystem/resource-config.md)。测试：`QualityResourceConfigTests.cs`（覆盖档位、配置与启动装配，本轮未运行）。 |
| `game-animation` | legacy | `Assets/Game/Runtime/Features/Animation`：`AnimationPlayer`、`ActionHandle`、`AnimationRequest`、`BaseMotion`、`IAnimationBackend`；`AnimancerPro` 子目录为独立程序集 `LGame.Game.Animations.AnimancerPro`（`AnimancerProBackend`、`ModelAnimationBinding`），引用第三方 Animancer。 | `game-entities`、`game-views` | 文档：[动画播放器设计](../Animation/animation-player-design.md)、[插件调研](../Animation/animation-plugin-research.md)、[验证记录](../Animation/animation-player-validation.md)、[Stars 参考](../Animation/stars-animation-reference.md)。无专属测试路径（缺口）。 |
| `game-aoi` | legacy | `Assets/Game/Runtime/Features/AOI`：`AoiManager`、`C2SpatialSession*`、`C2SpatialSessionManager`、`C2StaticScenePackage` 等；直接引用 `WorldSpatial.V1.*`。 | `game-entities` | 文档：[client-aoi-v1 交接](../Entities/client-aoi-v1/next-round.md)及同目录 plan/changes/review/tests。测试：`C2SpatialSessionTests.cs`、`ClientAoiTests.cs`（本轮未运行）。**注意**：本机工作区未找到 `WorldSpatial` 类型定义或程序集声明，编译前提待核实。 |
| `game-audio` | legacy | `Assets/Game/Runtime/Features/Audio`：`AudioPlayer`、`IAudioBackend`/`IAudioPlayback`、`AudioRequest`/`AudioHandle`、`UnityAudioBackend`/`UnityAudioVoice`。 | 无 | 文档：[需求](../Audio/audio-player-requirements.md)、[设计](../Audio/audio-player-design.md)、[Wwise 集成](../Audio/wwise-integration.md)、[Verification](../Audio/Verification/README.md)。无专属测试路径（缺口）。 |
| `game-bullets` | **pilot** | `Assets/Game/Runtime/Features/Bullets`：`BulletRegistry`、`BulletRuntime`、`BulletSample`、`BulletVisualState`。只被 S10 测试直接使用，未发现生产调用方；依赖 `Vec3` 位于 `game-entities`。 | `game-entities` | 文档：[Bullets.md](Modules/Bullets.md)。测试：`S10BulletDestroy.cs`；真实入口为同目录 `ScenarioRunner` 与 `MovementArbitrationScenarioTests.AllScenariosPass`。详见模块文档。 |
| `game-camera` | legacy | `Assets/Game/Runtime/Features/Camera`：`CameraPlayer`，计算临时相机震动/位移，由上层写入最终 Camera。 | 无 | 文档：[需求](../Camera/requirements.md)、[Stars 参考](../Camera/stars-reference.md)。无专属测试路径（缺口）。 |
| `game-entities` | legacy | `Assets/Game/Runtime/Features/Entities`：`Entity`/`EntityFactory`/`EntitySession`、运动仲裁 `Motion/*`（含 `Vec3`）、地址解析 `Addressing/*`、会话 `Sessions/*`、表现装配与 FX 绑定（`EntityView`、`EntityPresentation`、`Fx*`）。 | `framework-core`、`framework-resource`、`game-views` | 文档入口：[实体模块交接](../Entities/README.md)、[工厂生命周期](../Entities/factory-lifecycle.md)、[移动同步](../Entities/movement-sync.md)、[会话架构](../Entities/session-architecture.md)等。测试：EditMode 实体/会话/地址/移动仲裁 S01–S19（`S10BulletDestroy.cs` 归 `game-bullets`），PlayMode `EntitySessionTests*.cs`（本轮未运行）。与 `game-views` 存在同程序集内的双向引用。 |
| `game-views` | legacy | `Assets/Game/Runtime/Features/Views`：`ViewFactory`/`ViewObject`/`PrefabView`/`ViewMonoComponent`/`ViewSocketMap`、`FxPlayer`/`FxRequest`/`Fx*`、`AddressableFxResourceLoader`、`Motion/ViewSync`。 | `framework-core`、`framework-resource`、`game-entities` | 文档：`Docs/Entities` 下 FxPlayer 设计/实现/生命周期/验收/Stars 参数分析（已列入 JSON `docsPaths`）。测试：`ViewFactoryTests.cs`（通用 `ViewFactory` 借出/清理/复用契约，归本模块）+ `Fx*` EditMode、PlayMode FX 探针/启动/作用域及 `Support/FxPlayerActivationProbe.cs`（本轮未运行）。与 `game-entities` 存在同程序集内的双向引用。 |
| `game-editor` | legacy | `Assets/Game/Editor`：`Addressing/EntityViewAddressCatalogBuilder`、`MovementTestRunner/EditorTestRequestListener`、`LGame.Game.Editor.asmdef`。asmdef 编译引用共同 `LGame.Game` 程序集（该 asmdef 归 `game-bootstrap`，由全部 Game 模块共享），源码没有直接调用 Entities 或其他 Game 类型；其工具目标分别是生成 `Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddresses.Generated.cs` 与驱动 EditMode 测试，工具目标/测试对象不是直接代码依赖。 | `game-bootstrap`（仅编译程序集粒度） | 文档：[Game 编辑器说明](../../Assets/Game/Editor/README.md)。无专属测试路径；`MovementTestRunner` 是测试入口监听器，不是测试文件（缺口）。 |

### Windows 本地工作区（legacy）

| 模块 ID | 状态 | 证据与范围 | 文档与测试现状 |
| --- | --- | --- | --- |
| `starfall-windows` | legacy | 仅存在于 Windows 本地工作区，**Windows-only、活跃未冻结**；本机 Mac 工作区没有这些路径。索引只收录本次证据中列出的路径：`Assets/Game/Runtime/Features/Starfall/**`、`Assets/Game/Editor/Starfall/**`、`Assets/Game/StarfallAudio/**`、`Assets/Game/Content/Modules/Starfall/**`、`Assets/Scenes/Starfall/**`。其中 `Assets/Game/Content/Modules/Starfall` 是玩法资产目录，`Assets/Scenes/Starfall` 是场景，均不能据此说成 Mac 存在；不推断其他 Windows 路径。与 `stars-compatibility-windows` 仅为懒读导航关联，不编造直接依赖。 | 文档入口 [Docs/Starfall/README.md](../Starfall/README.md) 等来自证据清单；[phase4.md](../Starfall/phase4.md) 等属于 Phase4 历史证据。**当前 Windows 活跃未冻结；Phase4 是已存在的历史证据，Phase5 状态待 Windows 侧确认**，本索引不将 Phase5 当已验收。Windows 证据中 `Assets/Game/Config/Starfall` 标为 `[not found]`，未纳入索引；证据未列出 Starfall 专属测试文件，`testPaths` 为空（缺口）。直接依赖因缺少 asmdef 内容未臆造。 |
| `stars-compatibility-windows` | legacy | Windows-only、活跃未冻结；本机 Mac 工作区没有 `Assets/StarsCompatibility`。`Assets/StarsCompatibility/**` 是整个 Windows 自研适配目录，整体归本模块，覆盖 `Animation`、`Rendering`、`Timeline` 全部现有及后续文件；证据中实见文件包括 `Animation/AnimancerGraphAdapter.cs`、`Rendering/StarsArtParityCamera.cs`、`Rendering/StarsArtParityRendererFeature.cs`、`Rendering/StarsArtParitySession.cs`、`Rendering/Stars.Rendering.Compatibility.asmdef`、`Rendering/Editor/StarsArtParityAssetBuilder.cs`、`Rendering/Editor/Stars.Rendering.Compatibility.Editor.asmdef`、`LegacyCustomShadowManagerAndPass.cs`、`StarsCustomShadowRendererFeature.cs`、`StarsUrpQualityAdapter.cs`、`StarsUrpShadowTextureAdapter.cs`、`StarsLegacyPostPass.cs` 与 `StarsLegacyBloom.shader`、`StarsLegacyComposite.shader` 等，仅作目录内容示例，不再逐一作为归属边界。成熟度、入口签名、行为验收与直接依赖均未知，`dependencies` 留空；与 `starfall-windows` 仅为懒读导航关联，不声称强依赖。 | Windows 文档 `Docs/StarsMigration/Starfall-ArtParity-Integration.md` 与 `Docs/StarsMigration/final-validation-summary.md`（负责人实见）；本机 Mac 未核实这些文件。未提供测试证据，`testPaths` 为空（缺口）。 |

## 3. 路径归属、忽略与未纳入模块的内容

`MODULES.json` 的 `ignoredPaths` 表示**不属于任何业务模块代码**的路径；它们不是被删除，仍按各自用途维护：

- **工程规则本身**：`Docs/Engineering/MODULES.md`、`MODULES.json`、`MODULE_DELIVERY.md`、`MODULE_TEMPLATE.md`；`Docs/Standards/**`；`Docs/CodexReview/**`、`Docs/旧版本设计/**` 为历史/规则资料。模块文档 `Docs/Engineering/Modules/Bullets.md` 归 `game-bullets`，不在忽略范围。文档治理与参考入口 `.agents/skills/project3d-module-documentation/SKILL.md`（项目模块文档 Skill，只作规则按需加载入口）与 `Docs/References/Official/Unity-OpenProject-Architecture.md`（Unity 官方开放项目架构阅读摘要，官方参考而非当前实现）单列；它们不是业务模块，也与 [MODULE_DELIVERY.md](MODULE_DELIVERY.md) 第 5 节的第三方 Skill 调研区分。
- **工程脚本与 CI**：`Tools/RecycleLint/**`、`Tools/recycle_lint.py`、`Tools/validate_framework.py`、`Tools/run_unity_tests.sh`、`Tools/generate_resource_config.py`、`Tools/sync_agent_standards.py`、`Tools/AgentStandards.md`。`Tools/git-hooks/**` 为工程治理用 Git hook（如 `pre-commit`），`Tools/ArtToolsMigration/**` 是原迁移留档、`StarsSource` 副本与评审记录，不是 `game-arttools` 的运行源码。目前本机实际存在的 GitHub 工作流只有 `.github/workflows/recycle-lint.yml`（回收静态检查）；任务指定的 `Tools/ModuleCI/**` 与 `.github/workflows/module-contract.yml` 在本机工作区未发现，索引只为治理契约保留忽略位置，**不代表增量模块门禁 CI 已实现或已生效**。
- **第三方、外部内容与 Windows 迁移根**：`Assets/Plugins/**`（Animancer 插件及许可证）、`Assets/ThirdParty/**`、`Assets/TutorialInfo/**`、`Assets/Settings/**`（URP 设置资源）；根目录 `Assets/Readme.asset`、`Assets/UniversalRenderPipelineGlobalSettings.asset` 为 Unity/URP 生成或全局配置资产，不计业务模块。Windows 证据已实见迁移根 `Assets/ArtWorkSpace/**`、`Assets/Res/**`、`Assets/Scripts/**`（从 Stars 原业务/工具迁入）与 `Assets/ThirdParts/**`（外部库），仅作历史/外部迁入范围明确列入 `ignoredPaths`；普通资产与 Vendor、旧迁入不算新自研模块，也不泛忽略整个 `Assets`，不会自动放过新的自研 `Assets/Game` 或 `Assets/StarsCompatibility`。`Assets/StarsCompatibility/**` 是 Project3D 自研适配目录，整体归 `stars-compatibility-windows`，**不再忽略**。外部包由 `Packages/manifest.json` 与 `packages-lock.json` 管理，不冒充自研模块。
- **资源、配置与占位目录**：`Assets/Game/Content/**` **不再泛忽略**，以免自研源码藏在资源目录；本机 Mac 当前只有 `Common`/`Modules`/`Worlds` 下三个 README 占位说明（非代码，CI 自然跳过，不当作模块正文）。Windows 证据中的 `Assets/Game/Content/Modules/Starfall` 是玩法资产目录，归 `starfall-windows`（仅 Windows，非 Mac）。后续若在资源目录新增自研代码，须明确归属模块或报告，不能靠泛忽略隐藏。`Assets/Editor/ArtTools` 的源码与说明分别归 `game-arttools`；`Assets/Game/Config/ResourceQuality.json` 归 `game-settings`；`Assets/Scenes/SampleScene.unity` 为示例场景，不计入业务模块。Starfall 的场景目录与玩法资产目录随 `starfall-windows` 列入 `sourcePaths`，因为当前 schema 没有单独的资源字段，导航中明确其资源属性而非新自研代码模块。
- **共享测试程序集与示例**：`LGame.Game.Tests.EditMode/PlayMode/Support` 与 `LGameFramework.Tests.EditMode` 的 asmdef 归忽略路径（测试文件归各模块 `testPaths`）；`Assets/LGameFramework/Samples/**` 含自研示例代码，已作为 `framework-samples` legacy 独立模块，不再忽略。
- **未识别/缺失依赖**：`game-aoi` 引用的 `WorldSpatial.V1.*` 在本机未找到定义；`stars-compatibility-windows` 与 `starfall-windows` 的 Windows 依赖未知；`game-bootstrap` 无独立文档与专属测试；`game-animation`、`game-audio`、`game-camera`、`game-arttools`、`framework-editor`、`framework-samples`、`stars-compatibility-windows` 无专属测试路径。上述均已在表中标为缺口，不伪造路径或通过结论。
- **迁移内容**：`Assets/LGameFramework/AddressableResources-Source/Runtime/**` 是已迁入并正式使用的运行时实现，归 `framework-resource`；其 `DESIGN.md`/`HANDOFF.md` 作为文档入口保留。`Tools/ArtToolsMigration/**` 是迁移留档而非当前模块源码；Windows `Assets/ArtWorkSpace/**`、`Assets/Res/**`、`Assets/Scripts/**`、`Assets/ThirdParts/**` 为历史/外部迁入范围；`Docs/Entities/movement-sync.md` 与 `Docs/Entities/client-aoi-v1/*` 的历史迁移记录只作交接背景。

## 4. 测试、证据与未验证项

- 本次及本轮返修仅对目录、asmdef、源码与现有 Markdown 做有限静态核查；**仍未运行** Unity Editor、EditMode、PlayMode、Player、`Tools/validate_framework.py`、`Tools/recycle_lint.py` 或任何测试命令。
- Windows 路径只依据证据清单与审核补充的已实见路径记录，未在 Mac 核实或运行；Starfall 当前活跃未冻结，Phase4 仅历史证据，Phase5 状态待 Windows 侧确认；`stars-compatibility-windows` 的成熟度、入口行为与依赖未知。
- 本轮未运行独立 JSON 解析器、字节/BOM 检查器或 Mermaid 渲染器；JSON 与 Markdown 由人工静态核对，机器解析与字节检查由负责人执行。
- 现有测试路径只表示源码存在与归属，不表示本轮通过。历史记录（例如 [unity-test-report.md](../Entities/unity-test-report.md) 的 2026-12-09 结果、[movement-sync.md](../Entities/movement-sync.md) 的 2026-12-12 状态、Windows Phase4 文档）均保留为历史证据，不能替代当前基线验收。
- Unity 资源/场景（包括 Windows Starfall）需要 GUID、Prefab 与场景引用核查；本次没有打开或验证任何 Unity 资产。
- Mermaid 图按源码静态关系编写，未在渲染器预览；如预览发现语法或布局问题，只修正图，不改变事实。

## 5. 维护规则

1. 新增、移动或拆分真实自研模块时同步更新本页和 `MODULES.json`；路径一律仓库相对、正斜杠、glob 仅限局部，避免跨模块重叠。
2. 只有真实存在且需要的直接依赖才写入 `dependencies`；外部依赖与未核实依赖在导航说明，不伪造模块 ID。
3. 新模块或契约变化按 [MODULE_TEMPLATE.md](MODULE_TEMPLATE.md) 更新对应模块文档与测试证据；纯格式/注释修改可说明无需更新文档的理由。
4. 新的试点模块必须先满足门禁再改 `status`；legacy 模块不因“已写文档”自动升级。
