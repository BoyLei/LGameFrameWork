# #29 处理浮点 Scale：独立实际验收

**通过隔离场景的原菜单验收，但原版不自动保存，试验中也未标记场景脏。** Stars 固定 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963` 原 `Assets/Editor/ConverConfig/AssetCheck/ResourcePreProcessing.cs` 的原始 GBK Git blob `9489dfa506084424fd982604ee663f541a1739cf`；已核原始 GBK 严格往返，原第 237–254 行的菜单声明、完整方法及注释逐行等于 Project3D `Assets/Editor/ArtTools/ResourcePreProcessing.cs:8–25`。目标是抽取，不是共享大文件整体原样启用。接入 Git blob `4af86a9989f13cbcb049bab294a72dd8fed10c56`，SHA-256 `4ad6f74de099b1c64b579355570619b436794c2797643bb8add8724ac530688c`。

- 接入 Editor-only。真实 Unity TypeCache 只发现本类一个 `[MenuItem]`，`自动化工具/浮点数点高管/处理浮点数Scale`，声明 `#&C`、优先级 10；共享源的其它菜单未随此文件注册。真实 `ExecuteMenuItem` 调用成功，没模拟物理组合键、没试其它工具。
- Unity 2022.3.62f3c1，隔离临时场景 12 个断言、进程 exit 0。可多选；正负与接近 0 的 `localScale` 舍入 3 位；不递归修改未选父/子，各自 local position、local rotation 与父子关系不变。显式选中子节点才改该子，空选择无操作。缩放父会自然影响子世界变换，非这里额外写子节点。
- 原菜单运行后的场景文件与运行前逐字相同，且本例 `scene.isDirty=false`；直到测试脚本显式执行 `EditorSceneManager.SaveScene` 才落盘，并已重开核对。原 `SetDirty` 只是注释，不能依赖 Unity 一定提示保存；没做 Undo/热键操作测试。
- 原方法两个未用局部变量产生 CS0168；未改源、未保存/刷新主工程、不提交。
