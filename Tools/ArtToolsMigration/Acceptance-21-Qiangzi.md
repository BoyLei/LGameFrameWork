# 强子独立验收 #21：Sprite Resize Tool

**判定：原版语义保留，真实 Unity 隔离资产测试通过；保留并明确原版 Read/Write 副作用。**

- [Stars 固定源码](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Editor/ConverConfig/AssetCheck/SpriteResizeTool.cs)／Mac 档案原始 Git blob `31d560f923016d5e3b7d6d37982c5832b3550fbc`。接入路径 `Assets/Editor/ArtTools/SpriteResizeTool.cs`，Git blob `d259994f588648e7ce2a5db97ef37c34a8c86a31`、SHA-256 `d59616fd1d7c2bf05006dc89f37580d7b1de183298674b2fafbf479683733ccc`。原 GBK 严格解码所得 UTF-8 字节与接入件完全相等，可无损转回 GBK；无 BOM。字节差异仅转码，行号与语义不变。
- 入口是 `自动化工具/Sprite Resize Tool`（13–17 行）。对象字段选一张图，默认尺寸 128×128；居中或拉伸（54–66 行），按按钮才处理。原界面 28 行明确面向散图，不用于图集。154–188 行给两套像素规则；197–213 行写出、刷新及改入设置。没有固定配置表，也不修改源 PNG 字节。
- 验收用的是自制双色以上 2×2 RGBA PNG，不是 Stars 的实际美术成品。Unity 2022.3.62f3c1 独立临时工程编译、执行按钮实际方法，耗时约 18 秒，退出 0。七项断言通过：
  1. 初始源图读写已启用。
  2. 产物为同目录的 `Source_ReSize.png`，Unity 可导入，GUID 存在。
  3. 居中 4×4 保留源四个像素并用配置色填边。
  4. 原图读写被强制关闭，`.meta` 中的 `isReadable: 0` 已落盘。
  5. 拉伸 4×3 输出按 Unity 的双线性采样，不保原纵横比。
  6. 第二次写覆盖同名输出，输出 GUID 不变。
  7. 原图 PNG 内容和 GUID 均不变，但导入器 Read/Write 仍为关闭。
- 源码注释写“还原”，实际第 208 行固定写 false。此差异是 Stars 原版行为，不是此次转码错误。不在迁移中顺手修。没有点击现有 Project3D Editor 的菜单，没改任何真实资产；未测试奇数裁切边界、生产贴图平台覆盖或真实 SpriteAtlas。
