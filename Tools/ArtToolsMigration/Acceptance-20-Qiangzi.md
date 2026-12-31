# #20 Normal / Default 切换：独立实际验收

**通过 PNG 正常路径；实证原版对另一种可选 Texture 原有空引用故障。** Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963` 原 `Assets/Editor/ConverConfig/AssetCheck/ImageModifierTool.cs` 与 Project3D `Assets/Editor/ArtTools/ImageModifierTool.cs` 逐字节一致，Git blob `8ae8be93a92150822bd98abf35e10aedc0cfc101`，SHA-256 `d2b14e291e8c0d1e25b584e0d321c6a6e065e895ddcc1ebce491c6b51b461488`。

- 7、53 行两个菜单开同一个窗口；实际写入由 `ModifyImages`（33–51 行）/`ModifyImages1`（61–79 行）两个按钮触发。用 `Selection.GetFiltered(typeof(Texture), DeepAssets)` 递归选区；设 `TextureImporterType` 后 `ImportAsset`、最后做全局 `SaveAssets` 与 `Refresh`，因此不能用用户打开的 Project3D 做验证。
- Unity 2022.3.62f3c1 单个隔离临时工程中调用真实按钮函数（不是 IMGUI 点击）。9 断言通过，批进程 exit 0。选中的目录及下级两张 PNG 同步 Default→NormalMap，两份 `.meta` 当场改变且强制重导保持；再走 Default 后同样持久。目录外贴图、两个源 PNG 字节和 GUID 不变。
- 独立边界重现：用 `CreateAsset(new Texture2D(...))` 生成的 `.asset` 确实会进 Texture 选区，但不是 `TextureImporter`；Normal 按钮原函数第 43 行抛 `NullReferenceException`。Default 第 71 行同样无保护（本轮未单独触发），混选时已有改动可能部分生效。这是逐字相同的 Stars 原缺陷，不是 Project3D 新差异；本轮不擅自修改。实际 PNG 渲染观感、原生窗口点击及真实工程数据未验。
