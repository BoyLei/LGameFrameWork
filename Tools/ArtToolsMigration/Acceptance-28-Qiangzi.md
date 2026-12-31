# 强子独立验收 #28：RampGenerator Inspector

**判定：源码接线、真实 Unity 渐变及 PNG 核心通过；保存对话框真实点击和预览按钮未跑。确认原版取消缺保护。**

- [Stars Inspector](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/ArtWorkSpace/Script/RampGeneratorEditor.cs) → `Assets/Editor/ArtTools/RampGeneratorEditor.cs`，原始 blob `82387b12a72b7dd83849c0756a8fd006ecb8af1d` 不变。[Stars 组件](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/ArtWorkSpace/Script/RampGenerator.cs) → `Assets/Game/Runtime/ArtTools/RampGenerator.cs`，blob `2446d0ec4b7436439c14d93326fed00fb95f7dc6` → `1ea4ec03a310328a8c5dc8594eba68371b68231a`，独立逐字节比对确认仅删一个未使用的 `using UnityEditor;`，保留 `ExecuteInEditMode` 与行为。
- 组件 Inspector 配渐变列表；原标签说列表顺序从上到下（Editor 28–33 行）。作者明确点存储才生成 PNG（80–89 行）；另一个按钮给目标材质 `_RampTexture` 做预览（93–99 行），不是持久化材质改动的入口。
- 真实 Unity 2022.3.62f3c1 隔离临时工程，退出 0，七条断言通过：能识别 CustomEditor 及读取两条渐变；使用 8×8 真纹理、Clamp；第一条渐变在上、第二条在下，alpha 保持；横向采样是 `x / rampTexSize`，末像素不到 t=1；将该原方法生成的纹理用同一个 Unity PNG 编码及文件写入 API 保存，重读 PNG 像素/尺寸符合预期；最后两项缺陷边界如下。
- **原版缺口实证**：Inspector 第 19 行查 `RampTexSize` 返回空，组件实际字段是 `rampTexSize`。没有为此迁移转名。保存第 87–88 行没判断空路径；[Unity SaveFilePanel 文档](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/EditorUtility.SaveFilePanel.html)说明取消会返回空字符串。隔离环境让同一 `File.WriteAllBytes` 接收空路径，确实抛出 `ArgumentException`，没有新增文件或覆写已生成样本。此证据不等于 headless 真实按了原生取消。减少渐变可能因控制列表不齐而越界，仍是静态风险未在 UI 重现。
- 没有在用户现用 Project3D Editor 打开 Inspector 或写资产，无原生保存对话框与预览交互验收。
