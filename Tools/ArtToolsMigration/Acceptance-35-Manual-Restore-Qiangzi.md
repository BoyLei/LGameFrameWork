# #35 LightMapBaker：手动还原子用例独立验收

**局部通过：原手动入口在隔离真实 Unity 中按 Prefab 源恢复匹配的 Renderer。不是烘焙前场景回滚；真实烘焙、无法启动、取消和自动恢复都没跑。**

## 固定源码与实际入口

Stars `766727b6a6fa3bf7d4b0fd86695895fe16dc7963:Assets/Editor/TATool/LightMapBaker.cs` 与 Project3D `Assets/Editor/ArtTools/LightMapBaker.cs` 逐字节一致，Git blob `ae32ea906f74cfe9092a7eed37011b8b5baa407a`。隔离 Unity 2022.3.62f3c1 把此原文件原样编译入夹具，仅调用 27–29 行按钮对应的原 `LightmapBaker.RestoreShadowCastSettings()`（130–164 行）。不打开按钮 GUI、不走 `BakeLightmap()` 或 `Lightmapping.BakeAsync()`，仅查询前后 `Lightmapping.isRunning=false`。

## 同一最小隔离场景的真实结果

使用一个可删除的源 Prefab（根、子各一 Renderer）、其三个真实实例、一个独立场景对象。独立验收手工设置模拟中断后的状态，不执行烘焙。**16 条断言通过，进程 exit 0。**

| 样本 | 结果 |
|---|---|
| 有真实 override 的可匹配实例 | 根 Renderer 原场景 override `TwoSided`，模拟改成 `On`。手动入口使其变成源 Prefab 的 `Off`，不是早先场景值；子 Renderer 也回到对应源的 `ShadowsOnly`。 |
| 非 Prefab 场景对象 | 模拟前 `ShadowsOnly`、目前 `On`，还原后保持 `On`。无 Prefab 源时不处理。 |
| Renderer 数量不匹配 | 实例多一个 Renderer 时，实例根的这组匹配被跳过，根和新增 Renderer 保持 `On`；已存在的匹配子节点会作为独立 GameObject 再被遍历，仍可单独恢复至 `ShadowsOnly`。不是整棵实例一律跳过。 |
| 数量相等，同序 Renderer 名字不匹配 | 匹配的根还原，改名子节点保持 `On`，即使 Unity 证实它仍对应源 Prefab 的同一个真实子对象。是按同一数组下标和名字匹配，不会按原对象身份兜底。 |
| 保存与实际副作用 | 原入口改变场景内存中的匹配 Renderer 值，但调用前后的场景文件、源 Prefab 和 .meta 字节不变，也无新增/删除资产和烘焙输出。原日志称恢复了 5 个“Prefab instances”；夹具只有三个顶层实例，源码在 Renderer 数量相同就计当前 GameObject，不以实际改动数计数，可能包含子节点，不能用作成功实例数。 |

批日志 SHA-256 `06473a1b74ae14bcca79cc70f11ce75a6b274e1b2fd9a59dd4d3df2aa5485152`。这里只运行现装 Unity 的单个隔离临时项目；未连主 Project3D Editor、未改项目或 Stars 源码、真实资源、包或系统权限，未启动 Node。剩余流程见 [第 35 项真实验收计划](Acceptance-35-Plan-Qiangzi.md)，本轮没有改变整项验收结论。
