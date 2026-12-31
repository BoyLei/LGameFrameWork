# #03 Odin-only v2：新增组件的 Variant 与普通 Prefab 同路径重写

**独立结论：新加字典组件的 Variant 可落盘并重开；普通 Prefab 原位覆盖的两条回调异常已定位到真实保存阶段。旧 v1 继承组件字典覆盖失败仍有效；#03 整体未验、不放行。**

## 来源、步骤与边界

本次在 Mac 既有 Unity 2022.3.62f3c1 中，只为新复制的一次性夹具按顺序启动三个 Editor 进程：`AddedComponentProbe.PrepareAddedVariant` / `.PreparePlainRewrite` / `.VerifyReopened`，exit **0 / 0 / 0**，均读回对应凭证。与 [v1 的独立复验](Acceptance-03-Odin-Only-Qiangzi.md) 比较，199 个固定输入全部校验，仅替换 Editor 探针和隔离标记；189 份 Odin 源、夹具 Runtime、依赖声明、许可原样。清单 SHA-256 `6fe11a64e8e2c3ef0c5a43d7b33950f6b3de8462fd52d0b16bd2a7d43706bff7`，Apache-2.0 [TeamSirenix 固定开源 commit](https://github.com/TeamSirenix/odin-serializer/commit/7ee60d869707b009bf68e8206ded5235d2e7bd88)。未运行安装脚本、Node 或主 Project3D Editor。

Stars 固定 `766727b6` 原 `ExplorerWindow.cs:1138–1155` 是实例化源 Prefab → 添加 Animator、基础 AnimancerComponent → BindDummy → 保存新目标 → 立即销毁临时实例。原 `BindDummy:1336–1345,1380–1392` 在源无离线组件时添加，否则修改既有字典，并标脏根。A 只复刻“新加挂点数据组件”和保存/销毁顺序，不执行完整绑点扫描、Animancer 或生产导出。

## A：源没有离线字典组件，新加组件的 Variant

**通过**：`addedComponentVariantPass=true`。`AddedComponentProbe.cs:98–137` 先确认源无字典组件，再添加 Animator 和测试数据组件、填四个真实 Transform 与高度、标脏根、`SaveAsPrefabAsset`，随即 `DestroyImmediate`，不等回调、不 Unpack、不手写 override、不额外保存。销毁后的实例 ID 查不到对象；完整三进程日志的 A 分支未见目标异常。第三个进程强制重导并读回（202–213 行）：确为原生 Variant，根组件各一个，Root、ArmA 右手、Foot、Top 四个引用均为期望节点，height=4。源 Prefab 字节、.meta、GUID 不变；生成 Variant 自己有不同 GUID。

**独立核 YAML（不是只看 bool）**：`m_SourcePrefab` 指到源真实 GUID `b468843da738540b9924336111dca284`，`m_AddedComponents` 指向 Animator `9033398233250175444` 和挂点数据组件 `28371196030292591`。后者的 `m_Script` 与本次试验脚本 meta 匹配；源 YAML 无对应组件或 Animator，目标数据包含四个字典键及 Unity 引用列表、`ModelHeight: 4`。原生 API `variantSourceMatchesByUnityApi=true`、`noDictionaryComponentSourceByUnityApi=true` 与 YAML 一致。两个 GUID 都只是临时样本，不是旧资产兼容证据。

## B：独立复现普通 Prefab 同路径重写

**输出通过，回调异常实证仍失败**：`plainRewriteOutputPass=true`。第三个进程实际重开时，同一测试资产 GUID 保持，文件字节变更，基准未改，右手指到 ArmB、`Deprecated` 被移除、`Added` 与 height=7.25 保存。B 与 A 不共用对象或 Prefab 来源。

`02-plain.log` 完整堆栈与事件采集双证确认 **2 条** `ArgumentNullException (unityObject)`，都在 `plain-same-path-SaveAsPrefabAsset`（`AddedComponentProbe.cs:170–171,304`），不是之后 `UnloadPrefabContents`、AssetDatabase flush 或重开：
1. `UnitySerializationUtility.SerializeUnityObject(...)` → `DictionaryFixture.OnBeforeSerialize`（原 Odin 源定位 1082，测试组件第 27 行）。
2. `UnitySerializationUtility.DeserializeUnityObject(...)` → `DictionaryFixture.OnAfterDeserialize`（原 Odin 1713、1404，测试组件第 22 行）。

两条栈均包含 Unity 原生 `PrefabUtility.SaveAsPrefabAsset_Internal`。没有把结果写成普通路径无错，也没有证明是哪个 Unity 内部对象或回调时机导致该异常、或它与 Variant 覆盖失败有因果。

## 保留结论与证据

- **新加组件、继承不改、修改继承的组件是三回事。** v1 的只继承 Variant 通过；修改已有组件的 Variant 字典覆盖失败（仍 ArmA 与旧键，原生高度可覆盖），v2 不重定义或重跑该路径。
- `oldAssetsAssessed=false`，旧 Stars Prefab 与旧脚本 GUID、旧 Odin payload、Odin Inspector、Animancer、完整自动导出与实际 Player 都未验。没有修改生产代码、原始 Stars、原探针、统一 TODO 或系统权限。
- 复核凭证 SHA-256：A `5772155f001e44b489cda5f3e375a45ae62d5c5a89bf9b31c155ec787dbf5257`；B `62ee4e4e2f2cb17c5e3b5d855b8f02864a8fd49c59bff073178ed41909d0a24b`；重开 `f9f3d24b114f3098c0870cf8c907e248c3346e721d4db93dad86e6f4ec479e9c`。B 完整日志 `5f1e2b4c1de688a09aeb9def238f9a678dd4ba64130afaab1c61cbb5920d73e2`。
