# #19 移除 Alpha 来源：独立实际验收

**通过所列隔离样本；不等于主项目全量运行。** Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963` 原 `Assets/Editor/ConverConfig/AssetCheck/AutoTextureSettingAlphaSourceNone.cs` 与 Project3D `Assets/Editor/ArtTools/AutoTextureSettingAlphaSourceNone.cs` 逐字节一致，Git blob `0b1b57b381debeeb97cf1dede33dddac6665732c`，SHA-256 `dc3a6ea4fddcb5f0f8383c43a25854527965d204d327414c473466dbb7ac942f`。

- 菜单 `自动化工具/AutoTextureSettingAlphaSourceNone`（23–28 行）只开窗口。按钮原处理 `ApplyChanges`（30–45 行）用大小写敏感的正则提取 Assets 内 png/jpg/jpeg/tga/bmp 文本路径，`ProcessTextures`（47–60 行）设 `alphaSource=None` 并 `SaveAndReimport`；不会把源图写成不透明。
- Unity 2022.3.62f3c1 单个隔离临时工程的实际 Editor 编译通过、调用真实按钮处理函数（不是 IMGUI 点击）、7 断言通过，批进程 exit 0。实测列出的 .png 导入像素 Alpha 32→255；`.meta` 无需测试额外保存即改变，强制重导后保持 None 与 Alpha 255。原 PNG 字节/GUID 未改。输入中同时列出的 .PNG 与没列出的 .png 原导入值、像素、meta 均不变。
- 不运行主项目菜单、不改源/资源、不刷新或保存主项目；未跑其他图像扩展/手输 UI/真实生产贴图。项目菜单注册证据沿用此前实际 Editor 记录，见 [接入复核](Independent-Review.md)。
