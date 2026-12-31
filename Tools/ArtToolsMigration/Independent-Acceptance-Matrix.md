# Stars 美术工具独立验收矩阵

固定原版：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。原源码、注释、菜单、目标代码差异、各项审批边界继续见 [42 项逐项独立对照](Qiangzi-Tool-Comparison.md) 与 [已有接入证据](Independent-Review.md)。此表只抬升经过复验的状态；未列狗子刚落盘而未移交的项不能算成已验。真实 Unity 指单独临时工程、同版本、读取真实 Unity 资产；替身不是实际资产验收。

| 编号／工具 | 当前独立验收状态 | 已验证或下一步 |
|---|---|---|
| 01 导入模型 | 归档；依赖/原 Prefab 往返尚缺 | [Odin/Animancer 独立标准](Acceptance-01-03-Dependencies-Qiangzi.md) |
| 02 导入动作 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 03 导入特效 | 整体归档，未放行；新资产 Odin-only 普通与继承输出通过，字典覆盖失败 | [真实隔离探针报告](Acceptance-03-Odin-Only-Qiangzi.md)；[依赖标准](Acceptance-01-03-Dependencies-Qiangzi.md)；旧资产和 Animancer 未验 |
| 04 导出所有模型动作库 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 05 导出所有特效路径 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 06 模型导入前处理 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 07 模型导入后处理 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 08 修复模型描边丢失 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 09 手动绑定挂点 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 10 蒙皮网格运动矢量 | 真实 Unity 隔离 Prefab 已通过 | [第 10 项：保存、重导、活动/未激活与对照](Acceptance-10-Qiangzi.md) |
| 11 提取选中目录动画 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 12 绑定特效离线 LOD | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 13 检查选中特效 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 14 检查所有特效 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 15 修复所有特效 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 16 定位贴图导入配置 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 17 按规则设置目录贴图 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 18 ASTC 与后缀规则 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 19 移除 Alpha 来源 | 真实 Unity 隔离 PNG 已通过 | [第 19 项](Acceptance-19-Qiangzi.md)，Alpha、meta、扩展大小写与原图不变 |
| 20 Normal / Default 切换 | 真实 Unity 隔离 PNG 两向通过；原工具存在非 TextureImporter 空引用 | [第 20 项](Acceptance-20-Qiangzi.md)，目录递归、保存与实证故障 |
| 21 Sprite Resize Tool | 真实 Unity 隔离 PNG 已通过 | [第 21 项：像素、写文件和 Read/Write 副作用](Acceptance-21-Qiangzi.md) |
| 22 贴图引用反查 | 真实 Unity 隔离查询两路、去重及漏报已验 | [第 22 项](Acceptance-22-Qiangzi.md)，未扫主项目全库 |
| 23 批量开启 GPU Instancing | 真 Unity 原菜单、保存后重导已验 | [第 23 项](Acceptance-23-Qiangzi.md)，Shader 无校验、带点目录越界、全局保存 |
| 24 替换 Standard 并列出 URP/Lit | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 25 FixChecker 查询 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 26 FixChecker 替换 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 27 GradientCreator | 真 Unity 菜单和渐变已验；保留源格式错配与取消风险 | [第 27 项](Acceptance-27-Qiangzi.md)，隔离写入 PNG magic，未点击原生 Save/Cancel |
| 28 RampGenerator Inspector | 真 Unity 渐变与 PNG 核心通过；原生对话框与预览未跑 | [第 28 项](Acceptance-28-Qiangzi.md)，空路径抛错无写入 |
| 29 处理浮点 Scale | 真 Unity 原菜单、选区和保存边界已验 | [第 29 项](Acceptance-29-Qiangzi.md)，不自动标脏或写盘，显式保存后重开 |
| 30 石头工具 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 31 树木工具 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 32 房子工具 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 33 关联草地 LOD | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 34 ProxyModelGenerator | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 35 光照贴图烘焙 | Project3D 接入、菜单登记和原字节已核；未运行 | [第 35 项真实验收计划](Acceptance-35-Plan-Qiangzi.md)，完成、启动失败、取消/手工恢复分别验 |
| 36 地形 Lightmap 导出 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 37 RefreshAirShadow | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 38 代理阴影 UnStatic | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 39 刷新地形材质 Color | 真 Unity 原菜单与三过滤、四向量、显式保存通过 | [第 39 项](Acceptance-39-Qiangzi.md)，原菜单不落盘 |
| 40 GrassColorMap Inspector | 真 Unity 隔离算法/材质显式保存通过；按钮未完整运行 | [第 40 项](Acceptance-40-Qiangzi.md)，原 Shader 和旧 Prefab GUID 未验 |
| 41 StaticRendererCollection Inspector | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |
| 42 渲染调试入口 | 归档静态；等接入后验收 | 不视为有 Project3D 入口或执行结果 |

不得在用户打开的 Project3D 运行全局保存、删除、覆盖或烘焙。此轮没有提交或推送，也没有触发 Project3D 生产资源写入。
