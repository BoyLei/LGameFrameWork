# #03 Odin-only 新资产探针：独立真实 Unity 复验

**结论：普通 Prefab 和只继承的 Variant 通过；用 Unity 原生 API 记录字典覆盖的 Variant 未通过。普通同路径重写输出正确，但准备日志有两条 Odin 回调异常，不是无异常的生产验收。#03 整体仍未放行。**

## 来源与隔离

- Stars 基线仍是 `766727b6a6fa3bf7d4b0fd86695895fe16dc7963`；这里仅验证狗子准备的 *新资产* 数据替代候选，不运行原 `ExplorerWindow.ImportEffect`。独立确认 [TeamSirenix 官方 commit 7ee60d8](https://github.com/TeamSirenix/odin-serializer/commit/7ee60d869707b009bf68e8206ded5235d2e7bd88) 与该提交的 [Apache-2.0 LICENSE](https://raw.githubusercontent.com/TeamSirenix/odin-serializer/7ee60d869707b009bf68e8206ded5235d2e7bd88/LICENSE)。官方归档 SHA-256 `2cafd144636973fc7ca2736363f021054fe1eda23e4dedd73d1e669efc6e4f91`；本地许可原字节、3 个固定 Git blob、全部 189 份 C# 与归档逐一匹配，临时工程 199 个 manifest 文件全部验过且无 symlink、未知文件或预生成 Prefab。
- 读完 `EditorProbe.cs`、`DictionaryFixture.cs`、asmdefs 与 manifest，检查导入初始化和 AOT 方法的边界。只在一次性临时副本，用已安装 Unity 2022.3.62f3c1 顺序启动两只批进程：`EditorProbe.Prepare` exit 0 并有 `FX03_ODIN_PREPARED`，前一只退出后才启动 `EditorProbe.Verify`，exit 0 并写正式结果。没有执行仓库安装/构建脚本，没有导入 Odin 商业包、Animancer，不改探针原件、Stars、主 Project3D 或系统权限。

## 分项结果

| 项目 | 判定 | 实际证据 |
|---|---|---|
| 普通 Prefab 字典/Transform 持久化 | 输出通过（9/9，另见日志异常） | 新 Prefab 二次 Unity 启动重导后，键集合、浮点高度、实际 Transform 对象身份一致；同名手部骨骼不是拿字符串冒充引用。 |
| 同路径覆写普通 Prefab | 输出通过（计入上述 9/9） | 原位删 `Deprecated`、加 `Added`、右手由 `Root/ArmA/HandWeapon_D_R` 換成 `Root/ArmB/HandWeapon_D_R`，高度 4→7.25；同路径 GUID 前后 `5cbb599bb0d35444eb182398267adac5`，资产文件字节变化，基准 Prefab 未变。只有本次新生成测试资产 GUID，不是旧 Stars GUID 兼容。 |
| Prefab Variant 继承 | `inheritedVariantPass=true` | Unity 返回原生 `PrefabAssetType.Variant`；重开后继承键、基准骨骼引用和高度正确。 |
| Prefab Variant 字典覆盖 | **`dictionaryOverridePass=false`** | 准备阶段能保存实际 Variant；`EditorUtility.SetDirty` + `PrefabUtility.RecordPrefabInstancePropertyModifications` 后，重开右手仍是 `Root/ArmA/HandWeapon_D_R`，键仍 `Deprecated,HandWeapon_D_R,Root`，没有 `Added`。失败原文为 `InvalidOperationException: FX03_ODIN_FAIL: Assets/ProbeGenerated/VariantOverride.prefab: dictionary key set differs`。真实 YAML 留下 `ModelHeight: 7.25` 的原生字段覆盖（第 55–62 行），但没有记录所期待的字典覆盖；不代表开源库在任何其它集成下都不能实现覆盖。 |
| 旧资产兼容与 #03 生产入口 | 未验 | `oldAssetsAssessed=false`；没有比对旧 Odin payload、旧 .meta/GUID、旧 Prefab/Variant、Odin Inspector 商业行为、不含 Animancer、未运行 #03 自动导出或 AOT/Player。 |

`Prepare` 日志另记录两条 `ArgumentNullException (unityObject)`，来自普通样本同路径保存调用（`EditorProbe.cs:80/261`），分别经过 Odin 样本组件的 `OnBeforeSerialize` 和 `OnAfterDeserialize`。输出重开仍通过，不忽略此错误，也**未证明它是 Variant 覆盖失败的原因**；未改实现或补自定义编辑器。

证据 SHA-256：`probe-prepare.json` `671672544c873631379f22734f9906d3893c93b63dc11b2e4558f9a198c54931`，`probe-result.json` `5542a5209c0864551b39cfd2e9c534f08c2a41e194008b4ec1c54d26cbd7059d`。普通样本同路径写前 `7e6daf6f7024e9074ad8983be939a7468ce0c7df523278cc66365dd131c030a7`、写后及重开 `4096b75e8e97ba1ab123916ea156b735b4ae129e83d1d0bea52f44f0e4b586a9`；基准保持 `4e5a47318d2207299640b166f422e15968e66bfee81c6321a3b28ae4637f2161`。原依赖和资产格式放行规则未改变，见 [#01/#03 依赖独立标准](Acceptance-01-03-Dependencies-Qiangzi.md)。
