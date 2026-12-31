# 强子独立验收 #40：GrassColorMap

**判定：源码接线与原算法、真实材质显式保存/重开通过；完整 Inspector 按钮、真实 Stars Shader 表现、旧 Stars Prefab GUID 未验。**

- 目标 `Assets/Game/Runtime/ArtTools/GrassColorMap.cs`（blob `f1c81cfce0b1e69d42d7a1cc5a29d0b3b734b1e7`）和 `Assets/Editor/ArtTools/GrassColorMapEditor.cs`（blob `fc96602b405c388372569e30ff9c2ad02b18db5f`）均与固定 Stars 原字节一致：参考 `Assets/Res/Shader/Code/GrassColorMap.cs` 和 `Assets/Res/Shader/Code/Editor/GrassColorMapEditor.cs`。改变只在运行时组件和 Editor 文件的接线位置。
- 使用时在组件 Inspector 填地形对象及草材质列表，按 `Set Material UV`；原 Editor 第 46、52–69 行说的是设置草地材质采样地面颜色的世界坐标，不是生成颜色贴图。原 Shader `Assets/Res/Shader/Plant/SGAME_GrassNew02.shader:67,160` 定义并声明 `_ColorMapUV`；该 Shader 未作为这两份脚本一起迁移。
- 实际同版 Unity 2022.3.62f3c1 隔离临时工程编译、执行，退出 0。真实 Terrain、真实方体 MeshRenderer 和混合输入均使用**原** `GetTerrainBounds` / `BoundsToUV`，世界 XZ 区域聚合后以最大边正方化并保留中心。独立期望向量分别是 `(10,16,1/16,0)`、`(25,25,1/10,0)`、`(10,16.5,1/22,0)`，均命中。隔离场景保存重开后，编辑态中模型与材质列表仍存在；单独调用 Runtime `OnEnable` 的真实回调体会清空两表，是 Stars 原行为。
- 在提供 `_ColorMapUV` 的合成 Shader 上，真实 Material 的参数写入和显式保存重开通过，对照材质字节与参数不变。**此步骤为验收夹具用原算法结果调用真实 Unity 的同一 `Material.SetVector`**：无窗口批处理未进入 Inspector 按钮的 IMGUI，上下文外直接调原函数出空引用，不能归为正常按钮的功能错误，也不冒充按钮已跑。工具原函数未显式保存；探针设置后资产标脏，但显式保存前文件字节未变；只重导仍读到活动材质值，不能用作已落盘证据。加显式保存后已验证文件实际改变、重开读到新值。
- 没改任何真实资产，没在用户正在使用的 Project3D Editor 上挂组件或按按钮。旧 Stars Prefab 的 DLL/脚本 GUID 引用没有真实样本，且未验证画面端渲染。
