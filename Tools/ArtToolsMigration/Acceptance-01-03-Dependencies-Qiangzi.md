# #01 / #03 免费依赖候选与独立验收标准

**结论：目前尚无已经通过验收的平替。** 候选必须保持原输入、输出、资产表示、流程和表现；编译、找到免费版或把组件改成空 Type 都不构成通过。

## 代码实际需要的契约

| 部分 | 固定 Stars 源证据 | 放行条件 |
|---|---|---|
| **编辑器 Odin（共享）** | `ExplorerWindow.cs` 整类是 `OdinMenuEditorWindow`，而 #01 ImportModel:841–1002 和 #03 ImportEffect:1114–1159 是静态生产菜单。窗口/旁支依赖和离线数据的 Prefab 序列化是两件事。 | [开源 Odin Serializer 的许可证](https://github.com/TeamSirenix/odin-serializer/blob/master/LICENSE) 是 Apache-2.0；它不是整套 Odin Inspector 窗口。若需要把两条生产链从窗口抽出，必须先确认该结构变化的范围，不实现或删除未批准的旁支，也不改原菜单与流程。 |
| **Odin 序列化（#01/#03 必需）** | `ModelOffLineData.cs:11–47` 通过 `ISupportsPrefabSerialization` 和 `UnitySerializationUtility` 将 `SerializationData` 写出/读回；保存 `Dictionary<string, Transform>`，按精确键取对象，`_ModelHeight` 默认 2。生产 `BindDummy:1336–1392` 清旧表后扫描原名、去重，有 Root 和 Top_D 才写高度，缺 Root 绑定模型根。运行时 `ViewAOI.cs:1901–1919` 按挂点名字使用这份数据。 | 用合法原版生成的同一组 Prefab/Variant，在隔离 Unity 重载原版资产（含已有序列化数据）及候选输出；槽名、同名选择、同一 Transform 引用、Root/Top_D/缺点、高度、组件引用/GUID、继承与覆盖结果一致。然后反向读候选输出或对照原资产格式；不会读原资产／改成新组件、列表格式或丢既有覆盖就不能按“仅平替”放行。官方也明确 [自定义序列化不会自然具备 Prefab 覆盖](https://github.com/TeamSirenix/odin-serializer#extending-the-serialization-of-unity-features)。 |
| **Animancer #01** | `ExplorerWindow.cs:905–916` 先加 Animator 和 **AnimancerExtend**，把 Animator 连到同一组件，再绑定、保存。`AnimancerExtend.cs:8–22` 派发 `PlayWwise("bank|event")`，坏输入记错并返回；`ViewModel.cs:127–141` 确实取/绑定 Extend、挂声音回调。`Assets/Plugins/Animancer/AnimancerComponent.cs:41–58,299–324,441–481` 表明 Animator 输出连接到实际 Playable，而不是纯数据字段。 | 同一输入角色导出的组件种类、Animator 引用与资产可读取性保持；在同一最小 runtime 和小型 Player 验证实际播放、工作中用于该角色的状态/过渡、停播/复用，以及有效无效 Wwise 事件和不重复派发。不能把 Extend 换基础类、只剩 Animator 或空组件。 |
| **Animancer #03** | `ExplorerWindow.cs:1138–1158` 已有目标跳过；新目标加 Animator 和**基础 AnimancerComponent**、设置 Animator 后才 BindDummy/保存；不由此入口注入 Extend/声音。 | 新／已有各一个输入，既有目标及 GUID 不动；新目标路径、Animator 和基础组件、挂点及高度同原版，播放和重载有效；临时实例清理，同一次操作顺序保持。不要随 #01 一起改用 Extend。 |
| **授权与候选** | Stars 检入的 `Assets/Plugins/Animancer/License.txt` 指明主插件受 Asset Store EULA 约束，检入源码本身不是可随意复制/再发的授权。作者的 [Animancer 官方功能表](https://kybernetik.com.au/animancer/docs/introduction/features) 表明 Lite 是免费候选，但若干功能编辑器可用、运行时有限制。 | 对照版本和合法使用范围，只在取得合规发行包/兼容版本后试验。不只在 Editor 看编译；Player/实际 clip 必须过关。是否选 OdinSerializer 或 Animancer Lite 尚未决定；不用占位组件、自造新资产格式或改生产流程蒙混。没可复用的真实旧 Prefab 对照时标“缺样本”，不称行为等价。 |

两条入口另核固定路径／原有跳过或删除分支、菜单、输出路径及临时资源清理。Stars 固定提交中没有可用的已检入 Prefab（该基线 `Assets` 的 .prefab 计数为 0），所以原资产往返尚缺授权样本。本轮只出验收要求，未安装包、未改生产源码或格式。
