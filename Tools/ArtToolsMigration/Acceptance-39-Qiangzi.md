# 强子独立验收 #39：刷新地形材质 Color

**判定：真 Unity 隔离工程原菜单、三层过滤、四组向量及显式保存重读通过；原菜单本身没有落盘。**

- [固定 Stars 原版](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/TATool/SetTerrainMaterialColor.cs) 原 blob `593653f0b342f0b98e98919170d77a747045b7fd` → Project3D `Assets/Editor/ArtTools/SetTerrainMaterialColor.cs`（`92870c485bfcda7cd7fe8b63e06d331b10131a6f`）。独立按字节比对，确证只有未使用的 `using StylizedWater2;` 被删除；入口、方法和四组向量均无变更。
- 原入口：`自动化工具/TA工具/给所有Terrain材质刷新Color的数值`。不是选择页按钮；运行时从当前整个工程找材质。路径与材质名同时包含 Map、Terrain 且 Shader 名包含 `SGame/Terrain/TerrainLit_TArray` 才命中（目标 15–33 行）；将 `_Color0…3` 原样写入四个 `_DiffuseRemapScale0…3`（37–46 行），无颜色空间转换。第 49 行显式标脏被注释，函数没有 SaveAssets。
- 真实 Unity 2022.3.62f3c1 在单独临时项目，用合成测试 Shader 和四份临时材质，从已注册原菜单执行。退出 0，9 条断言通过：命中素材的四组不相同向量全部原样复制；路径、材质名、Shader 三个单独反例的值和 .mat 字节都不变。
- 命中材质执行后 Unity 变为 dirty，但 **.mat 字节与执行前一致**。由验收程序在临时工程显式保存并强制重导后，文件才改变，读回四组值正确。没有把验收程序的显式保存归功于原菜单。
- 样本不是 Stars 实际材质/Shader；原 Shader 显色效果、真实 Project3D 批改范围未运行。未碰用户工作中的 Editor、工程材质、源码或 Git。
