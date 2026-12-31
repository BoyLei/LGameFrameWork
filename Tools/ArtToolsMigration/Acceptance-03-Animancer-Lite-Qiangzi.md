# #03 Animancer Lite 7.4.2：独立隔离 Editor / macOS Player 验收

**结论：官方 Lite 7.4.2 的基本 `AnimancerComponent.Animator` 引用和普通非 Legacy 片段，在同一 Unity 2022.3.62f3c1 的 Editor 与实际 macOS Player 均通过最小隔离验收。它不是对 Stars Pro 7.2 或 #03 完整迁移的放行。**

## 来源与运行边界

- Mac 上的官方 Kybernetik 原包 `Animancer Lite v7.4.2 (Unity 2022.2).unitypackage`，6,358,202 字节，独立 SHA-256 `8d05db47384bd399c142a028cb53201d1b2c1d4f93270f02c5aa8a86b537a148`。包内 Root `License.txt` 将 Animancer 本身置于 [Unity Asset Store EULA](https://unity.com/legal/as-terms)，不是开源许可；[作者公开的 v7.4.2 说明](https://kybernetik.com.au/animancer/docs/changes/animancer-v7-4/) 和[官方 Lite 下载页](https://kybernetik.itch.io/animancer-lite)用于来源交叉确认。没有登录、购买、接受新条款、公开或提交原包/DLL/Player。
- **没有把完整包导入。** 压缩包内 `Internal/Editor/ReadMe.cs:172–180,247–265` 会在初始化后为 ReadMe 发更新请求；`AnimancerReadMe.cs:108–173` 有版本不符交互；`FixProjectDefinition.cs:18–50` 自动修正项目文件。只在一次性临时项目手工选入官方文件原始字节和对应 .meta，不含这三件 Editor 工具、官方 ReadMe 资产和 Examples。保留官方 Runtime 源、两个 asmdef、独立 Editor/Player Lite DLL；第一次编译证明其余保留工具类引用 `ScriptableObjectEditor`，随后补进这一份被审阅的普通 Inspector 基类，原字节不改，编译通过。
- 静态查看两个托管 DLL 的程序集引用、成员和 IL：包内 Editor DLL 的 `OpenURL` 调用点来自 Inspector/工具标题的 GUI 帮助路径，未运行；留存源码没有上述更新请求/升级入口，本轮没有打开这些 GUI、下载资源或调用安装动作。只用已装 Unity 与已装 macOS Player 模块；未运行 Node、未连接主工程 Editor、未改项目、应用或系统权限。筛选结果只说明所测组件的路径，不是完整厂商包安装/合规审计。

## 已通过的实际用例

| 层级 | 执行和证据 |
|---|---|
| Prefab 保存、销毁、重开 | 测试源没有 Animator 或 AnimancerComponent。用官方 `AnimancerComponent.cs:40–58` 属性实际赋值给同一实例新添的 Animator，`SaveAsPrefabAsset` 到新 Variant，同步销毁源临时实例，退出进程。另启 Editor 强制重导；原生 API 确认 Variant 仍关联正确源、组件为新增；`SerializedObject._Animator` 与属性均指向那个 Animator，不靠播放前补引用。YAML 的 `m_SourcePrefab` 指源 GUID `411e6db02702b48618351cba8b75fc0b`，`m_AddedComponents` 分别列出 Animator 和 Animancer；Animancer 节点的 `_Animator` fileID `1061207071074552499` 与同一 Animator 一致。 |
| **Unity Editor 实际动画求值** | 已重开的 Variant 实例带真实 Animator，加载已保存的一秒非 Legacy Transform clip。调用 Lite `Play(clip)`，在状态 t=0.25、0.75 用公开 `Evaluate` 取值得真实骨骼 x=0.5、1.5（`FX03_LITE_EDITOR_PASS`，exit 0）。不是只编译/只找到 Playable。 |
| **实际 macOS Player** | 仅依赖已有 `StandaloneOSX` 模块构建一个临时场景，BuildReport Succeeded，0 errors、3 warnings，证据中至少两种 CS0618 提示原动画事件功能的 Lite/Pro 边界。构建产物核对加载的是原包 Player DLL 逐字节相同（SHA-256 `639bf8e39f0f28e494408599fb63af0b6f48553d14efba7893572f37b9a9d36d`），不同于 Editor 包 DLL（`88a8f056f4f206dcdcdadb31b19e6b37e8982632b2de5ac1742a8d1d924cff96`）。实际运行 `OSXPlayer` 二进制；从已构建资源实例化 Variant，同一 Animator 引用正确；使用默认时钟运行 `Play(clip)`，未手动 Evaluate，骨骼跟随移动至 x=0.5003、状态时间 0.2502，日志 `FX03_LITE_PLAYER_PASS`、进程 exit 0。 |

## 仍不放行的范围

Stars #03 生产链仍要求原固定 `766727b6:ExplorerWindow.cs:1138–1155` 的 Animator/基础 Animancer、BindDummy、目标已有跳过、路径和保存顺序成套验证。这里没有导入 Pro 7.2、AnimatorController/复杂混合/事件/其它平台，没有真实旧资产与 .meta/GUID，也没运行完整 #03。Odin 结论独立：[已有组件字典覆盖仍失败](Acceptance-03-Odin-Only-Qiangzi.md)，[新加组件 Variant 探针和普通同路径回调异常](Acceptance-03-Odin-V2-Qiangzi.md)也不能混为一个验收。主工程和总表未写，只有这份新增报告。

日志 SHA-256：准备 `9868fc901cd9ce559db3885622236c684a6fe79d49e1669a0a9619b4c34f79e8`；Editor `4a86dde270a7366cda6442d6a5e87b6fc483291203dfd189e99715685616b34c`；Build `93352394d5ca3b671950ed2b2cf02b924afe0c883b1393576d84e7d08b3552d9`；实际 Player `d50c691ca9333f000ee446a00628f1f92d2aa1e452a58fee671130590ce8c5d3`。
