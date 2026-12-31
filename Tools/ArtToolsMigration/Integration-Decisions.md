# Stars 美术工具：接入状态与待确认变更

基线：BoyLei/Stars `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。目标：Project3D / Unity 2022.3.62f3c1。[项目入口与清单](../../Assets/Editor/ArtTools/MIGRATION-TODO.md) · [原始源码快照](StarsSource/)

## 如何判断接入程度

- 42 项共 36 个不同的 C# 文件。逐项链接指向首次核对回执，包含源路径、Git blob 和 SHA-256；历史回执中“云端待验”不代表当前状态。共享文件只算一次、只编一次。
- **仅原码**：原始字节已入项目根的隔离目录，不由 Unity 导入。**Editor 已编入**：已核验当前 Editor 程序集的源清单和类型，不代表在真实素材上验证过输出。**Editor 已落盘**：已通过隔离编译，并置于原有 Editor-only 程序集下，尚待真实编译核对。
- 实际接入的源文件未改算法、菜单、默认值、入口或原文件编码。原仓无对应 .meta；独立 Editor 工具沿用本项目的 LGame.Game.Editor 程序集引用，由 Unity 生成本项目 GUID。未擅自为运行时数据绑定替换 GUID。未调用批处理、保存资产或烘焙。
- 下表中“补原依赖/素材、恢复原目录、隔离对照”不需要重写业务逻辑。**抽取共享脚本、转码、删引用、改快捷键、改路径或过滤、修原版缺陷、改变保存/覆盖/错误处理、换数据模型**均尚未做，须逐条确认。整条导入与导出链的范围确定后，先用相同输入逐步对照，再按原有依赖调度；独立菜单不自动串联。
- 不将原项目源码、原版权声明或商业插件发布至公开仓库。此文记录实施侧现状及建议，不是独立验收结论。

## 同一脚本的共同决策

| 组 | 项目 | 原版组成与边界 |
|---|---|---|
| A | 01–05 | ExplorerWindow 同时有技能编辑、服务器操作等额外入口。依赖 Odin Inspector + Serializer、Animancer、Cinemachine、DemiEditor、LuaInterface、MessagePack、Newtonsoft.Json、AVProVideo、Recorder、定制 Timeline 轨道与语言等模块。建议只抽经确认的五条完整生产链及所需第一方组件，不删中间步骤。只安装两个插件无法恢复整窗。 |
| B | 06、07、17 | AutoAssetPost 会注册全局导入钩子。配置类用 Odin，原配置路径为 Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.asset，本机缺失。项目未见 ASSET_CHECKER 定义；该宏并不保护模型回调和导入后的贴图告警。 |
| C | 08、09、12、29–33、42 部分 | ResourcePreProcessing 同时注册快捷键、批处理和删除操作，含 AmplifyImpostors、Animancer、Perfect Culling、Stars 扩展与离线数据。不能只为一条菜单引入其他未确认动作。 |
| D | 13–15 | ParticleCheck 同时声明 UniTask 和 Unity Editor Coroutines。原版本分别为 2.3.1 和 1.0.0。检查、报告与批改是不同入口。 |
| E | 10、19、20、22、23、35 | 六个互相独立的 Editor 脚本，可保留原始字节和现有程序集。没有自动导入钩子。除 23 是菜单直改外，其余进入窗口后才操作。 |
| F | 18、25、26 | AutoTextureSettingForAstc 同时含删除缓存、音频、场景和 Prefab 的维护菜单；建议明确批准隔离这些维护命令后，再只接选定的美术入口。 |

## 逐项决策

| 编号 / 入口 | 组别与当前状态 | Stars 原始行为 | 所需条件或待确认差异 |
|---|---|---|---|
| [01](Review/01.md) 导入模型 | A · 仅原码 | 按 Prefab / Prefap 命名输出 Model 和 Model_LOD1，装配 AnimancerExtend、BindDummy；另有交互物。 | 补原插件、骨架与 ArtWorkSpace、Res 层级。先确认只抽生产链还是引入整个技能窗。替换为手工 Inspector 或数组会改变流程及存储，未采用。 |
| [02](Review/02.md) 导入动作 | A · 仅原码 | 从源 FBX 子片段与 .anim 提取，排除预览、覆盖并清临时片段。 | Windows 反斜杠筛选在 Mac 可能漏配；是否改用跨平台路径并保留大小写、重名和临时清理规则？ |
| [03](Review/03.md) 导入特效 | A · 仅原码 | 旧目标跳过；新目标装 Animator、AnimancerComponent 和自动挂点。 | 补 Effects/Prefabs/Roles、Res/Effects/Roles 及原依赖。不要用 #01 的 AnimancerExtend 或 #12 替代。 |
| [04](Review/04.md) 导出模型动作库 | A · 仅原码 | 源 FBX 文件名含 @，依 A_ 模型分组生成 AnimName.csv。 | 不依赖 #02 输出；确认是否按 Mac 分隔符识别同一层级，不擅自把单独 .anim 加入结果。 |
| [05](Review/05.md) 导出特效路径 | A · 仅原码 | 扫描 #03 产物，写 EffectPath.csv，重名保留首项。 | 先还原 #03 产物；确认 Mac 下反斜杠、Cm 路径处理及首项结果。 |
| [06](Review/06.md) 模型导入前处理 | B · 仅原码 | 名称含 $ 使用 Low，其余 Medium；自动改导入压缩。 | 启用前确认是否覆盖所有模型；限制目录或改手动属于行为变更。 |
| [07](Review/07.md) 模型导入后处理 | B · 仅原码 | 执行 FBX 处理，R_DP/R_WD 且非 @@@ 写平滑法线到 UV2、UV3。 | 与 #06 同钩子文件。确认原材质策略、命名过滤、现有 UV 覆盖范围；不可当作只读工具。 |
| [08](Review/08.md) 修复描边丢失 | C+B · 仅原码 | 搜索 R_WD、R_DP 模型并强制重导，依赖 #06/#07。 | 启用前先确定导入钩子范围。不要仅移菜单后宣称描边已能修复。 |
| [09](Review/09.md) 手动绑定挂点 | C · 仅原码 | 检查 Animancer 与 Root，登记 Odin 字典；缺 Root 报错，无生产高度写入。 | 与 #01 的 BindDummy 是不同入口。保留失败、重名语义；旧 ViewSocketMap 的便捷入口不能算本项。 |
| [10](Review/10.md) 蒙皮运动矢量 | E · Editor 已编入 | 输入路径后按 Apply Changes，关闭指定 Prefab 子节点蒙皮运动矢量并保存。 | 原样接入。未改 Prefab，待在副本对比隐藏子节点和持久化。 |
| [11](Review/11.md) 提取选中目录动作 | 独立 · 仅原码 | 所选 Roles/World 子目录递归扫描，临时生成后覆盖目标并删除临时片段。 | 缺原输入目录；反斜杠匹配在 Mac 有差异。先确认路径适配及覆盖范围，区别于 #02。 |
| [12](Review/12.md) 特效离线 LOD | C · 仅原码 | 把存在且未登记的 1/2/3 节点写入 FXLODOffLineData 并隐藏。 | 补 Odin、StarProjectDef 与运行时数据组件。确认数据绑定及引用，不改成多个 Prefab。 |
| [13](Review/13.md) 检查选中特效 | D · 仅原码 | 原版 !IsParticle 导致有粒子时跳过、无粒子时提前返回。 | 建议单独批准纠正条件后再验证确认/取消；这是修原缺陷，不能混入原样迁移。 |
| [14](Review/14.md) 检查所有特效 | D · 仅原码 | 协程批查常规 Prefab，跳过地图，覆盖并打开特效检查报告。 | 补包，确认目录与报告覆盖；不自动调用 #15。 |
| [15](Review/15.md) 修复所有特效 | D · 仅原码 | 循环粒子补预热，超限发射率的 constant 置 15，保存。 | 补包后确认批改范围，不把检查中的网格、材质项也改掉。 |
| [16](Review/16.md) 定位贴图导入配置 | 独立 · 仅原码 | 固定 GUID 0b1baf6b74e2a164f80c7793032326b5 选中配置资产。 | 项目无此 GUID；先取原配置及其 meta。若改为项目路径/GUID，须明确确认。 |
| [17](Review/17.md) 按规则设置贴图 | B · 仅原码 | 手动读路径配置；ASSET_CHECKER 另控按命名的自动分支。 | 缺原配置；不能把宏当总开关。确认是否保留独立的 DDS/PNG/JPG 导入后报错。 |
| [18](Review/18.md) ASTC 与后缀规则 | F · 仅原码 | 路径窗口和七个手动入口。_X 实调 _D；菜单不核后缀，窗口不主动开 Android override。 | 先确认隔离维护命令。改成调用 _X、校验后缀或启用 override 都是额外行为变化。 |
| [19](Review/19.md) 移除 Alpha 来源 | E · Editor 已编入 | 输入路径文本，Apply Changes 设 AlphaSource.None 并重导。 | 原样接入。未执行重导；不改为选区自动处理。 |
| [20](Review/20.md) Normal / Default 切换 | E · Editor 已编入 | 两个菜单打开同一窗口，按钮选择类型并按 DeepAssets 处理、保存。 | 原样接入。未执行批改。 |
| [21](Review/21.md) Sprite Resize Tool | 独立 · 仅原码 | 推荐尺寸、居中或拉伸，写同目录 _ReSize.png。 | 原文件非 UTF-8，需确认是否仅转码，先验证中文、像素、输出文件与导入设置；暂存原字节未改。 |
| [22](Review/22.md) 贴图引用反查 | E · Editor 已落盘，待实际编译回执 | 主贴图匹配和直接依赖 GUID 两路反查 GameObject 资产，选择并定位。 | 原样接入。保留 .cs 前空格；不重命名、不改成只看 .prefab。 |
| [23](Review/23.md) 勾选 GPU Instance | E · Editor 已编入 | 对目录递归查找材质；路径含点就取父目录，启用 Instancing、标脏并保存。 | 原样接入。单击即执行，无确认窗口。未点击；若要预览、确认、限定目录，须单独批准。 |
| [24](Review/24.md) 替换 Standard / 列 Lit | 独立 · 仅原码 | 替换 Standard 为 SGAME/SGAME_Scene_01；导出 LitShaderPath.xlsx。 | 补 EPPlus 与目标 Shader，确认扫描和替换范围。不得改用项目另一款 Shader。 |
| [25](Review/25.md) FixChecker 查询 | F · 仅原码 | 六个入口查材质、FBX、Shader 文本、Prefab、地图场景、UI。 | 打开场景、追加日志也有副作用。确认拆分入口及 Stars 路径，不能和替换自动串联。 |
| [26](Review/26.md) FixChecker 替换 | F · 仅原码 | 材质文件换 SGAME_Lit，Prefab 共享材质换 Pandavfx_v2.3_URP。 | 补两种 Shader。核实共享材质及原标脏对象；改保存对象或统一 Shader 都需确认。 |
| [27](Review/27.md) GradientCreator | 独立 · 仅原码 | RampGeneratorData 供编辑、预览，编码 PNG 并保存。 | 原脚本声明 DG.DemiEditor，数据类非 UTF-8。补兼容组件，或批准删除未用引用和仅转码；不与 #28 合并。 |
| [28](Review/28.md) RampGenerator Inspector | 独立 · 仅原码 | 多条渐变、材质预览与 PNG 输出。组件有 ExecuteInEditMode、Update、UnityEditor 引用。 | 确认组件与编辑器程序集边界。修属性名大小写或取消保存空路径都需另批。 |
| [29](Review/29.md) 处理浮点 Scale | C · 仅原码 | 本地缩放各轴用 Math.Round(value, 3)，精确中点取偶。 | 若先迁本项，需确认只抽独立方法与原快捷键；不改成逢五进一。 |
| [30](Review/30.md) 石头工具 | C · 仅原码 | 整理 LOD、按名称包含匹配复制到 Rock+、首子网格加裁剪组件。原对象仅标记。 | 补 PerfectCullingRebounder 与原层级；确认三菜单范围。不自动删旧、不串成一键。 |
| [31](Review/31.md) 树木工具 | C · 仅原码 | Tree- 按 Impostor 分级，匹配后复制到 Tree+、倒序删除旧对象。 | 需原层级及删除授权。原替换快捷键与 #32 冲突；改键或移除需确认。 |
| [32](Review/32.md) 房子工具 | C · 仅原码 | House- 使用自己的阈值分级，复制到 House+ 后倒序删除旧对象。 | 需原层级及删除授权。确认与 #31 冲突的快捷键，不能复用树木阈值。 |
| [33](Review/33.md) 关联草地 LOD | C · 仅原码 | 销毁层上的 MeshRenderer/MeshFilter，按序重绑 Renderer，重写阈值和尺寸。 | 确认节点结构、删除及快捷键，不擅自补缺层或跳过异常。 |
| [34](Review/34.md) 代理模型生成 | 独立 · 仅原码 | 手动简化和处理完成，写同名 .asset 前先删旧；3D 代理、可选 FBX 导出。 | 补 MeshSimplify、原本地 FBX Exporter 与 Autodesk FBX 4.2.1。确认覆盖范围，不启用注释掉的 2D。 |
| [35](Review/35.md) 光照贴图烘焙 | E · Editor 已编入 | 按钮临时改投影、异步烘焙，正常完成后恢复；中断另有按 Prefab 还原按钮。 | 原样接入。旧 Lightmapping.completed 有过时警告，不擅自换事件。未烘焙或恢复。 |
| [36](Review/36.md) 地形 Lightmap 导出 | 独立 · 仅原码 | 开窗后订阅场景绘制，按网格世界范围映射、翻转并写回 _WorldMapping.exr。 | 缺 Resources/Unlit_ExportWorldLightmap 材质及对应 Shader。确认补入原资产，索引越界修复另列。 |
| [37](Review/37.md) RefreshAirShadow | 独立 · 仅原码 | 逐个打开 /Res/Map 场景；满足条件时开启投影并应用根 Prefab。 | 缺 CustomDirectionalShadow 与地图。确认场景切换、Prefab 应用范围；不得静默批跑。 |
| [38](Review/38.md) 代理阴影 UnStatic | 独立 · 仅原码 | 按目录遍历 *_Pfb.prefab，改静态标志，按开关更新材质队列。 | 隔离编译已过。原黑名单混用反斜杠，Mac 可能漏过滤；目录也不存在。先确认路径兼容修复和批改范围。 |
| [39](Review/39.md) 刷新地形材质颜色 | 独立 · 仅原码 | Map、Terrain 与 TerrainLit_TArray 过滤后写四组向量，未主动标脏保存。 | 原代码引用 StylizedWater2，需原 Shader。删除引用、补保存都是单独变更，不默认执行。 |
| [40](Review/40.md) GrassColorMap Inspector | 独立 · 仅原码 | 读取地形范围与草地材质，按钮写 _ColorMapUV；组件 OnEnable 重建两个列表。 | 须确定 Runtime 组件落点、GUID 和材质引用。若需保留重启前列表，属于行为变更。 |
| [41](Review/41.md) StaticRendererCollection Inspector | 独立 · 仅原码 | 按 Lod1_Stc 或 ShadowsOnly 过滤，向定制阴影管理器登记，停用时清空。 | 依赖定制 URP 的 CustomShadowMgr、RendererData 与 ExecuteAlways。不能用空实现顶替或降级当前 URP。 |
| [42](Review/42.md) 渲染调试 | C+独立 · 仅原码 | Mipmap、SRP 实例化 StarOpt 预制体；去雾只关雾及屏幕震荡，无自动恢复。 | 缺两份调试预制体、UniRenderPipline 服务。建议诊断单独接入，恢复能力属新增行为。 |

## 验收与下一步

1. 用编号定位原提交、文件和 SHA-256；与 StarsSource 及已注册 Editor 文件分别比较，检查现有程序集、唯一 GUID、菜单和自动回调。不得将编译通过写成工具执行通过。
2. 只在授权的临时样本上对照相同输入、同名覆盖、缺失/失败、取消与清理、数据持久化。没有可核材料时保留未验证项，不自行构造替代产物。
3. 建议优先决定 A 组的迁移范围与原依赖，再分别决定 B/C/F 的自动化和写入边界。第 13、18、38 项的原版问题分别确认，不以“适配”为由直接修复。
