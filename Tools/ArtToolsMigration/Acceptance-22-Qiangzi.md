# #22 贴图引用反查：独立实际验收

**通过两个原查找分支、去重和漏报边界的小型隔离验收；不是全库依赖审计。** Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963` 原 `Assets/Editor/ConverConfig/AssetCheck/TextureReferenceViewerWindow .cs` 与 Project3D `Assets/Editor/ArtTools/TextureReferenceViewerWindow .cs` 逐字节一致（文件名都带空格），Git blob `6750c04b9df16f98faa037f83f4c9d39bbd2b002`，SHA-256 `44a6e5b55535c9bb292180f84a663df778a8f5bd01d616f74ae434ecb4f1c31b`。

- `自动化工具/Texture Reference Viewer` 原菜单开窗口（10–16 行）；选择 Texture2D 后，由查找按钮进入 `FindPrefabReferences`（24–26、50–91 行）。先扫 GameObject 资产的所有 Renderer（含未激活子节点）的 `sharedMaterials.mainTexture`（93–107 行）；再扫 `GetDependencies(path, false)` 且按所选图 GUID 匹配，去重。
- Unity 2022.3.62f3c1 隔离工程内用真实材质、Texture2D 与 Prefab，调用原 `FindPrefabReferences`（不点击 GUI）。10 断言通过，批进程 exit 0。实测只返回 3 个：未激活 Renderer 的材质主贴图（不是 Prefab 直接依赖）、无 Renderer 但有序列化直接贴图引用、两路都命中且只出现一次；无关 Prefab 及仅由材质非主纹理间接引用的 Prefab 均未返回。测试先用真实 Unity API 验证各依赖关系。查询前后样本目录的文件列表和全部字节不变。
- 原工具遍历全部项目资产路径，不限制扩展为 `.prefab`；不是所有递归引用，也不是材质所有贴图槽枚举。未跑真实 Project3D 全库、窗口交互、选择/定位结果按钮或大库性能；不修改源和生产资产。此前真实主项目已验证菜单注册并只开窗口，见 [接入复核](Independent-Review.md)。
