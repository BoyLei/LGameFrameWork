# #23 批量开启 GPU Instancing：独立实际验收

**原菜单和序列化结果通过；源自 Stars 的越界扫描和全局保存副作用已实证。** Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963:Assets/Editor/AssetImporter/StarMaterialimporter.cs` 与 `Assets/Editor/ArtTools/StarMaterialimporter.cs` 当轮逐字节比对相同。Git blob `1ae4babe44035b0de2c8fd232ce7e1f1f0f65c4a`，SHA-256 `78e84c66b2e7d99002497ff25514a2d798224ef985e62e97f28b3a52dc10f010`。

- **正常路径**：Unity 2022.3.62f3c1 的隔离小工程，调用真实 `Assets/一键勾选GPU Instance`，15 条断言通过，进程 exit 0。选中一个 `.txt`，其父目录和深层子目录中的 3 个材质全部置 enableInstancing；`.mat` 由原菜单真正写盘，强制重导后重新获取也保持 true，GUID 不变。跟普通目录不同分支的干净材质完全不变。仅对隔离样本做重导/重新获取，没有另起 Editor 会话重开或跑渲染。
- **Shader 不校验**：两份样本 Shader 用真实 Unity `ShaderUtil.HasInstancing` 得 true/false，菜单仍对两种材质都改 flag 且持久化。源 28–37 行没有 Shader 检查；这只能证明序列化 flag，不证明实际 GPU Instancing 的 draw call。
- **带点的目录扩大范围**：源 24–27 行只检查路径字符串是否含 `.`，不检查是文件还是目录。选中 `Dotted.Folder` 实测连其未选同级目录的材质都会被修改并保存。此为 Stars 原行为。
- **空结果仍会全局保存，空选区例外**：源 19–23 行空选区先返回，外部已标脏材质文件未变化；选中无任何材质的有效目录时，源第 40 行照样全局 `AssetDatabase.SaveAssets()`，把另一路径已标脏材质的 renderQueue 修改写盘，而未勾选该材质的 Instancing。此为 Stars 原行为，不把本轮生产资产混入任何验证。
- 本轮没有写生产材质、刷新主 Editor、改源码或提交；两个暴露的原风险不在本轮修复。
