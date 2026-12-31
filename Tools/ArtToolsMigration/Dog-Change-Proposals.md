# Stars 美术工具迁移：实施侧逐项变更提案

**编写：狗子**　·　**状态：待用户逐项确认。本文不授权任何变更。**

依据：[现有接入决策](Integration-Decisions.md) 与 Mac 上的 [Stars 原始快照](StarsSource/)（BoyLei/Stars `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`）。[项目迁移清单](../../Assets/Editor/ArtTools/MIGRATION-TODO.md)记录入口。本文件不是强子的独立验收结论。

## 先看需要拍板的内容

- **路径兼容**：#01、02、04、05、11 适配 Mac 分隔符；#38 只调整黑名单比较。改变实际命中范围，不能当作零差异。**#03 不改**，只补原依赖和素材。
- **可选抽取**：A、B、C、F 是共享文件的范围选择。抽取只指保留完整原入口和所需方法，不授权改路径、修缺陷、变更默认值或改自动/手动方式。
- **只补依赖**：仅恢复同等、来源合法的原包、配置、组件与素材。若找不到兼容版本，应列缺口，不安装替代版。根目录和 GUID 变化另批。
- **原版缺陷**：#13 选中粒子的判断、#18 的 _X 路由须独立决定。#28、36 等边缘问题只记录，不趁迁移修复。#21 等非 UTF-8 源仅在解码失败时提议转码；转码与逻辑等价分开验证。
- **现状**：42 项对应 36 个不同的 C# 源文件。#10、19、20、22、23、35 已用原始字节接入；其他条目仍在项目根隔离区。没有批准本清单中的代码调整、自动化调度、批处理或购买。以下是计划用例，不是已跑结果。

### 评审约定

每项链接均指原文件和原始回执。行号按固定提交计算。先给两边同一份隔离输入，再比较触发条件、正常和失败分支、顺序、目录、元数据、输出文件以及旧资产是否被改动。路径适配以原支持平台的同目录结构为对照，并单独记录 Mac 旧版漏匹配到新版命中的差集。涉及删除、替换、烘焙或全局导入仅能用已批准的临时副本。若缺少对照产物，结论必须写“未验证”。

## 先决定：模型、动画、特效五个生产入口

**共用决定 A**：前五项在同一份 ExplorerWindow.cs。完整窗口还包含技能编辑、服务器控制等非美术入口。可以恢复整窗及全部依赖，或只抽取以上五条完整生产链和它们的直接帮助方法，保留原菜单与调用次序。后者是**可选结构变化**，会减少入口覆盖面、改变声明类型，不代表已批准。不要把其中一步改成手动调度。#03 的产物供 #05 使用，#04 读原始 FBX，不依赖 #02。

A 组整窗的引用包括 Odin Inspector 与 Serializer、Animancer、Cinemachine、DemiEditor、LuaInterface、MessagePack、Newtonsoft.Json、AVProVideo、Unity Recorder、定制 Timeline 轨道和 Stars 的语言等模块。这不是要求全部另购；只恢复获准范围实际需要的项。

### 01　导入模型 · 路径｜Mac 原流程需要；抽取可选

[ExplorerWindow.cs](StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs)：ImportModel:841–1002，重点 861、876–916、931–998；BindDummy:1310–1392　·　[溯源及哈希](Review/01.md)

- **原行为**：按 Prefab / Prefap 命名输出 Model 和 Model_LOD1，装配 AnimancerExtend、BindDummy；另有交互物。角色从 ArtWorkSpace/Roles/World 输出至 Res/Roles/World，另处理三类场景交互物。挂点使用 Odin 字典，直接 Root 不存在时绑定模型自身；缺 Top_D 不覆盖高度。
- **必要条件**：A；AnimancerExtend.cs:8–19（含 SGF.Debuger）、ModelOffLineData.cs:19–47、CommonExtension.cs:178–189、220–282；模型及三处交互物输入。
- **拟议与影响**：仅让目录识别兼容 / 与 \\，仍按原规则识别 Prefab 和 Prefap。原始路径留给 Unity；不做全路径重写。影响是 Mac 可能首次命中原来漏掉的模型。保留 Ld0/Ld1、已有有效来源跳过、孤立引用分支、挂点字典、高度与三类交互物。
- **验收用例**：同一骨架的 Ld0、Ld1、无 Root、重名节点、无 Top_D、已有有效来源、失效引用、三类交互物。比对选择顺序、Transform 身份、模型高度、组件类型、保存路径与临时对象清理。

### 02　导入动作 · 路径｜Mac 原流程需要；抽取可选

[ExplorerWindow.cs](StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs)：ImportAnim:1004–1112，重点 1025、1039、1076、1083　·　[溯源及哈希](Review/02.md)

- **原行为**：从源 FBX 子片段与 .anim 提取，排除预览、覆盖并清临时片段。两路均跳过 __preview__Take 001。
- **必要条件**：A；原角色目录、源 FBX 和独立动画、目标 Res/Animation/Roles。
- **拟议与影响**：只适配 Animation 段的筛选及目标目录剥离，不改扩展名大小写、同名覆盖、CopySerialized、临时资产创建/删除和原异常分支。Mac 可能由漏扫变为实际写入。
- **验收用例**：同目录各放一份 FBX 子片段、独立 .anim、预览片段、已有同名目标及非 Animation 同名文件；比较曲线、事件、落点、重名最终值和临时文件。

### 03　导入特效 · 不改｜只补原依赖和输入；抽取可选

[ExplorerWindow.cs](StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs)：ImportEffect:1114–1159；BindDummy:1336–1392　·　[溯源及哈希](Review/03.md)

- **原行为**：旧目标跳过；新目标装 Animator、AnimancerComponent 和自动挂点。输入为 Assets/ArtWorkSpace/Effects/Prefabs/Roles，输出为 Assets/Res/Effects/Roles。
- **必要条件**：A；Odin、AnimancerComponent、ModelOffLineData、CommonExtension、特效 Prefab。
- **拟议与影响**：未发现 #02 式反斜杠筛选。不改路径、同名处理、绑定、存储或自动保存。仅当单独批准 A 组抽取时移动方法归属，保留原菜单；不换 AnimancerExtend，不附加 #12。
- **验收用例**：各准备一个新目标和已有目标；核对已有文件字节不变，新目标结构、Animator、AnimancerComponent、同一套挂点和高度、保存路径、临时对象清理与刷新。

### 04　导出模型动作库 · 路径｜Mac 原流程需要；抽取可选

[ExplorerWindow.cs](StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs)：ExportAnimName:1161–1243，重点 1187　·　[溯源及哈希](Review/04.md)

- **原行为**：源 FBX 文件名含 @，依 A_ 模型分组生成 AnimName.csv。虽枚举独立 .anim，写表循环实际只使用 FBX。
- **必要条件**：A；原角色 FBX 命名 A_模型@动作；不要求先运行 #02。
- **拟议与影响**：仅兼容 Animation 目录分隔符，保留包含 @ 与 A_ 的检查、大小写、分组及原写出顺序。不额外纳入 .anim，不擅自排序。可能增加原来在 Mac 漏掉的行。
- **验收用例**：用两个模型、多动作、重复命名、单独 .anim、非 Animation 文件对照；核对 CSV 表头、字节、顺序、同名覆盖及取消保存时的实际表现。

### 05　导出特效路径 · 路径｜Mac 原流程需要；抽取可选

[ExplorerWindow.cs](StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs)：ExportEffectPath:1244–1308，重点 1265、1267、1271、1273　·　[溯源及哈希](Review/05.md)

- **原行为**：扫描 #03 产物，写 EffectPath.csv，重名保留首项。键和值并不共用一次去 Cm 的路径结果。
- **必要条件**：A；#03 的 Res/Effects/Roles 目标树或等价固定输入。
- **拟议与影响**：对用于计算键和值的临时路径分别兼容分隔符。键仍先做原 Windows 形式的反斜杠加 Cm 替换，再取倒数第二段；值仍从原路径去文件名、转正斜杠。保留重名首条。避免正斜杠整串无法分段，不修其他命名行为。
- **验收用例**：同一树构造 Cm、大小写变化、含 Cm 前缀、同名目录及多层目录；检查键和值各自来源、首条保留、CSV 字节与覆盖结果。

## 已按原始字节编入的六项：不改逻辑

**E** 指已有的 Editor-only 程序集 LGame.Game.Editor。原仓未跟踪 .meta，这六个独立菜单使用本项目生成的 GUID，不替换旧组件引用。已核对实际导入清单、DLL 类型、.meta 和原文哈希，未据此宣称所有菜单的素材操作均已验证。#23 单击就会写资产。

### 10　蒙皮运动矢量 · 不改｜已编入

[SkinnedMeshMotionVectorsTool.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs)：Init:12；ApplyChanges:29；ProcessPrefabs:52　·　[溯源及哈希](Review/10.md)

- **原行为**：输入路径后按 Apply Changes，关闭指定 Prefab 子节点蒙皮运动矢量并保存。
- **必要条件**：E；仅 Unity 现有引用。
- **拟议与影响**：无提案。仍由用户输入路径、按 Apply Changes 才改资源。
- **验收用例**：在副本含隐藏节点、无蒙皮及无效路径三组输入上核对被写 Renderer 和保存结果。

### 19　移除 Alpha 来源 · 不改｜已编入

[AutoTextureSettingAlphaSourceNone.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingAlphaSourceNone.cs)：Init:24、ApplyChanges:30、ProcessTextures:47　·　[溯源及哈希](Review/19.md)

- **原行为**：输入路径文本，Apply Changes 设 AlphaSource.None 并重导。
- **必要条件**：E；仅 Unity 现有引用。
- **拟议与影响**：仍按文本匹配路径；不使用自动选区或新增后缀。
- **验收用例**：多行路径、无效路径、多扩展名，对照 Alpha 来源、重导与错误日志。

### 20　Normal / Default 切换 · 不改｜已编入

[ImageModifierTool.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ImageModifierTool.cs)：OpenWindow:8、OpenWindow1:54、ModifyImages:33、ModifyImages1:61　·　[溯源及哈希](Review/20.md)

- **原行为**：两个菜单打开同一窗口，按钮选择类型并按 DeepAssets 处理、保存。
- **必要条件**：E；仅 Unity 现有引用。
- **拟议与影响**：保留两个菜单与同一窗口、按钮决定转换方向，保留 DeepAssets 枚举。
- **验收用例**：用目录、单图和子目录测试两方向切换，核对选区外图不变。

### 22　贴图引用反查 · 不改｜已编入

[TextureReferenceViewerWindow .cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/TextureReferenceViewerWindow%20.cs)：ShowWindow:11、FindPrefabReferences:50、IsTextureReferencedInPrefab:93　·　[溯源及哈希](Review/22.md)

- **原行为**：主贴图匹配和直接依赖 GUID 两路反查 GameObject 资产，选择并定位。
- **必要条件**：E；仅 Unity 现有引用。
- **拟议与影响**：保留文件名空格、两遍查找、重复排除和定位，不限制成仅 .prefab 扩展名。
- **验收用例**：主贴图引用、非主贴图直接依赖、隐藏 Renderer、无引用；比较返回集，确认无资产写入。

### 23　勾选 GPU Instance · 不改｜已编入；点击会立即批改

[StarMaterialimporter.cs](StarsSource/Assets/Editor/AssetImporter/StarMaterialimporter.cs)：GpuInstance:17–40　·　[溯源及哈希](Review/23.md)

- **原行为**：对目录递归查找材质；路径含点就取父目录，启用 Instancing、标脏并保存。
- **必要条件**：E；仅 Unity 现有引用。
- **拟议与影响**：保留按路径中是否含点决定取父目录。若以后增加二次确认或只改选中材质，将改变交互或扫描范围，非本次提案。
- **验收用例**：只用副本测试文件、目录、名称含点目录与空选择，对比递归范围、Instancing 和保存结果。

### 35　光照贴图烘焙 · 不改｜已编入；烘焙另批

[LightMapBaker.cs](StarsSource/Assets/Editor/TATool/LightMapBaker.cs)：ShowWindow:12、BakeLightmap:33、OnLightmappingCompleted:112、RestoreShadowCastSettings:130　·　[溯源及哈希](Review/35.md)

- **原行为**：按钮临时改投影、异步烘焙，正常完成后恢复；中断另有按 Prefab 还原按钮。
- **必要条件**：E；Unity Lightmapping。
- **拟议与影响**：保留旧 completed 回调及原手动还原语义，不替换事件或新增界面。
- **验收用例**：在副本对照正常完成、主动中断、手动恢复，分别检查原临时值与 Prefab 源值。

## 可单独集成的候选：先确认路径、编码或缺失素材

这些入口可以单独判断，不需要先迁技能编辑器。**没有证据表明必须改算法**。保留原输入条件能解决的，优先补原输入，而不是重写工具。

### 11　提取选中目录动作 · 路径｜Mac 原流程需要

[ExtractAnimation.cs](StarsSource/Assets/Editor/ExtractAnimation.cs)：ExtractAnimationToRes:21–139，重点 44–50、69、117　·　[溯源及哈希](Review/11.md)

- **原行为**：所选 Roles/World 子目录递归扫描，临时生成后覆盖目标并删除临时片段。
- **必要条件**：UnityEditor；原 ArtWorkSpace/Roles/World 和 Res/Animation/Roles。
- **拟议与影响**：仅适配 Animation 段的匹配与剥离。保留原目录限制、所选相对层级、临时文件和覆盖逻辑，不并入 #02 全量入口。
- **验收用例**：选单一子目录、错误目录、同名目标；检查只覆盖所选子树，未选目录不变。

### 16　定位贴图导入配置 · 不改｜优先恢复原配置；改定位另批

[AssetPicSettingTools.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/AssetPicSettingTools.cs)：SelectTextureImporterSetting:7–13　·　[溯源及哈希](Review/16.md)

- **原行为**：固定 GUID 0b1baf6b74e2a164f80c7793032326b5 选中配置资产。
- **必要条件**：原配置资产和 GUID 0b1baf6b74e2a164f80c7793032326b5；配置类依赖 Odin。
- **拟议与影响**：优先拿原配置及对应 .meta，不伪造。若原件不可得，才提议改为用户选定的本项目 GUID；会改变选中资产。脚本非 UTF-8，转码分开确认。
- **验收用例**：有配置时选中同一资产；GUID 缺失时对照原空选择，不修改贴图。

### 21　Sprite Resize Tool · 编码｜条件需要；算法不改

[SpriteResizeTool.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/SpriteResizeTool.cs)：Init:14、OnGUI:24、ResizeTexture:118、GetRecommendedSize:226　·　[溯源及哈希](Review/21.md)

- **原行为**：推荐尺寸、居中或拉伸，写同目录 _ReSize.png。
- **必要条件**：原始非 UTF-8 文本、可读源图。
- **拟议与影响**：先离线比较原编码解释。只有在目标工具链不能正确解码且获批时，将接入副本仅转 UTF-8，保留原始快照；只应改变文件字节，不得改菜单文本和算法。
- **验收用例**：验证转码往返无损，逐字比较中文菜单；奇偶尺寸、居中与拉伸的像素、输出名、原贴图导入设置一致。

### 36　地形 Lightmap 导出 · 不改｜补原资产；原缺陷另批

[Editor_TerrainLightmapToWorldBake.cs](StarsSource/Assets/Editor/TATool/Editor_TerrainLightmapToWorldBake.cs)：OnEnable:25、OnDisable:46、OnGUI:51、LightmapWorldMapping:159　·　[溯源及哈希](Review/36.md)

- **原行为**：开窗后订阅场景绘制，按网格世界范围映射、翻转并写回 _WorldMapping.exr。
- **必要条件**：Resources/Unlit_ExportWorldLightmap 对应材质和 Shader、网格与光照数据。
- **拟议与影响**：恢复原材质，不重写渲染方法。第 70 行只比较大于数组长度；若改为拒绝等于长度和负数，将改变失败行为，须另批。
- **验收用例**：正常、空光照、负数和等于长度的索引；比对坐标、垂直翻转、EXR、重新导入、视图回调撤销。

### 38　代理阴影 UnStatic · 路径｜建议修复，尚未批准

[SetShadowToUnStatic.cs](StarsSource/Assets/Editor/TATool/SetShadowToUnStatic.cs)：ShowWindow:17、SetShadowToStatic:44、RefreshRenderQueue:131；黑名单:11　·　[溯源及哈希](Review/38.md)

- **原行为**：按目录遍历 *_Pfb.prefab，改静态标志，按开关更新材质队列。
- **必要条件**：原 Scenes 树及 Shader。隔离编译已通过，尚未接入。
- **拟议与影响**：仅统一比较双方的路径分隔符，保留前缀与原大小写规则；Mac 下此前漏过滤的 Collection 将不再被批改。保持队列可选及默认值。
- **验收用例**：正反斜杠各一组、黑名单内外、同前缀其他目录、_Shadow 与普通节点、AlphaClip 开关；核白名单和受改集合。

## 全局导入钩子与共享预处理脚本

**B** 是 AutoAssetPost，关联使用 Odin 的 TextureImporterSetting / Group。原设置资产 Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.asset 缺失。ASSET_CHECKER 仅管贴图预处理，不能关闭全部自动模型回调。**C** 是 ResourcePreProcessing，整文件还涉及 AmplifyImpostors、Animancer、Perfect Culling、SGF 扩展与离线数据，含快捷键、删除与替换菜单。可选做法是按批准的菜单和直接依赖拆出，不等于授权移除快捷键或禁用原操作。

### 06　模型导入前处理 · 不改｜启用范围需明确同意

[AutoAssetPost.cs](StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs)：OnPreprocessModel:1252–1266　·　[溯源及哈希](Review/06.md)

- **原行为**：名称含 $ 使用 Low，其余 Medium；自动改导入压缩。
- **必要条件**：B；Unity ModelImporter、原配置类。
- **拟议与影响**：保留全局导入回调。若限制路径或改手动会减少受影响模型，须另批；不能用 ASSET_CHECKER 当总开关。
- **验收用例**：在隔离项目导入含 $ 和不含 $ 的模型，验证 Low/Medium 与再次导入无额外赋值。

### 07　模型导入后处理 · 不改｜启用范围需明确同意

[AutoAssetPost.cs](StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs)：OnPostprocessModel:357–428；ProcessFBX:1154　·　[溯源及哈希](Review/07.md)

- **原行为**：执行 FBX 处理，R_DP/R_WD 且非 @@@ 写平滑法线到 UV2、UV3。
- **必要条件**：B；原网格、材质和 UV 约定。
- **拟议与影响**：不改变 FBX 材质处理、R_DP/R_WD 且排除 @@@ 的筛选及网格查找次序。若限制目录或保护已有 UV，将改变产物。
- **验收用例**：对带/不带标记、普通与蒙皮混合、多 UV 模型，比较材质导入、UV2/UV3、顶点数和重导一致性。

### 17　按规则设置贴图 · 不改｜补配置；宏与导入范围另批

[AutoAssetPost.cs](StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs)：SetSelectTextures:57；SetTextureFormat:77；OnPreprocessTexture:189–280；OnPostprocessTexture:1239　·　[溯源及哈希](Review/17.md)

- **原行为**：手动读路径配置；ASSET_CHECKER 另控按命名的自动分支。
- **必要条件**：B；TextureImporterSettingGroup.GetSetting:27，原路径配置。
- **拟议与影响**：手动与自动分开。默认不加 ASSET_CHECKER；开启会新增后缀处理。禁用或更改导入后日志也属于行为变化。
- **验收用例**：目录规则层级、重叠路径、不同后缀，分别在宏开关两态比较平台设置、颜色空间、重导和错误日志。

### 08　修复描边丢失 · 不改｜抽取可选；批量执行另批

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：ReimportModelAssets:47–74　·　[溯源及哈希](Review/08.md)

- **原行为**：搜索 R_WD、R_DP 模型并强制重导，依赖 #06/#07。
- **必要条件**：C 及 #06/#07 的 B 钩子。
- **拟议与影响**：不改 R_WD、R_DP 搜索及强制重导。不引入新扫描范围；未启用 B 时不把重导当成已修描边。
- **验收用例**：对匹配和不匹配各一份样本比较命中集、重导次数与 UV 输出。

### 09　手动绑定挂点 · 不改｜抽取可选

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：BindDummy:97–162　·　[溯源及哈希](Review/09.md)

- **原行为**：检查 Animancer 与 Root，登记 Odin 字典；缺 Root 报错，无生产高度写入。
- **必要条件**：C；AnimancerComponent、Odin、ModelOffLineData。
- **拟议与影响**：保留独立入口的 Root 检查、字典清空和登记逻辑。不调用 #01 替代，不补写生产模型高度。
- **验收用例**：无 Animancer、缺 Root、重名挂点、二次绑定，比较日志、失败、原字典与高度。

### 12　特效离线 LOD · 不改｜补数据组件与依赖；抽取可选

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：BindFXOffLineData:218–236；FXLODOffLineData.cs:48 GenerateNodesData、80 OnReflesh　·　[溯源及哈希](Review/12.md)

- **原行为**：把存在且未登记的 1/2/3 节点写入 FXLODOffLineData 并隐藏。
- **必要条件**：C；Odin 序列化、StarProjectDef、原 FX 子节点约定。
- **拟议与影响**：只恢复原组件和依赖，不改为多个特效 Prefab，也不接在 #03 后自动运行。
- **验收用例**：测试缺层、已有登记、重绑定和保存后重载；对照字典与节点开关。

### 29　处理浮点 Scale · 不改｜抽取可选

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：ClearTransformFloat:238–255　·　[溯源及哈希](Review/29.md)

- **原行为**：本地缩放各轴用 Math.Round(value, 3)，精确中点取偶。
- **必要条件**：C；该方法本身使用 Unity Transform 与 Math.Round。
- **拟议与影响**：若只需局部功能可申请抽出本方法及原菜单；快捷键必须明确保留或另行改键。
- **验收用例**：正负、中点、父子节点、重复执行；比较三轴 float、位置旋转及未选节点。

### 30　石头工具 · 不改｜补依赖、抽取可选

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：AutoToLodLayer:299、AutoReplacedSamename:417、AutoAdd:261　·　[溯源及哈希](Review/30.md)

- **原行为**：整理 LOD、按名称包含匹配复制到 Rock+、首子网格加裁剪组件。原对象仅标记。
- **必要条件**：C；原 Rock+ 结构、PerfectCullingRebounder。
- **拟议与影响**：保留三个单独步骤、包含匹配、Done___ 标记、首子节点与 0.5 参数。不自动删旧。
- **验收用例**：重名、大小写、已有 LOD 及非 LOD；比对层级、变换、裁剪参数与旧对象仍保留。

### 31　树木工具 · 不改｜快捷键冲突另批

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：AutoToLodLayer4Tree:534、AutoReplacedSamename4Tree:698　·　[溯源及哈希](Review/31.md)

- **原行为**：Tree- 按 Impostor 分级，匹配后复制到 Tree+、倒序删除旧对象。
- **必要条件**：C；Tree-、Tree+ 和 Impostor。
- **拟议与影响**：保留阈值及删除顺序。与 #32 同用 #&[，若需改键需选择哪项变更；不擅自取消注册。
- **验收用例**：带/不带 Impostor、重名、重复运行，比较 LOD 阈值、复制变换、删除名单和快捷键归属。

### 32　房子工具 · 不改｜快捷键冲突另批

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：AutoToLodLayer4House:759、AutoReplacedSamename4House:923　·　[溯源及哈希](Review/32.md)

- **原行为**：House- 使用自己的阈值分级，复制到 House+ 后倒序删除旧对象。
- **必要条件**：C；House-、House+ 和 Impostor。
- **拟议与影响**：原阈值与树木不同。若改键只改明确指定的一项；不合并替换逻辑。
- **验收用例**：对照 0.11/0.10/0.0051、同名包含匹配、删除顺序和 #31 的快捷键冲突。

### 33　关联草地 LOD · 不改｜抽取可选；执行另批

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：ClearTransformGrass:465–526　·　[溯源及哈希](Review/33.md)

- **原行为**：销毁层上的 MeshRenderer/MeshFilter，按序重绑 Renderer，重写阈值和尺寸。
- **必要条件**：C；已有 LODGroup 与对应次序的子节点。
- **拟议与影响**：不改首次渲染器槽、三档阈值、size=1 和原销毁范围。增加跳过、补层或回退均非原行为。
- **验收用例**：正常三层、少一层、空渲染器数组；对照删除的组件、Renderer 引用、尺寸和异常。

### 42　渲染调试 · 不改｜补项目依赖；抽取可选

[ResourcePreProcessing.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs)：VariantCollector:79、DebugSRP:87；ClearFog.cs:12 ClearFogBtn　·　[溯源及哈希](Review/42.md)

- **原行为**：Mipmap、SRP 实例化 StarOpt 预制体；去雾只关雾及屏幕震荡，无自动恢复。
- **必要条件**：C；StarOpt 的 TestMipMap、Srp 两个 Prefab 及 UniRenderPipline 服务。
- **拟议与影响**：只复现原三入口。去雾实际关闭雾和屏幕震荡，不关全部特性；不自动恢复。自动恢复或只关雾都需另批。
- **验收用例**：验证两个调试实例、缺预制体与关闭前后渲染状态；确认其余特性不变，且未发生自动恢复。

## 检查、报告和修复：原版缺陷分开决定

**D** 是 ParticleCheck.cs，引用 Unity Editor Coroutines 1.0.0、UniTask 2.3.1。优先恢复与原版兼容的官方依赖。**F** 是 AutoTextureSettingForAstc.cs，另含 197–322 行的清缓存、音频清理和删除场景/Prefab 等非目标命令。建议先确认是否仅抽美术相关入口；仅为检查功能不能整文件启用。

### 13　检查选中特效 · 修原缺陷｜非等价，单独批准

[ParticleCheck.cs](StarsSource/Assets/Editor/AssetsCheck/ParticleCheck.cs)：CheckSelect:13–27；CheckAsset:29–35；IsParticle:137–151　·　[溯源及哈希](Review/13.md)

- **原行为**：原版 !IsParticle 导致有粒子时跳过、无粒子时提前返回。
- **必要条件**：D；Editor Coroutines 与 UniTask。
- **拟议与影响**：原样保留是默认选项。仅在批准修复后把第 18 行 !IsParticle(obj) 改为 IsParticle(obj)，使含粒子的选区实际进入检查及可选修正。对无粒子的选区不再调用空检查。
- **验收用例**：原版和修复版分别跑无粒子、含超阈粒子，验证取消不落盘、确认才修；分别记录哪些分支由不可达变可达。

### 14　检查所有特效 · 不改｜只补原依赖

[ParticleCheck.cs](StarsSource/Assets/Editor/AssetsCheck/ParticleCheck.cs)：FxCheck:182；CheckAll:235–289　·　[溯源及哈希](Review/14.md)

- **原行为**：协程批查常规 Prefab，跳过地图，覆盖并打开特效检查报告。
- **必要条件**：D；编辑器协程和原扫描目录。
- **拟议与影响**：保持范围、地图排除、普通 Prefab 类型过滤、同名报告覆盖和打开行为，不自动修复。
- **验收用例**：普通、变体、地图、空结果；比较命中集合与报告文本，确认 Prefab 字节不变。

### 15　修复所有特效 · 不改｜只补依赖；运行另批

[ParticleCheck.cs](StarsSource/Assets/Editor/AssetsCheck/ParticleCheck.cs)：FixAllFx:188；FixAll:193–233；FixParticle:153–179　·　[溯源及哈希](Review/15.md)

- **原行为**：循环粒子补预热，超限发射率的 constant 置 15，保存。
- **必要条件**：D；测试特效副本。
- **拟议与影响**：不扩展批改内容。只补循环粒子预热和已启用发射的 constant 上限；保留标脏与保存。
- **验收用例**：循环/非循环、禁用发射、15 与大于 15、非恒定曲线；比较实际受改字段和重复执行输出。

### 18　ASTC 与后缀规则 · 抽取可选｜修原缺陷须另批

[AutoTextureSettingForAstc.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs)：Init:105、ProcessTextures:157、ApplyProcessTexturesToSelectedX:496–515、ProcessTexturesX:516　·　[溯源及哈希](Review/18.md)

- **原行为**：路径窗口和七个手动入口。_X 实调 _D；菜单不核后缀，窗口不主动开 Android override。
- **必要条件**：F；Unity 贴图导入器与项目原目录约定。
- **拟议与影响**：默认保留 _X 菜单在 511 行调用 D。若修复，单独改成 X，Roles 分支才生效。后缀校验、主动 Android override 是另外两项变化，均不捆绑。
- **验收用例**：比较七菜单及窗口在 Roles、非 Roles、错误后缀、override 开关输入下的最终平台设置。

### 25　FixChecker 查询 · 不改｜抽取可选

[AutoTextureSettingForAstc.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs)：FindTargetMaterials:722、SearchTargetShader:740、SearchTargetShaderText:775、SearchDefaultMaterial:798、SearchSceneMaterial:831、FindAllTextures:868　·　[溯源及哈希](Review/25.md)

- **原行为**：六个入口查材质、FBX、Shader 文本、Prefab、地图场景、UI。
- **必要条件**：F；原 Shader 名、地图和 UI 输入。
- **拟议与影响**：六个入口各自保留，不把打开场景或写日志改成静默读取，不自动跟随 #26。
- **验收用例**：各查一份已知命中与漏配输入，对比场景切换、日志追加、关键字和返回对象。

### 26　FixChecker 替换 · 不改｜抽取可选；运行另批

[AutoTextureSettingForAstc.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs)：ReplaceMateShader:975、ReplaceShaderAssets:1003　·　[溯源及哈希](Review/26.md)

- **原行为**：材质文件换 SGAME_Lit，Prefab 共享材质换 Pandavfx_v2.3_URP。
- **必要条件**：F；SGAME/Item/SGAME_Lit、VFX/Pandavfx_v2.3_URP。
- **拟议与影响**：材质文件与 Prefab 共享材质分开，沿用各自标脏对象。若改持久化策略需另立提案。
- **验收用例**：同一个材质被两个 Prefab 共用、目标 Shader 缺失、重新打开验证，比较共享引用和实际持久化。

## 依赖外部包、定制渲染或组件边界的入口

不要把删除命名空间、替代外部算法、换 Shader 或补占位类型当作“只装依赖”。同一工具中的来源、入口、序列化和输出必须一起核验。

### 24　替换 Standard / 列 Lit · 不改｜只补原依赖；运行另批

[AutoCullStanderdAndLit.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoCullStanderdAndLit.cs)：ReplaceStandardToDiffuse:16–62　·　[溯源及哈希](Review/24.md)

- **原行为**：替换 Standard 为 SGAME/SGAME_Scene_01；导出 LitShaderPath.xlsx。
- **必要条件**：OfficeOpenXml / EPPlus、原项目 SGAME/SGAME_Scene_01 和 URP/Lit。
- **拟议与影响**：保留原映射和 LitShaderPath.xlsx 位置。不改成其他 Shader；缺目标资源时不运行。
- **验收用例**：在副本含 Standard、URP/Lit、其他材质各一份；比较替换清单、表格路径和其余材质。

### 27　GradientCreator · 不改｜只补原依赖优先；转码或删引用另批

[RampGeneratorTool.cs](StarsSource/Assets/Editor/RampGeneratorTool.cs)：ShowWindow:13、GradientListGUI:62、Save:160、Create:245；RampGeneratorData.cs:4–12　·　[溯源及哈希](Review/27.md)

- **原行为**：RampGeneratorData 供编辑、预览，编码 PNG 并保存。
- **必要条件**：DG.DemiEditor、RampGeneratorData、预览材质。
- **拟议与影响**：优先恢复兼容依赖。若证明引用未使用，移除 using 只能作为可选源码变化；非 UTF-8 数据脚本转码与 #21 同条件。
- **验收用例**：多渐变、不同尺寸、预览与取消，核 PNG 字节/像素、材质槽和数据资产重开值。

### 28　RampGenerator Inspector · 接线｜组件边界必须决定；原缺陷另批

[RampGeneratorEditor.cs](StarsSource/Assets/ArtWorkSpace/Script/RampGeneratorEditor.cs)：OnEnable:17、OnInspectorGUI:37–105；RampGenerator.cs:48 OnValidate、151 Update　·　[溯源及哈希](Review/28.md)

- **原行为**：多条渐变、材质预览与 PNG 输出。组件有 ExecuteInEditMode、Update、UnityEditor 引用。
- **必要条件**：原组件带 ExecuteInEditMode 与 UnityEditor 引用，需正确的程序集和场景引用。
- **拟议与影响**：先确定是否保留可挂载组件及编辑期更新。不可直接塞入 Editor-only 目录代替运行时组件。取消面板空路径和属性名大小写问题不顺手修。
- **验收用例**：在隔离场景挂载、重载、修改渐变、取消保存和正常输出；对比组件引用、预览、异常及 PNG。

### 34　代理模型生成 · 不改｜只补原依赖优先

[ProxyModelGenerator.cs](StarsSource/Assets/Editor/ConverConfig/AssetCheck/ProxyModelGenerator.cs)：OnGUI:283、SetUpModelData:360、CompleteModelData:392、GenerateProxyModels:610　·　[溯源及哈希](Review/34.md)

- **原行为**：手动简化和处理完成，写同名 .asset 前先删旧；3D 代理、可选 FBX 导出。
- **必要条件**：MeshSimplify、原本地 FBX Exporter、Autodesk FBX 4.2.1、ProxyModelGeneratorData。
- **拟议与影响**：保留 7% 初始值、用户压缩步骤、同名删除和 3D 入口；不把注释的 2D 入口启用。没有原 SDK 不替换简化算法。
- **验收用例**：单网格、不可读网格、同名输出、多选、导出选择；核拓扑、轴向、旧文件、父节点末子选区。

### 37　RefreshAirShadow · 不改｜补项目依赖；执行另批

[RefreshAirShadowTools.cs](StarsSource/Assets/Editor/TATool/RefreshAirShadowTools.cs)：RefreshAirShadow:12–41　·　[溯源及哈希](Review/37.md)

- **原行为**：逐个打开 /Res/Map 场景；满足条件时开启投影并应用根 Prefab。
- **必要条件**：CustomDirectionalShadow、/Res/Map、AirShadow 和同名根 Prefab。
- **拟议与影响**：不改场景筛选和 ApplyPrefabInstance。不替代成仅改渲染器而不保存。
- **验收用例**：有无 CustomDirectionalShadow、无 AirShadow、无同名根；在副本对照打开哪些场景、哪些覆盖被应用。

### 39　刷新地形材质颜色 · 不改｜补项目依赖

[SetTerrainMaterialColor.cs](StarsSource/Assets/Editor/TATool/SetTerrainMaterialColor.cs)：ExtractMaterials:11–57　·　[溯源及哈希](Review/39.md)

- **原行为**：Map、Terrain 与 TerrainLit_TArray 过滤后写四组向量，未主动标脏保存。
- **必要条件**：StylizedWater2 命名空间与原 SGame/Terrain/TerrainLit_TArray Shader。
- **拟议与影响**：保留名称和目录双重筛选以及原无主动保存行为。若删除未用引用或新增保存，需分别确认。
- **验收用例**：符合和不符合条件的四组颜色材质，对比向量与重启后状态，不以临时值代替落盘。

### 40　GrassColorMap Inspector · 接线｜Runtime 组件边界需明确

[GrassColorMapEditor.cs](StarsSource/Assets/Res/Shader/Code/Editor/GrassColorMapEditor.cs)：OnEnable:30、OnInspectorGUI:41、setMaterialUV:61、BoundsToUV:72；GrassColorMap.cs:13 OnEnable　·　[溯源及哈希](Review/40.md)

- **原行为**：读取地形范围与草地材质，按钮写 _ColorMapUV；组件 OnEnable 重建两个列表。
- **必要条件**：SgameGrass 组件、原材质槽、Terrain 或 MeshRenderer、组件引用。
- **拟议与影响**：数据组件与 Inspector 分程序集；不凭空生成旧资产关系。默认保留组件启用时重建列表，取消重置是另一次行为变化。
- **验收用例**：地形和网格混合、多材质、禁用重启，对比边界、_ColorMapUV 和列表重建结果。

### 41　StaticRendererCollection Inspector · 不改｜需定制渲染依赖

[StaticRendererCollectionEditor.cs](StarsSource/Assets/Scripts/Editor/StaticRendererCollectionEditor.cs)：OnInspectorGUI:8–21；StaticRendererCollection.cs:11 Collect、39 Clear、45/50 启停　·　[溯源及哈希](Review/41.md)

- **原行为**：按 Lod1_Stc 或 ShadowsOnly 过滤，向定制阴影管理器登记，停用时清空。
- **必要条件**：原 CustomShadowMgr、RendererData、带 ExecuteAlways 的组件与定制 URP。
- **拟议与影响**：本次核查未找到同名原管理器。不给现有 URP 降级、不用空实现、不改变启用即登记和禁用清空。
- **验收用例**：Lod1_Stc、ShadowsOnly、缺 MeshFilter、重复 Export、Clear、启停；核矩阵、材质引用和管理器登记数。

## 选择记录

可按编号及变化类别分别确认，例如只同意某几项路径兼容，不同意抽取、修错或改调度。未明确同意的部分保持当前状态。实施后需交付逐文件差异、同输入对照、例外与独立复核结果，不以编译成功代替行为验收。
