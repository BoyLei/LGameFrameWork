# Stars 美术工具：Project3D Mac 独立验收

## 结论

- **42 项说明、36 份原始源码：Mac 实物已核。** 对照 Stars 固定提交 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`，36/36 的原始 Git blob 与 SHA-256 都符合已独立核过的基线。包括 GBK 原始字节与含空格的源文件名，不比较转码后的文本作为原始证据。
- 交付范围是 Project3D 的 `Tools/ArtToolsMigration/StarsSource/`，42 份分项说明在相邻 `Review/`。该目录不在 Unity 资产导入范围；对应原路径在当前 Project3D `Assets/` 下无文件。该批没有 asmdef/asmref；固定 Stars 提交也不含这 36 份源文件的原配 .meta，Mac 暂存无 .meta。不能声称 Unity 序列化 GUID 已保留、任何菜单已注册或程序集已编译。Project3D 现有 ViewSocketMapEditor/BindDummy 是独立实现，不计本批 42 项的启用。
- 这次不改迁移源码，不提交或推送，不启动 Unity、不运行菜单、批量写入或导出。下列「原样」只表示源码一致，「仅暂存」不等于功能验收。改动原实现、接入第三方程序集、改变 GUID 与触发破坏性批处理须分别确定范围。第 22 项作为优先可接入候选单独跟踪，不影响本轮源码交付结论。

## 验证方法与范围

本次对 Mac 实物逐文件计算原始 bytes 的 Git blob、SHA-256 与大小，并用同一固定提交的 git tree 和之前独立获取的 GitHub blobs/清单双向核对；复用既有逐项静态源码评审，不重跑全项目源码，去掉仅基于文件名的推测。静态验收通过；编译、Inspector、真实场景/Prefab、导入与性能均未运行。未做生产代码变更。来源链接中的行号在目标文件相同，可直接定位。

## 01 导入模型

- 源与 Mac 目标定位（以下行号两侧一致）：ExplorerWindow.cs:841–1002（ImportModel）；1336–1392（BindDummy）
- 用途／实现：递归筛角色目录的 Prefab/Prefap；实例化 → 添加 Animator 和 AnimancerExtend 并设置 Animator → BindDummy → 按 Ld0/Ld1 写 Model/Model_LOD1。场景交互物分支另扫三目录写 DynamicObstacle/cm，不走角色动画/绑点步骤。
- 原行为、限制与启用条件：Mac 路径分隔符不匹配（861）；三个交互物目录先 GetFiles 再清理（931–933、994–1001），缺目录时会中断。角色目标有源的变体才跳过，失去源的会删除（884–901），并非所有同名都跳过。缺共用的 CommonExtension.DeepFirstTransList；ModelOffLineData 需要 Odin，AnimancerExtend 还调用 SGF.Debuger；整窗引用 Odin、Cinemachine、DemiEditor、LuaInterface、Recorder 等。原样暂存不等于可编译。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：先决定路径修补/依赖接入，不能整窗启用。
- 文件：
  - [`Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`；Git blob `19729e72035fa76dedce1babf7bb93bbfe2dd0a3`。
  - [`Assets/Scripts/StarFramework/ThdPartExtend/AnimancerExtend.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarFramework/ThdPartExtend/AnimancerExtend.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarFramework/ThdPartExtend/AnimancerExtend.cs`；Git blob `cfbdb0f97742a122b75a0b171ed73db4f9695e87`。
  - [`Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`；Git blob `479775c90867269d7e8bd384638de78184a6a968`。

## 02 导入动作

- 源与 Mac 目标定位（以下行号两侧一致）：ExplorerWindow.cs:1004–1112
- 用途／实现：全量扫描角色目录的 FBX 子片段和独立 .anim，排除 __preview__Take 001，复制临时序列化片段至 Res/Animation/Roles，同名覆盖，删除临时文件后刷新。
- 原行为、限制与启用条件：1025、1076 的反斜杠判断在 Mac 会漏掉 `/Animation/`；复制失败后没有 finally 清除临时 .anim。与 #11 单独选目录的版本不同。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`；Git blob `19729e72035fa76dedce1babf7bb93bbfe2dd0a3`。

## 03 导入特效

- 源与 Mac 目标定位（以下行号两侧一致）：ExplorerWindow.cs:1114–1159, 1336–1393；CommonExtension.cs:178–189,212–282；ModelOffLineData.cs:31–48
- 用途／实现：复用 #1 的生产绑定：Effects/Prefabs/Roles → Res/Effects/Roles；已有目标跳过，新目标添加 Animator 和 AnimancerComponent（不是 AnimancerExtend），执行 BindDummy，保存后清理临时实例并刷新。生产查找扩展与 Odin 数据组件一并就位；独立 FX LOD 不在此链。
- 原行为、限制与启用条件：1114–1159 已有目标跳过；新实例用 AnimancerComponent 而非 AnimancerExtend。和 #1 共用挂点算法，需三份文件；当前 Mac 缺 CommonExtension；这两项存在跨项共享。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`；Git blob `19729e72035fa76dedce1babf7bb93bbfe2dd0a3`。
  - [`Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`；Git blob `479775c90867269d7e8bd384638de78184a6a968`。
  - [`Assets/Scripts/StarGame/Utlis/CommonExtension.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/Utlis/CommonExtension.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/Utlis/CommonExtension.cs`；Git blob `1d10ff0ef1cf53eaf8fe68c5105bea4e68dd76ad`。

## 04 导出所有模型动作库

- 源与 Mac 目标定位（以下行号两侧一致）：ExplorerWindow.cs:1161–1243
- 用途／实现：独立入口：用户选择保存位置，从角色 Animation 的源 FBX 文件名筛选 A_模型@动作，按模型汇总写出 UTF-8 AnimName.csv。原版虽枚举 .anim，生成列表的循环使用 FBX，不依赖 #2 的产物。
- 原行为、限制与启用条件：1161–1243 主要从源 FBX 文件名派生 AnimName.csv，扫描到的 .anim 不作输入；不依赖 #2；反斜杠与取消空路径都有边界。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`；Git blob `19729e72035fa76dedce1babf7bb93bbfe2dd0a3`。

## 05 导出所有特效路径

- 源与 Mac 目标定位（以下行号两侧一致）：ExplorerWindow.cs:1244–1308
- 用途／实现：依赖 #3 的角色特效 Prefab。原版去除路径中反斜杠加 Cm 的片段后，取末二段的目录名作为键；目录重名保留首项。路径值另从原路径去文件名、转正斜杠，写出 EffectPath.csv。
- 原行为、限制与启用条件：1244–1308 依赖 #3 输出；按目录名同名取首。1265–1267 只按反斜杠分段，Mac 可能数组下标为 -1。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：macOS 路径归一化后再启用。
- 文件：
  - [`Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs`；Git blob `19729e72035fa76dedce1babf7bb93bbfe2dd0a3`。

## 06 模型导入前处理

- 源与 Mac 目标定位（以下行号两侧一致）：AutoAssetPost.cs:1252–1266
- 用途／实现：AssetPostprocessor 自动钩子：文件名含 $ 时 Low，否则 Medium，只在压缩设置不一致时赋值。同一脚本静态引用 TextureImporterSetting 和 Group，二者一并暂存供 #17 复用，不代表主动运行自动钩子。
- 原行为、限制与启用条件：1252–1266 对不带扩展名文件名：含 `$` 为 Low，否则 Medium，仅不同时赋值。两贴图设置类是同脚本旁支依赖，不是模型压缩必需。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`；Git blob `85214f4e788019c5b2bd8da16c2f5939dde7727a`。
  - [`Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs`；Git blob `003f59b44ec449b1817c326f19dc3816972f1d92`。
  - [`Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs`；Git blob `4c2c2c6b9b8a97adea4b79b8541c68eb18aa737e`。

## 07 模型导入后处理

- 源与 Mac 目标定位（以下行号两侧一致）：AutoAssetPost.cs:357–529,1154–1169
- 用途／实现：复用 #6。FBX 材质导入设为 None；R_DP / R_WD 且不含 @@@ 才进入平滑法线，计算切线空间结果并写 UV2、UV3。先搜 MeshFilter，零结果时才搜蒙皮网格。
- 原行为、限制与启用条件：357–529、1154–1169 实际没验证 .fbx 后缀；先设置材质 None 并可能重导，再按模型名筛平滑法线，覆盖 UV2/UV3。重名节点可抛错；有普通网格时不再搜蒙皮。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`；Git blob `85214f4e788019c5b2bd8da16c2f5939dde7727a`。

## 08 修复模型描边丢失

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:46–76；AutoAssetPost.cs:357–412
- 用途／实现：按 t:Model R_WD 和 t:Model R_DP 搜索，强制重导复用 #6、#7；只留源码，不会实际触发资产重导。
- 原行为、限制与启用条件：46–76 是全项目候选重导（FindAssets 两轮按 GUID 去重），并非选区。间接触发 #6/#7，先逐个样本验证。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。
  - [`Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`；Git blob `85214f4e788019c5b2bd8da16c2f5939dde7727a`。

## 09 手动绑定挂点

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:97–163
- 用途／实现：选中角色先检查 AnimancerComponent，再添加或复用 ModelOffLineData，清空字典后按该入口骨骼名称搜索。缺 Root 报错，重名有字典 Add 冲突风险，未写模型高度；不替换生产入口。
- 原行为、限制与启用条件：97–163 需要选中对象有 AnimancerComponent；缺 Root 前已清表，不算高度，和生产入口不同。不能把现有 ViewSocketMapInspector 算成等价。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。
  - [`Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs`；Git blob `479775c90867269d7e8bd384638de78184a6a968`。
  - [`Assets/Scripts/StarGame/Utlis/CommonExtension.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/Utlis/CommonExtension.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/Utlis/CommonExtension.cs`；Git blob `1d10ff0ef1cf53eaf8fe68c5105bea4e68dd76ad`。

## 10 Skinned Mesh Motion Vectors Tool

- 源与 Mac 目标定位（以下行号两侧一致）：SkinnedMeshMotionVectorsTool.cs:11–70
- 用途／实现：按文本输入逐行处理 Prefab 路径。查找包含未激活子节点的 SkinnedMeshRenderer，关闭 skinnedMotionVectors，标脏保存并刷新。独立命令，不自动加入角色导出。
- 原行为、限制与启用条件：11–70 路径匹配后包含未激活子节点；即使无需变更也 SaveAssets/Refresh，找不到 Prefab 静默跳过。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs`；Git blob `2e6707c3c08e17e313fc092242f842f53a4787f5`。

## 11 提取选中目录动画

- 源与 Mac 目标定位（以下行号两侧一致）：ExtractAnimation.cs:20–148
- 用途／实现：Assets → 动画 → 提取动画。只处理所选 ArtWorkSpace/Roles/World 子目录，保留相对目录至 Res/Animation/Roles。扫描 FBX 片段和单独 .anim，排除预览，覆盖同名并清理临时片段。与 #2 入口不同。
- 原行为、限制与启用条件：20–149 只看 activeObject，路径检查不验证真是目录；Mac `/` 被跳过，同名输出覆盖，临时文件不保证清理。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ExtractAnimation.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ExtractAnimation.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ExtractAnimation.cs`；Git blob `9b40b000adee46171939a3da4c8fe51ccc249a2a`。

## 12 绑定特效离线 LOD

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:217–232；FXLODOffLineData.cs:48–67
- 用途／实现：为所选对象添加或取用 FXLODOffLineData，依次登记 1、2、3 中存在且未登记的子节点并隐藏，标脏。不是 #3 中自动绑骨骼的生产入口。
- 原行为、限制与启用条件：217–228、48–67 只登记并隐藏新发现的 1/2/3 直接子节点。运行时以 3 个有效引用为条件，01/02/03 是旧数据兼容，并非工具输出。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。
  - [`Assets/Scripts/StarGame/OfflineData/FXLODOffLineData.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/OfflineData/FXLODOffLineData.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/OfflineData/FXLODOffLineData.cs`；Git blob `3f6c70f0711666bc800a29a6753ac3d24c876c00`。

## 13 检查选中特效

- 源与 Mac 目标定位（以下行号两侧一致）：ParticleCheck.cs:12–179
- 用途／实现：`CheckSelect` 决定是否进入 `CheckAsset(useModify: true)`；后者收集粒子预热、发射率、网格、材质与贴图，若用户确认，仅两项粒子设置可自动修正。
- 原行为、限制与启用条件：18–20 条件反了，正常选中含粒子对象跳过，无粒子对象 31–34 退出；不会弹确认框。要启用须先修入口，用户点确定后也只修预热与发射率。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：修正 `CheckSelect` 条件（`IsParticle` 为真才检查）；原版不可启用。
- 文件：
  - [`Assets/Editor/AssetsCheck/ParticleCheck.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetsCheck/ParticleCheck.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetsCheck/ParticleCheck.cs`；Git blob `38da10adef156e67a676508efb6401c0106326ec`。

## 14 检查所有特效

- 源与 Mac 目标定位（以下行号两侧一致）：ParticleCheck.cs:181–185、235–287
- 用途／实现：独立菜单以编辑器协程遍历候选特效，使用与 #13 一致的检查，输出项目根目录 特效检查报告.txt；原逻辑覆盖旧报告，不修改粒子。
- 原行为、限制与启用条件：检查候选普通 Prefab，不调用修复或资产保存；即使空结果也覆盖项目根旧报告。路径子串可能扫到非预期目录。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/AssetsCheck/ParticleCheck.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetsCheck/ParticleCheck.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetsCheck/ParticleCheck.cs`；Git blob `38da10adef156e67a676508efb6401c0106326ec`。

## 15 修复所有特效

- 源与 Mac 目标定位（以下行号两侧一致）：ParticleCheck.cs:153–179、187–233
- 用途／实现：独立批量改写入口。只开启循环粒子缺失的预热、把已启用的超限恒定发射率设为 15，标脏保存。不会修网格、材质或贴图。
- 原行为、限制与启用条件：独立菜单不读 #14 报告、不二次确认，所有命中项都标脏；constant 字段没检查实际发射模式，不应承诺只改 Constant 模式。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/AssetsCheck/ParticleCheck.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetsCheck/ParticleCheck.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetsCheck/ParticleCheck.cs`；Git blob `38da10adef156e67a676508efb6401c0106326ec`。

## 16 定位贴图导入配置

- 源与 Mac 目标定位（以下行号两侧一致）：AssetPicSettingTools.cs:6–13
- 用途／实现：按固定 GUID 定位配置资产并设置为当前选择；不批量修改贴图。复用第 6 项配置类。
- 原行为、限制与启用条件：原菜单仅通过固定 GUID 选配置；原路径的配置 .asset 与 .meta 不在固定提交，目标要明确配置来源；不写贴图。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/AssetPicSettingTools.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/AssetPicSettingTools.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/AssetPicSettingTools.cs`；Git blob `9f10a0cf88442f9538d69a20854754de5088c365`。
  - [`Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs`；Git blob `4c2c2c6b9b8a97adea4b79b8541c68eb18aa737e`。
  - [`Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs`；Git blob `003f59b44ec449b1817c326f19dc3816972f1d92`。

## 17 按规则设置目录贴图

- 源与 Mac 目标定位（以下行号两侧一致）：AutoAssetPost.cs:56–141、189–280、1239–1250
- 用途／实现：手动入口筛选所选目录的贴图并按路径配置处理；自动预处理按 ASSET_CHECKER 编译符号和后缀、目录分流。导入后对 DDS/PNG/JPG 有日志告警，不是禁止导入。
- 原行为、限制与启用条件：手动按配置最长深度匹配并逐张重导；宏 ASSET_CHECKER 的自动钩子是不同硬编码规则；无配置时手动入口空引用，后置日志不会阻止导入；`@@@` 的纹理会落入错误的 ModelImporter 访问。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：确定配置归属、宏范围，并移除/转移错误的 ModelImporter 分支。
- 文件：
  - [`Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/StarGame/ArtHelper/Editor/AutoAssetPost.cs`；Git blob `85214f4e788019c5b2bd8da16c2f5939dde7727a`。
  - [`Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSettingGroup.cs`；Git blob `4c2c2c6b9b8a97adea4b79b8541c68eb18aa737e`。
  - [`Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/TextureImporterSetting/TextureImporterSetting.cs`；Git blob `003f59b44ec449b1817c326f19dc3816972f1d92`。

## 18 ASTC 与后缀规则

- 源与 Mac 目标定位（以下行号两侧一致）：AutoTextureSettingForAstc.cs:104–196、323–645
- 用途／实现：独立路径窗口写 Android ASTC 6×6 选项，但不主动开启平台 override；7 条选中贴图菜单均不检查对应后缀。_A 是 8×8、上限 512，_M 依 Terr，_N 为线性法线，_D 为 sRGB，_SDM 和 _R 为线性。原版 _X 菜单在 511 行实际调用 ProcessTexturesD；516–556 行 ProcessTexturesX 的 Roles 分支未被该菜单调用。原码保留，启用前需确认处理方式；同文件有维护命令，禁止整份激活。
- 原行为、限制与启用条件：路径窗口不会主动开启 Android override；七个菜单不验证文件名。_X 实际误调 _D（511），角色分支代码没有调用；共享整文件有危险维护菜单，启用须隔离。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：修正 `_X` 调用并隔离危险维护菜单。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs`；Git blob `b8d0da298f3194bcb1ab36fb863c01085b9631b4`。

## 19 移除 Alpha 来源

- 源与 Mac 目标定位（以下行号两侧一致）：AutoTextureSettingAlphaSourceNone.cs:10–58
- 用途／实现：从窗口输入贴图路径，设导入器 Alpha Source 为 None 并重导。
- 原行为、限制与启用条件：五种小写扩展名、不去重，原本 None 也会逐张重导；只改导入配置，不改源图片字节。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingAlphaSourceNone.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingAlphaSourceNone.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingAlphaSourceNone.cs`；Git blob `0b1b57b381debeeb97cf1dede33dddac6665732c`。

## 20 Normal / Default 类型切换

- 源与 Mac 目标定位（以下行号两侧一致）：ImageModifierTool.cs:17–75
- 用途／实现：分别保留两个菜单，将选中的图片切为法线或普通纹理并重导。
- 原行为、限制与启用条件：两个菜单打开同一个窗；两个按钮才执行。递归选区，TextureImporter 为空无保护，同设置也重导。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ImageModifierTool.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ImageModifierTool.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ImageModifierTool.cs`；Git blob `8ae8be93a92150822bd98abf35e10aedc0cfc101`。

## 21 Sprite Resize Tool

- 源与 Mac 目标定位（以下行号两侧一致）：SpriteResizeTool.cs:1–222
- 用途／实现：单图/图集尺寸推荐；按居中或拉伸模式输出同目录带 _ReSize.png 后缀的图片，并保留导入器设置处理。
- 原行为、限制与启用条件：居中更小会裁切，更大填色；拉伸按宽高重采样。同名 _ReSize.png 直接覆盖，源导入器 isReadable 被强制 false；推荐算法不保证缩小 ≤5%。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/SpriteResizeTool.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/SpriteResizeTool.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/SpriteResizeTool.cs`；Git blob `31d560f923016d5e3b7d6d37982c5832b3550fbc`。

## 22 Texture Reference Viewer

- 源与 Mac 目标定位（以下行号两侧一致）：TextureReferenceViewerWindow .cs:24–104
- 用途／实现：扫描被加载为 GameObject 的资产，按材质主贴图与直接依赖的 GUID 两路反查；无严格 .prefab 后缀限制。源文件名在 .cs 前有空格，按原样保留。
- 原行为、限制与启用条件：含未激活 Renderer，仅比主贴图；第二遍查直接依赖 GUID，不查跨材质的间接依赖。无结果不得作为资产可删除依据。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。实际 Editor 接入未验：另有接入任务，等生产路径交付后单验。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/TextureReferenceViewerWindow .cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/TextureReferenceViewerWindow%20.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/TextureReferenceViewerWindow .cs`；Git blob `6750c04b9df16f98faa037f83f4c9d39bbd2b002`。

## 23 批量开启 GPU Instancing

- 源与 Mac 目标定位（以下行号两侧一致）：StarMaterialimporter.cs:16–40
- 用途／实现：按选中目录或所选文件父目录递归查找 Material，启用 Instancing、标脏和保存。
- 原行为、限制与启用条件：只取当前活动选中项；选文件会扫父目录。带点目录也可能被当文件，未检查 Shader 支持，两者须拆开验。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/AssetImporter/StarMaterialimporter.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/AssetImporter/StarMaterialimporter.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/AssetImporter/StarMaterialimporter.cs`；Git blob `1ae4babe44035b0de2c8fd232ce7e1f1f0f65c4a`。

## 24 替换 Standard 并列出 URP/Lit

- 源与 Mac 目标定位（以下行号两侧一致）：AutoCullStanderdAndLit.cs:10–62
- 用途／实现：按原项目映射把 Standard 改成 SGAME/SGAME_Scene_01，同时列出 URP/Lit 材质路径，保存 Excel。
- 原行为、限制与启用条件：全项目 .mat；Standard → SGAME/SGAME_Scene_01；Lit 写 Assets/LitShaderPath.xlsx 仍标脏。未核目标 Shader；需 EPPlus，不是纯报表。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/AutoCullStanderdAndLit.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/AutoCullStanderdAndLit.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoCullStanderdAndLit.cs`；Git blob `b18f4e2c3695e79e1448b208fadf68e8357f8391`。

## 25 FixChecker 查询

- 源与 Mac 目标定位（以下行号两侧一致）：AutoTextureSettingForAstc.cs:702–967
- 用途／实现：六个独立入口：目标材质、FBX 材质、Shader 文本、Prefab 材质、地图场景材质、UI 字体及图像引用。复用 #18，按原路径及关键字筛选。
- 原行为、限制与启用条件：六个查询入口；Prefab 追加 F:/PrefabMaterial.txt，地图分支会切场景且不恢复；UI 实为已加载对象查询，不是全库。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs`；Git blob `b8d0da298f3194bcb1ab36fb863c01085b9631b4`。

## 26 FixChecker 替换

- 源与 Mac 目标定位（以下行号两侧一致）：AutoTextureSettingForAstc.cs:969–1048
- 用途／实现：两个独立入口先查 Shader，不存在则记录错误并返回；只对匹配 targetShader 的材质操作。材质文件替换成 SGAME_Lit 并标脏材质；Prefab 遍历含隐藏节点的 Renderer，改共享材质为 Pandavfx_v2.3_URP，标脏的是 GameObject。两者均调用 SaveAssets 和 Refresh，实际持久化待查。
- 原行为、限制与启用条件：全项目两套替换：.mat → SGAME/Item/SGAME_Lit 并标脏材质；Prefab → VFX/Pandavfx_v2.3_URP 修改共享材质但只标脏对象；先执行会改变另一入口的命中和落盘范围。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingForAstc.cs`；Git blob `b8d0da298f3194bcb1ab36fb863c01085b9631b4`。

## 27 GradientCreator

- 源与 Mac 目标定位（以下行号两侧一致）：RampGeneratorTool.cs:1–245；RampGeneratorData.cs:4–12
- 用途／实现：编辑渐变、更新 _RampTexture 预览，写 PNG 并保存数据。包含独立的 Data/RampGeneratorData 资产创建类，不是 #28 的 Inspector。
- 原行为、限制与启用条件：TGA/PNG 选项都写 .tga、JPG 写 .jpg，但内容全是 PNG；取消仍会尝试根目录写入。保持预览，但若启用须修扩展名与取消分支。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：修取消与格式错配；不要带缺陷启用。
- 文件：
  - [`Assets/Editor/RampGeneratorTool.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/RampGeneratorTool.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/RampGeneratorTool.cs`；Git blob `10e078d6bf942faf589f8be29373ea0e09379d5c`。
  - [`Assets/Editor/RampGeneratorData.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/RampGeneratorData.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/RampGeneratorData.cs`；Git blob `fa05dc00da7f6603893125b7071d87194df79c83`。

## 28 RampGenerator Inspector

- 源与 Mac 目标定位（以下行号两侧一致）：RampGeneratorEditor.cs:17–105
- 用途／实现：根据多条渐变生成 Ramp，写 PNG 并可把结果交材质球预览。保留目标组件，不启用 ExecuteInEditMode。
- 原行为、限制与启用条件：组件原有 ExecuteInEditMode；取消保存不判空，新增渐变不加控制项、减少却同时删控制项；大小字段查找大小写也不一致但当前变量未用。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：校验取消、修列表一致性并核组件编辑态生命周期。
- 文件：
  - [`Assets/ArtWorkSpace/Script/RampGeneratorEditor.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/ArtWorkSpace/Script/RampGeneratorEditor.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/ArtWorkSpace/Script/RampGeneratorEditor.cs`；Git blob `82387b12a72b7dd83849c0756a8fd006ecb8af1d`。
  - [`Assets/ArtWorkSpace/Script/RampGenerator.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/ArtWorkSpace/Script/RampGenerator.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/ArtWorkSpace/Script/RampGenerator.cs`；Git blob `2446d0ec4b7436439c14d93326fed00fb95f7dc6`。

## 29 处理浮点 Scale

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:237–259
- 用途／实现：选中对象的 localScale 三轴各自从 float 转 double，Math.Round(value, 3) 再写回 float。默认精确中点取偶，不是逢五必进；位置、旋转不改。
- 原行为、限制与启用条件：仅选中对象 localScale 三轴取 3 位，中点取偶；不递归，不显式 Undo、标脏或保存。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。

## 30 石头工具

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:298–415、416–463、260–297
- 用途／实现：三个手动入口：非 LOD 层级和 LODGroup 整理；名称忽略大小写做包含匹配，复制到 Rock+ 并给旧对象追加 Done___，不自动删除；每个子组的首子网格加 PerfectCullingRebounder，setPer(0.5f)。
- 原行为、限制与启用条件：石头复制到 Rock+，旧对象仅追加 Done___，包括模板，不删除；裁剪只查每组首子节点是否有 MeshRenderer（参数 0.5）。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。

## 31 树木工具

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:533–757
- 用途／实现：整理 Tree- 层级，以 Impostor 名称区分远级，过渡阈值 0.20/0.19/0.0051。独立替换菜单忽略大小写做包含匹配，复制到 Tree+，倒序销毁标过 Done 的旧对象。与房子替换同用 #&[ 快捷键。
- 原行为、限制与启用条件：Tree- LOD 0.20/0.19/0.0051；不区分大小写名称包含匹配，复制 Tree+ 后 DestroyImmediate 旧对象（可能包含模板）。无确认或显式 Undo。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：删除入口不进入默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。

## 32 房子工具

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:758–976
- 用途／实现：整理 House- 层级，以 Impostor 名称区分远级，过渡阈值 0.11/0.10/0.0051。独立替换菜单忽略大小写做包含匹配，复制到 House+，倒序销毁标过 Done 的旧对象。与树木替换同用 #&[ 快捷键。
- 原行为、限制与启用条件：House- LOD 0.11/0.10/0.0051；选直接孩子会回到父组继续，树木会停。复制后删旧；共同声明 #&[ 快捷键；未设 GPU Instancing。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：删除入口不进入默认调度；解决快捷键冲突。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。

## 33 关联草地 LOD

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:464–531
- 用途／实现：对已有 LODGroup 的层销毁 MeshRenderer 和 MeshFilter，按序号把每层首个渲染器槽设为同序子节点 Renderer，前三级阈值 0.03/0.0275/0.0265，组尺寸设为 1。
- 原行为、限制与启用条件：既有 LODGroup 的子项原地删除两个旧组件，前三档 0.03/0.0275/0.0265；按索引重绑，第一个 Renderer 槽，缺孩子中途退出会留半改状态。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：预检后批改、明确 Undo。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。

## 34 ProxyModelGenerator

- 源与 Mac 目标定位（以下行号两侧一致）：ProxyModelGenerator.cs:265–347、360 起
- 用途／实现：模型简化（首次加 MeshSimplify 时设 7%，压缩由用户操作）→处理完成写 .asset，若同名先删除→3D 代理生成→可选 FBX 窗口，选择父节点最后一个孩子导出。2D 按钮在注释里。保留原配套静态数据类，不包含第三方 SDK。
- 原行为、限制与启用条件：2D 按钮注释，3D 写 Shadow；MeshSimplify 初始 7%，FBX 取父节点最后子项，需 Autodesk FBX/Unity FBX Exporter。可改原模型设置并删同名 .asset；已可读网格不会初始化 oldMeshPath。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ProxyModelGenerator.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ProxyModelGenerator.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ProxyModelGenerator.cs`；Git blob `e988e15820a94a62f626f1686d4f358ce3f37b62`。
  - [`Assets/DevTools/MeshToolEditor/ProxyModelGeneratorData.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/MeshToolEditor/ProxyModelGeneratorData.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/DevTools/MeshToolEditor/ProxyModelGeneratorData.cs`；Git blob `735cb102930647090da2368eed0e9d64fab1bfc8`。

## 35 光照贴图烘焙

- 源与 Mac 目标定位（以下行号两侧一致）：LightMapBaker.cs:21–157
- 用途／实现：仅对满足点光距离或矩形光投影范围的激活 Renderer（排除 _Shadow）记录投影模式，临时开启投影并异步烘焙，完成回调恢复。中断时有单独按钮，从 Prefab 来源恢复，不等同于恢复中断前的所有场景覆盖。
- 原行为、限制与启用条件：正常回调按快照恢复；手动恢复按 Prefab 源映射，覆盖实例覆盖且无从还原非 Prefab。未校验 BakeAsync 启动成功；重复开始会清空旧快照。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/TATool/LightMapBaker.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/TATool/LightMapBaker.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/TATool/LightMapBaker.cs`；Git blob `ae32ea906f74cfe9092a7eed37011b8b5baa407a`。

## 36 地形 Lightmap 导出

- 源与 Mac 目标定位（以下行号两侧一致）：Editor_TerrainLightmapToWorldBake.cs:15–185
- 用途／实现：取地形网格范围和光照贴图映射到世界空间，Bake 后 Export 垂直翻转，向原光照贴图同目录写 _WorldMapping.exr（ZIP 压缩），重新导入并选中。
- 原行为、限制与启用条件：世界 XZ 包围盒和本地转世界、Lightmap UV；垂直翻转后覆盖 _WorldMapping.exr；未拦负索引或 index == Length，依赖目标材质。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/TATool/Editor_TerrainLightmapToWorldBake.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/TATool/Editor_TerrainLightmapToWorldBake.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/TATool/Editor_TerrainLightmapToWorldBake.cs`；Git blob `e194616c07bde1b6013df2df96323ff94b7acf78`。

## 37 RefreshAirShadow

- 源与 Mac 目标定位（以下行号两侧一致）：RefreshAirShadowTools.cs:11–41
- 用途／实现：逐个打开路径含 /Res/Map 的场景，发现 CustomDirectionalShadow 且有 AirShadow 时，为其子 Renderer 开启投影，对与场景同名的根调用 ApplyPrefabInstance。
- 原行为、限制与启用条件：实开每个目标场景、开启 AirShadow 子 Renderer 投影，并自动 Apply 同名 Prefab 实例，可能连其他覆盖也一并应用；没验证有效根，未恢复场景。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/TATool/RefreshAirShadowTools.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/TATool/RefreshAirShadowTools.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/TATool/RefreshAirShadowTools.cs`；Git blob `35d375940b75b36a32dc80d174d55722088ea8ec`。

## 38 代理阴影 UnStatic

- 源与 Mac 目标定位（以下行号两侧一致）：SetShadowToUnStatic.cs:10–189
- 用途／实现：按输入目录（默认 ArtWorkSpace/Scenes）递归筛选 *_Pfb.prefab，对 _Shadow 且材质 Shader 匹配 SimpleShadowShader 的节点清除静态，非 _Shadow 的 Renderer 写五项标记，保存 Prefab。可选把四类场景 Shader 且 _Cutoff > 0 且启用 _ALPHACLIP 的材质队列调为 2450。
- 原行为、限制与启用条件：_Shadow + 指定 Shader 清静态，其余普通 Renderer 整体覆盖为五个 flags；可选 AlphaClip 队列 2450。Windows 混合反斜杠黑名单在 Mac 漏过滤。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。需批准：先规范化黑名单，确认影响范围。
- 文件：
  - [`Assets/Editor/TATool/SetShadowToUnStatic.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/TATool/SetShadowToUnStatic.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/TATool/SetShadowToUnStatic.cs`；Git blob `28e19f60d7709adb27b7b79d484a1ac1c77562e0`。

## 39 刷新地形材质 Color

- 源与 Mac 目标定位（以下行号两侧一致）：SetTerrainMaterialColor.cs:10–57
- 用途／实现：路径和材质名均含 Map、Terrain 且 Shader 包含 SGame/Terrain/TerrainLit_TArray 时，把四组 _Color0–3 写入对应的 _DiffuseRemapScale0–3。原版 SetDirty 被注释，未调用 SaveAssets。
- 原行为、限制与启用条件：选路径和名称均含 Map/Terrain、指定 Shader；四组向量直接复制而非颜色空间转换；没有显式保存/标脏；还有 StylizedWater2 引用。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/TATool/SetTerrainMaterialColor.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/TATool/SetTerrainMaterialColor.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/TATool/SetTerrainMaterialColor.cs`；Git blob `593653f0b342f0b98e98919170d77a747045b7fd`。

## 40 GrassColorMap Inspector

- 源与 Mac 目标定位（以下行号两侧一致）：GrassColorMapEditor.cs:13 起、GrassColorMap.cs:7–18
- 用途／实现：根据地形对象及草地材质列表，写地面颜色采样的世界空间 UV 参数。
- 原行为、限制与启用条件：按钮才写世界空间 _ColorMapUV，需实际草地材质与地形。组件 OnEnable 覆盖两个列表，非打开 Inspector 时触发；空地形无保护。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Res/Shader/Code/Editor/GrassColorMapEditor.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Res/Shader/Code/Editor/GrassColorMapEditor.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Res/Shader/Code/Editor/GrassColorMapEditor.cs`；Git blob `fc96602b405c388372569e30ff9c2ad02b18db5f`。
  - [`Assets/Res/Shader/Code/GrassColorMap.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Res/Shader/Code/GrassColorMap.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Res/Shader/Code/GrassColorMap.cs`；Git blob `f1c81cfce0b1e69d42d7a1cc5a29d0b3b734b1e7`。

## 41 StaticRendererCollection Inspector

- 源与 Mac 目标定位（以下行号两侧一致）：StaticRendererCollectionEditor.cs:8–21；StaticRendererCollection.cs:11–42
- 用途／实现：Inspector 的 Export 仅收集名称含 Lod1_Stc 或投影为 ShadowsOnly 且有 MeshFilter 的活动渲染器，记录网格、共享材质和矩阵。Clear 注销并清空；组件在 OnEnable 注册、OnDisable 清空。
- 原行为、限制与启用条件：Export 只向 CustomShadowMgr 注册不写文件；活动渲染器需 Lod1_Stc 或 ShadowsOnly 且 MeshFilter。ExecuteAlways 下启停也有副作用，重复 Export 没先注销。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Scripts/Editor/StaticRendererCollectionEditor.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/Editor/StaticRendererCollectionEditor.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/Editor/StaticRendererCollectionEditor.cs`；Git blob `68c945a01d7dd4a8db9b7feee7e037209f52f776`。
  - [`Assets/Scripts/Render/CustomShadow/StaticRendererCollection.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/Render/CustomShadow/StaticRendererCollection.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Scripts/Render/CustomShadow/StaticRendererCollection.cs`；Git blob `1252b175494cd6e44e6c093735e87ac37b24cc05`。

## 42 渲染调试入口

- 源与 Mac 目标定位（以下行号两侧一致）：ResourcePreProcessing.cs:78–96；ClearFog.cs:10–17
- 用途／实现：Mipmap、SRP 两个调试菜单加载可视化用 Prefab。去雾调用 CloseAllRenderPassFeature，原实现只关闭雾和屏幕震荡两项，并非全部 Render Feature，也不会自动恢复。仅供诊断，不纳入生产自动流程。
- 原行为、限制与启用条件：Mipmap/SRP 菜单实例化 StarOpt 可视化 Prefab。固定原服务 UniRenderPipline.cs:78–104 只关闭雾和屏幕震荡两项，未关闭所有 Render Feature，无自动恢复。
- 差异／判定：**原样，仅暂存**。源码字节无差异；没有进入 Unity。运行未验证，不进默认调度。
- 文件：
  - [`Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs`；Git blob `9489dfa506084424fd982604ee663f541a1739cf`。
  - [`Assets/Editor/ClearFog.cs`](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ClearFog.cs) → `Tools/ArtToolsMigration/StarsSource/Assets/Editor/ClearFog.cs`；Git blob `098fb6175be3cb6756e948c4d2a9610bd66d3fd7`。

## 下一轮

先独立核验第 22 项的实际 Editor 位置、asmref/asmdef 解析、.meta 唯一性、可用入口与范围；仅在已有 Unity Editor 可用并获准时做单个只读样本验证。其他工具逐项明确是否要保留原样、修正已报问题，或继续隔离。所有自动导入回调以及删除、替换、覆盖、强制重导不可由静态验收直接升级为默认启用。

## 附录：第 22 项实际接入后的独立复验

- 仅本项从隔离暂存进入 Project3D 的 `Assets/Editor/ArtTools/TextureReferenceViewerWindow .cs`（文件名的空格与原版一致）。与暂存件及固定 Stars 原文件逐字节一致：3,481 B，Git blob `6750c04b9df16f98faa037f83f4c9d39bbd2b002`，SHA-256 `44a6e5b55535c9bb292180f84a663df778a8f5bd01d616f74ae434ecb4f1c31b`。唯一源码差别为目标落点；方法行号保持不变。
- 同目录 `LGame.Game.Editor.asmref` 通过 GUID `a84bc28785ae48109f7c2414a2cb25f4` 唯一解析到 `Assets/Game/Editor/LGame.Game.Editor.asmdef`；只包含 Editor 平台。Unity 刷新后生成了脚本 MonoImporter .meta，GUID `b9af9036a2ce2415db3bc86f31e6028c` 在 Mac 的 Assets／Packages／LocalPackages 中仅有一处，不是 Stars 旧 GUID 的保留（三处源/暂存比对时未见源 .meta）。
- 实际 Unity 编辑器编译产物 `Library/ScriptAssemblies/LGame.Game.Editor.dll` 已更新，包含 `TextureReferenceViewerWindow` 类名及新路径；不只是 asmref 静态推断。入口声明在第 10 行：`自动化工具/Texture Reference Viewer`。第 50 行后由按钮发起两遍全库扫描，没有资产写入；本轮未点该按钮，未验证真实引用样本、漏报边界或耗时。
- **判定：第 22 项源码、Editor 导入、脚本 GUID 唯一和实际 Editor 编译通过；功能查询未运行。** 其余 41 项仍仅暂存。

### 第 22 项：Unity CLI 编译与菜单回执补记

阿飞在已打开的 Mac Unity Editor 上执行 CLI 重编译：退出码 0，错误 0，警告 0。随后执行 `editor invoke_menu --path '自动化工具/Texture Reference Viewer'`，成功回显该菜单路径。结合强子独立核实的原始 Git blob 一致、脚本 GUID 唯一和真实 Editor 程序集产物，第 22 项通过 **Editor 编译及菜单入口** 验收。没有点击窗口内的全库查询按钮；未验证真实资产引用结果或扫描耗时。

## 附录：第 10／19／20／35 项实际 Editor 接入后的独立复验

四项接入同一 `Assets/Editor/ArtTools/LGame.Game.Editor.asmref`，GUID `a84bc28785ae48109f7c2414a2cb25f4` 只有一处定义，对应 `Assets/Game/Editor/LGame.Game.Editor.asmdef`，仅 Editor。实际 Unity Editor DLL 更新为 26,112 B，四个类和源文件名均出现。阿飞统一执行 Unity CLI 重编译，退出码 0、错误 0；摘要警告值为 0，但 `warningsRead:false`，不视为完整读过警告日志。CLI 菜单列表确认以下五条路径全部已注册，只列出、不调用。

### 第 10 项：蒙皮网格运动矢量

- Stars `Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs` → Project3D `Assets/Editor/ArtTools/SkinnedMeshMotionVectorsTool.cs`，行号不变。原始 Git blob `2e6707c3c08e17e313fc092242f842f53a4787f5`，SHA-256 `755c01cdf696768e80efb2fda04a6be37d0584ce616824c3db37d46711a75a43`；Mac 文件与固定提交及暂存件逐字节一致。
- Unity 新脚本 GUID `567d17ac8c09f476b84e3b3fd276e3e8` 在 Assets／Packages／LocalPackages 中仅一处，固定 Stars 提交没有对应原始 .meta。新 Unity Editor DLL 含此类及源文件名。
- 入口与边界：第 11 行 `自动化工具/Skinned Mesh Motion Vectors Tool` 只打开窗口。点击 `Apply Changes` 才从输入匹配 Prefab 路径，遍历含未激活子节点的 `SkinnedMeshRenderer`，关闭运动矢量并标脏、保存、刷新；无效路径静默跳过，无变化也会保存（23、29–68 行）。无自动导入回调。
- 判定：源码、唯一 GUID 和实际 Editor 编译通过；所列菜单已注册，未执行菜单或窗口按钮，未做功能运行验收。

### 第 19 项：移除 Alpha 来源

- Stars `Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingAlphaSourceNone.cs` → Project3D `Assets/Editor/ArtTools/AutoTextureSettingAlphaSourceNone.cs`，行号不变。原始 Git blob `0b1b57b381debeeb97cf1dede33dddac6665732c`，SHA-256 `dc3a6ea4fddcb5f0f8383c43a25854527965d204d327414c473466dbb7ac942f`；Mac 文件与固定提交及暂存件逐字节一致。
- Unity 新脚本 GUID `c3c8aafeee0694c158ce575c726aff07` 在 Assets／Packages／LocalPackages 中仅一处，固定 Stars 提交没有对应原始 .meta。新 Unity Editor DLL 含此类及源文件名。
- 入口与边界：第 23 行 `自动化工具/AutoTextureSettingAlphaSourceNone` 只打开窗口。`Apply Changes` 才对匹配的 `Assets` 图片路径写 `TextureImporter.alphaSource = None` 并逐张重导，不改源图字节。小写后缀筛选、重复路径及已为 None 的项不会跳过（17、30–59 行）。无自动导入回调。
- 判定：源码、唯一 GUID 和实际 Editor 编译通过；所列菜单已注册，未执行菜单或窗口按钮，未做功能运行验收。

### 第 20 项：Normal / Default 类型切换

- Stars `Assets/Editor/ConverConfig/AssetCheck/ImageModifierTool.cs` → Project3D `Assets/Editor/ArtTools/ImageModifierTool.cs`，行号不变。原始 Git blob `8ae8be93a92150822bd98abf35e10aedc0cfc101`，SHA-256 `d2b14e291e8c0d1e25b584e0d321c6a6e065e895ddcc1ebce491c6b51b461488`；Mac 文件与固定提交及暂存件逐字节一致。
- Unity 新脚本 GUID `391075050dbed4ce2ac4450fa7505ded` 在 Assets／Packages／LocalPackages 中仅一处，固定 Stars 提交没有对应原始 .meta。新 Unity Editor DLL 含此类及源文件名。
- 入口与边界：第 7／53 行两个菜单 `自动化工具/贴图都修改成normal` 和 `自动化工具/贴图都修改成Default` 都只打开同一个窗口。按钮才递归处理选中的 Texture，写入 NormalMap 或 Default、逐张重导，再保存与刷新；未保护空 TextureImporter，也不跳过已是目标类型的贴图（18–29、33–49、61–77 行）。无自动导入回调。
- 判定：源码、唯一 GUID 和实际 Editor 编译通过；所列菜单已注册，未执行菜单或窗口按钮，未做功能运行验收。

### 第 35 项：光照贴图烘焙

- Stars `Assets/Editor/TATool/LightMapBaker.cs` → Project3D `Assets/Editor/ArtTools/LightMapBaker.cs`，行号不变。原始 Git blob `ae32ea906f74cfe9092a7eed37011b8b5baa407a`，SHA-256 `3a3b0b52ffc20292fc23aeab15bf894edceb6f43f7d9663a8f7539e05d8a068c`；Mac 文件与固定提交及暂存件逐字节一致。
- Unity 新脚本 GUID `8b0088d4b926042ad985f9afdf9be60b` 在 Assets／Packages／LocalPackages 中仅一处，固定 Stars 提交没有对应原始 .meta。新 Unity Editor DLL 含此类及源文件名。
- 入口与边界：第 11 行 `自动化工具/TA工具/光照贴图烘焙工具` 只打开窗口。`Bake Lightmap` 才记录受点光／矩形光影响的对象投影、改为 On、订阅完成回调并启动烘焙；正常完成后按快照恢复。单独恢复按钮按源 Prefab 覆盖、并不恢复中断前场景覆盖；重复烘焙会清掉旧快照，未验证启动失败或中断路径（21–29、33–127、130–163 行）。没有打开窗口即烘焙或自动导入行为。
- 判定：源码、唯一 GUID 和实际 Editor 编译通过；所列菜单已注册，未执行菜单或窗口按钮，未做功能运行验收。

### 第 23 项：GPU Instancing 实际 Editor 接入

- Stars `Assets/Editor/AssetImporter/StarMaterialimporter.cs` → Project3D `Assets/Editor/ArtTools/StarMaterialimporter.cs`。与固定提交和 Mac 暂存逐字节一致（2,218 B），Git blob `1ae4babe44035b0de2c8fd232ce7e1f1f0f65c4a`，SHA-256 `78e84c66b2e7d99002497ff25514a2d798224ef985e62e97f28b3a52dc10f010`。
- Unity 生成脚本 GUID `dc9227ae68cba4f76bab6478c187f758`，在 Assets／Packages／LocalPackages 唯一；固定 Stars 提交无原配 .meta。同目录 asmref 唯一解析到 Editor-only `LGame.Game.Editor`。
- 原入口 `Assets/一键勾选GPU Instance`（第 16–40 行）是直接写入命令，没有窗口或确认。只取当前活动选择；路径含点就按文件处理并改扫描父目录，可能把带点目录误判成文件。对命中的全目录材质设置 `enableInstancing`、标脏和统一保存，不检查 Shader 支持。没有启动或导入自动执行入口。
- 实际 Unity Editor DLL 更新为 26,624 B，已回读 `StarMaterialimporter` 类及新源文件路径。阿飞 CLI 重编译退出 0、编译错误 0、无第 23 项警告；菜单列表确认上述入口已注册，仅列出，没有执行。
- **判定：源码、GUID、实际 Editor 编译与菜单注册通过；未执行材质写入，未验证实际 GPU 合批。**

> 第 35 项警告补记：第二批编译摘要先前未完整读取警告（`warningsRead:false`）。后续真实 Unity 重编译实读到第 35 项原码使用 `Lightmapping.completed` 的两条 CS0618 弃用警告（第 108、125 行），并非第 23 项新增警告。四项 Editor 编译通过的结论不变，但不应把第二批记成无警告。
