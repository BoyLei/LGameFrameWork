# #35 LightMapBaker：真实用例计划（未运行）

当前只验源码和已有集成证据：Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963:Assets/Editor/TATool/LightMapBaker.cs` 与 Project3D `Assets/Editor/ArtTools/LightMapBaker.cs` 当轮 `git show | cmp` 逐字节相同，原始 Git blob `ae32ea906f74cfe9092a7eed37011b8b5baa407a`、SHA-256 `3a3b0b52ffc20292fc23aeab15bf894edceb6f43f7d9663a8f7539e05d8a068c`。此前真实 Project3D 菜单已登记；108、125 行 `Lightmapping.completed` 是原 CS0618。**本轮没有开该窗口、运行该项 Unity、烘焙或调用还原。**

## 先证边界，再实跑

| 场景 | 最小真实夹具及观测 | 判断 |
|---|---|---|
| 正常结束 | 同版临时 Unity 2022.3.62f3c1；小型可烘焙地面/方块，点光球距边界、旋转矩形灯投影边界、仅受一灯、两灯重叠；真实 Renderer 原为 Off、TwoSided、On。同测不匹配的远处物体、`_Shadow`、Inactive、Directional。独立内存记录实例初态。调用原 `BakeLightmap`，在首次原生完成前后取样状态，检查 LightingData/Lightmap 只写到测试工程。 | 原 33–105 行按物体原点判定；矩形仅测两个投影分量，不按真实遮挡和距离；重叠允许同物体多次放进列表，但单个对象只有一份初态。真正运行中命中项临时 On；确认实际完成事件后恢复到各自初值，未命中项不变。有回调但没有任何有效烘焙产物时，不把它写成完整烘焙通过。 |
| 无法开始 | 只在可逆隔离项目中设置明确禁止启动条件（如非 OnDemand 工作流，先确认不是已自动开始），记录警告、`isRunning`、订阅/Renderer 改动。 | 原 108–109 行先改对象、注册完成事件，忽略 `BakeAsync` 的 bool；可能留 On 或遗留订阅，仍待真实复验。不接受“运行没开始所以什么也没变”的猜测。[Unity 2022.3 BakeAsync 合约](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Lightmapping.BakeAsync.html) |
| 取消和手动恢复 | 从干净副本单跑。观察真 `isRunning` 才发 [Unity 2022.3 Cancel](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Lightmapping.Cancel.html)，分别记录旧完成事件、对象是否保留 On 与是否写了 LightingData；可再调用原 130–164 行 `RestoreShadowCastSettings`。用源 Prefab Off、实例有 TwoSided override、另有非 Prefab Scene 对象，以及 Renderer 数量/同序名字不匹配的实例；比较场景状态与测试 Prefab 字节。 | 手动入口从原始 Prefab 的 `m_CastShadows` 按 Renderer 个数和同序名称写回场景对象，不是 Bake 前快照恢复，不保证保留 override，不补非 Prefab；也不清理已生成输出或声称恢复全工程。原生完成事件在取消时是否触发，必须实测。 |

## 禁止与退出

- 仍仅一只隔离 Unity，ProjectPath 校验必须在本机临时目录并具备专用哨兵；临时场景、临时 LightingSettings 和生成资源都在夹具内。不得连主工程 Editor，复制真实场景或写入真实 Prefab、Project Settings、包、应用和权限。若无法确保 Lightmapper 和输出/缓存边界符合授权，就停在静态/夹具结果。
- 真烘焙另行约时间，使用默认 CPU 能力的微型场景和低采样/低分辨率，不切新的 GPU 或启动多个 Editor。设置很短的运行上限并在夹具内部尝试取消；不成功只终止所启动的那只隔离子进程。取消没有真实进入运行状态，则取消未验证。额外的并发 Bake、关闭窗口、正在烘焙时删对象/切换场景是后续的独立故障场景，不在首次运行塞进。
- 不模拟回调作为运行验收。以上是下一轮验收计划，尚无真实烘焙或恢复结果。本轮仍应将 #35 标为“已接入/菜单登记，未运行”。
