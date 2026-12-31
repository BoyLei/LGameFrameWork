# 强子独立验收 #10：蒙皮网格运动矢量

**结论：原码一致；真实 Unity 隔离工程的 Prefab 保存、重导及对照验收通过。**

## 用途、入口和实现

- 入口：`自动化工具/Skinned Mesh Motion Vectors Tool`。菜单只开窗；用户输入一行一个 Prefab 路径，点击 `Apply Changes` 才写资产。不是自动导入、不是选区驱动，不处理普通 MeshRenderer。用途是在指定 Prefab 上关闭蒙皮渲染器的运动矢量。本轮不推断帧率、TAA 或实际画面效果。
- [Stars 固定源码](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs) 与 Project3D `Assets/Editor/ArtTools/SkinnedMeshMotionVectorsTool.cs`、`Tools/ArtToolsMigration/StarsSource/Assets/Editor/ConverConfig/AssetCheck/SkinnedMeshMotionVectorsTool.cs` 的 Git blob 均为 `2e6707c3c08e17e313fc092242f842f53a4787f5`。11–26 行是入口和按钮，29–43 行提取路径，52–68 行加载 Prefab、包含未激活节点并写标志、标脏、保存和刷新。写法无改动；只是 Editor-only 程序集接线与 Project3D 新 GUID `567d17ac8c09f476b84e3b3fd276e3e8`。当前真实 Editor DLL 可找到该类。
- 没有独立配置表。固定 Stars 提交的 `Assets/` git tree 枚举得 0 份检入 Prefab；Project3D 跟踪的 Prefab 中也未命中 `m_SkinnedMotionVectors`。没有把代码或替身对象写成真实美术样本。

## 前轮替身验证（保留历史）

Mac 在 Project3D 外以 .NET 编译上述**完全未改的接入 C#**，用替身提供 Unity API，调用按钮实际委托的 `ApplyChanges`。退出码 0；六个定向断言通过：

1. 命中 Prefab 的活动/未激活子节点的 SkinnedMeshRenderer 都被关闭。
2. 不在输入里的同类 Renderer 保持原值。
3. 路径解析把三条 `Assets/….prefab` 候选交给加载，未把 Packages 路径当候选。
4. 加载不到的 Prefab 不标脏、不保存；能加载但没有蒙皮渲染器的 Prefab 仍标脏、调用保存和刷新。
5. 有效输入也会被写入 `Debug.LogError`，这是第 31 行原版日志，不代表处理失败。
6. 相同输入重跑仍调用保存和刷新；值保持关闭。

替身编译只报原版两个未使用字段（8–9 行，CS0169）。没有在真实 Project3D Editor 中调用菜单或按钮，没有改生产源码/资产，也没另开 Unity 或跑全量测试。测试后源码 Git blob 不变。

## 前轮没有在 Project3D 跑真实保存的原因

第 66 行不是仅保存指定 Prefab。Unity 2022.3 的 [AssetDatabase.SaveAssets 文档](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/AssetDatabase.SaveAssets.html)明示它会保存未保存的资产改动；第 67 行还执行全局 Refresh。即使只输入一个临时 Prefab，在正在使用的 Project3D Editor 里也可能把其他未保存资产一并落盘，因此没有触发该路径。替身只能证明调用顺序和字段赋值，**不能证明真正的 Prefab YAML、引用/GUID 或重载保持**。

安全补验：用独立临时 Unity 项目，放经确认的一个小型 SkinnedMeshRenderer Prefab（含已激活和未激活子节点）、一个非输入的对照 Prefab。只对指定临时路径点击原菜单 Apply，重载检查两子节点字段和对照文件哈希；不在当前工作 Editor 跑。若以后希望只保存明确指定资产、去掉正常输入的错误级日志或跳过无变化保存，这些都属于原版行为更改，应单独批准。

## 追加：真实 Unity 隔离工程落盘验收

使用与 Project3D 相同的 Unity 2022.3.62f3c1，独立临时工程内只复制原字节工具及验收脚本。由真实 Unity 调用按钮委托的 `ApplyChanges`，不向用户正在打开的 Project3D 发菜单／保存指令。初始目标和对照 Prefab 均含活动与未激活的 SkinnedMeshRenderer，标志均为 true。退出码 0，六个真实 Unity 断言通过：

- 两个 Prefab 的初始标志均为 true。
- 目标 Prefab 文件发生实际落盘。
- 强制重导并重新打开后，目标的活动及未激活子节点均为 false。
- 非输入对照的文件字节及两个标志未变。
- 两份 Prefab 的 GUID 保持不变。
- 同一输入重复执行，重载后仍为 false。

这轮补验替代上文的“真实保存未验”结论。仅证明该隔离夹具的序列化与重读，不证明线上渲染效果，不改变“不得对当前工作 Editor 全局保存”的边界。未改业务源码或生产资产。
