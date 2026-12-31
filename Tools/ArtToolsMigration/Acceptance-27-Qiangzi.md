# #27 GradientCreator：独立实际验收

**原菜单和渐变已实测；原格式错配及取消路径风险保留，不把 GUI 保存算通过。** 基线 Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。两份基线 GBK 均通过严格 round-trip；逐行比较 Project3D `Assets/Editor/ArtTools` 的 UTF-8 接入结果：

| 文件 | Stars Git blob → 接入 Git blob | 具体差异 |
|---|---|---|
| `RampGeneratorTool.cs`（原 `Assets/Editor/RampGeneratorTool.cs`） | `10e078d6bf942faf589f8be29373ea0e09379d5c` → `612df92792a2d416b08a400e1c737fdaa764ef79` | 转码后只删除 `using DG.DemiEditor`，将原 `!path.IsNullOrEmpty()` 换为 `path != null && path.Trim().Length != 0`。Stars 自带 `Assets/Plugins/Demigiant/DemiLib/Core/Editor/DemiEditor.xml` 的该方法说明默认 trim；只用于记住非空对话框目录，不移除后续原输出分支。 |
| `RampGeneratorData.cs`（原 `Assets/Editor/RampGeneratorData.cs`） | `fa05dc00da7f6603893125b7071d87194df79c83` → `fa54ad9f0b52521ca0b82b43aed4688f553f59d4` | 只有转码；解码文本完全一致。 |

- Unity 2022.3.62f3c1 隔离工程，11 断言、进程 exit 0。真实 `Tools/GradientCreator` 菜单打开正确窗口。数据声明 `Data/RampGeneratorData` 与默认 name/宽/高 `Ramp/128/4` 保留；Popup 的 TGA/PNG/JPG 和默认 TGA 也实际核读。调用原 `Create`（244–274 行）得 4×8、Bilinear，验证首条在顶、每档 4 行、端点颜色和 Alpha。未操作材质预览或 IMGUI 保存。
- 原 `Save` 的分支在 201–209 行：**TGA→.tga，PNG 也→.tga，JPG→.jpg**。228–229 行统一 `EncodeToPNG` 后按该扩展名写磁盘。将真实原 `Create` 生成的像素在独立夹具中按这三个分支写入，各样本真正落盘并核读到 PNG magic。这是对原路径表达式和编码的受控验证；未点击 Save、未打开对话框、不是 GUI 端到端。
- 若原生 `SaveFolderPanel` 取消时返回空路径，最后写盘没有提前返回，字符串直接变成 `/<纹理名>.<扩展名>`。这里只演算并断言产物路径；没有触发取消、没有尝试根目录写入或更改权限。未跑主工程、真实材质预览、已有输出覆盖许可或原生交互。格式和取消是原缺陷，需另批修复，未改生产源码。原脚本重复 using 的 CS0105、旧 ObjectField 的 CS0618 仍在。
