# Animancer：Stars 依赖、免费历史与授权渠道

**结论：没有核实到目前可免费合法取得、且能在 Unity 2022.3 Player 使用所需 Pro 功能的公开版本。**

**项目约定（Lei 已确认）：仅接 Animancer Pro，不用 Lite，也不换其他插件。** 若有人分享，先核实对方有权分享且授权覆盖 Project3D 的使用；个人学习用途不自动取得再分发许可。来源或授权无法核实，既不下载也不安装。本节仅谈公开领取途径；下文记录用户另行确认许可的本地 Pro 7.4.2 隔离验证。

## Stars 的依赖已证

固定基线 [BoyLei/Stars 766727b6](https://github.com/BoyLei/Stars/tree/766727b6a6fa3bf7d4b0fd86695895fe16dc7963)，从 Mac 本地 Git 对象读取，不使用 checkout 的 HEAD。Stars 编辑器为 2022.3.42f1c1，Project3D 为 2022.3.62f3c1。本文不重查其它动画系统，不做状态机或技能帧设计。

| 已核证据 | 含义 |
| --- | --- |
| [Animancer 程序集元数据](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Plugins/Animancer/Internal/Editor/AssemblyInfo.cs#L6-L11)、[插件内 ReadMe](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Plugins/Animancer/Internal/Editor/ReadMe.cs#L46-L60) | 是 **Animancer Pro 7.2**，两个名为 `Animancer.Lite.dll` 的 Git blob 各 3,584 字节；不能仅凭 DLL 名推断 Stars 使用 Lite。作者的[版本功能表](https://kybernetik.com.au/animancer-v7-4/docs/introduction/features)解释 Pro 包带 Lite 占位 DLL。 |
| [ViewVitalAnim.cs](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/ViewVitalAnim.cs#L16-L24)、[VitalState.cs](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/ViewState/VitalState.cs#L240-L334) | Stars 用 `Animancer.FSM.StateMachine<VitalState>.WithDefault`；播放端实际使用自定义淡入时长及模式、时间位置、速度与 `Events.OnEnd`，不是仅调用 `Play(clip)`。 |
| [角色模型装配](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/DevTools/SkillEditor/Editor/ExplorerWindow.cs#L904-L908)、[AnimancerExtend.cs](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Scripts/StarFramework/ThdPartExtend/AnimancerExtend.cs#L8-L22) | 角色资源工具装配 `AnimancerExtend`。Extend 是 Stars 自己的继承类，这里只扩展 Wwise 事件分发，不是另一个动画库。 |
| [Stars 插件许可](https://github.com/BoyLei/Stars/blob/766727b6a6fa3bf7d4b0fd86695895fe16dc7963/Assets/Plugins/Animancer/License.txt#L5-L9) | Animancer 采用 Asset Store EULA；Stars 私库里已有源码不构成新项目可复制的开源授权。 |

## 免费历史和作者授权渠道

| 渠道 | 核实结果 |
| --- | --- |
| 官方 GitHub、Gitee / GitLab 和社区线索 | [KybernetikGames/animancer](https://github.com/KybernetikGames/animancer) 是文档和问题跟踪，不是插件源码；[Releases](https://github.com/KybernetikGames/animancer/releases) 未列插件发行。在 Gitee、GitLab 的公开搜索结果中未核实到作者授权的 Pro 分支或再发布。第三方仓库公开或自行写 MIT，不等于 Animancer 文件获原作者授权。 |
| 早期历史版本 | [v1.0 初版记录](https://kybernetik.com.au/animancer-v7-4/docs/changes/animancer-v1-0)已区分 Pro 与 Lite；[作者 v1.1 公告](https://discussions.unity.com/t/animancer-v1-1-the-answer-to-all-your-animation-problems-well-some-of-them-at-least/703127/1)明确 Lite 免费、Pro 付费。[v1.3 变更](https://kybernetik.com.au/animancer/docs/changes/animancer-v1-3)明确 Pro 功能仅开放给 Lite 的 Editor，未开放给 Player。[v4.0 变更](https://kybernetik.com.au/animancer/docs/changes/animancer-v4-0/)和作者 beta 帖把通用 Animancer Events 和自定义结束时间列为 Pro；不能用更老的免费版补这些能力。 |
| Beta、赠码、已购旧版 | [作者的 beta 帖](https://discussions.unity.com/t/beta-animancer-v6-0-less-animator-controller-more-animator-control/768532)区分公开 Lite 和凭已购订单取得 Pro，也记录了 2020 年一次 Pro 免费抽奖；没有查到目前可领取的作者赠码或公开教育授权。[官方升级说明](https://kybernetik.com.au/animancer/docs/changes/animancer-v8-0/upgrade-guide/)说明已购用户可用购买凭证取回 v7.4，不是新用户零元领。 |
| 官方赠礼 | [Animancer Pro 的 itch.io 结账页](https://kybernetik.itch.io/animancer-pro/purchase)确有赠礼选项。朋友可以通过作者商店买一份送给使用者，而不是发自己买的安装包；也可接受作者直接提供的、适用于项目的明确授权。[作者发行页](https://kybernetik.itch.io/animancer-pro)将 Pro 列为受 [Unity Asset Store EULA](https://unity.com/legal/as-terms) 约束的 Extension Asset。自学不等于获得第三方安装包的使用授权。 |

## 不能把 Lite 或 Editor 演示算成 Pro 验收

- 官方 [7.4 淡入说明](https://kybernetik.com.au/animancer-v7-4/docs/manual/blending/fading/)和 [8.x 淡入说明](https://kybernetik.com.au/animancer/docs/manual/blending/fading/)一致：Lite Player 可硬切，也可用默认 0.25 秒淡入，不能给不同技能动作指定各自的非零融合时长。任意非零起播、运行时改速及自定义事件同样存在 Pro 限制（[7.4 速度与时间](https://kybernetik.com.au/animancer-v7-4/docs/introduction/mecanim-vs-animancer/comparison/speed-and-time)、[8.x 功能表](https://kybernetik.com.au/animancer/docs/introduction/features)）。
- **区分结束回调和自定义事件。** [7.4 End Events](https://kybernetik.com.au/animancer-v7-4/docs/manual/events/end/)确认 Lite 有默认结束回调，但自定义结束时间、Exit Events 在 Player 里是 Pro 功能；[8.x Events](https://kybernetik.com.au/animancer/docs/manual/events/)也确认基本 End Events 在 Lite 可用，片段中任意时刻的 Animancer Events 要 Pro。因此不能用“完全没有 OnEnd”排除 Lite，也不能用“有 OnEnd”推断被抢占的旧请求不会误结束新动作。
- [官方当前下载说明](https://kybernetik.com.au/animancer/docs/download/)列出 2022.3；[v8 升级说明](https://kybernetik.com.au/animancer/docs/changes/animancer-v8-0/upgrade-guide/)列明 v7.4 可在 2019 至 2023 使用，v8 自 2022.3 起。作者的兼容声明不等于 Stars 7.2 Pro 资源/API 可无改迁到 v8，也不等于我们已构建验证。既有 [独立 Lite 7.4.2 报告](../../Tools/ArtToolsMigration/Acceptance-03-Animancer-Lite-Qiangzi.md)仅实测 2022.3.62f3c1 的基础 Clip 与新 Variant 的引用，未覆盖 Pro 契约。

## 本地获授权的 7.4.2：缺失 GUID 已复验

- 根因：`Animancer.asmdef:3–5` 引用 `2c573e6b271651846a79655161004c5b`，它是 Unity 2022.3.62f3c1 **内置** `com.unity.2d.sprite@1.0.0` 的 `Editor/Unity.2D.Sprite.Editor.asmdef.meta:2`，不是 Pro 或 `Animancer.FSM` 遗失。Project3D 排查时尚未启用这个包；固定 Stars 7.2 的 asmdef 只有程序集名，不是替换 7.4.2 文件的依据。7.4.2 用包版本定义打开 `SpriteDataEditor.cs:9–43` 的编辑器分支，见[作者变更记录](https://kybernetik.com.au/animancer-v7-4/docs/changes/animancer-v7-4/)。
- **保留原包的最小修法**：在目标工程通过 Unity Package Manager 启用已随 Editor 提供的 `com.unity.2d.sprite@1.0.0`，不删 GUID、不改两个 Lite 占位件、不借用 Stars 的 .meta。隔离工程真 UPM 解析为 `BuiltIn`，AssetDatabase 的 GUID 路径正确，定义 `UNITY_2D_SPRITE` 和 Editor 编译引用生效；生成 `Animancer` 7.4.2.25 与 `Animancer.FSM`。
- 两份 `Animancer.Lite.dll` 彼此逐字节相同，也与固定 Stars 7.2 中的占位件同哈希；各 3,584 B，元数据为 `Animancer.Lite` 0.0.0.0、只有模块条目，无类型实现。隔离 Unity 的 PluginImporter 回读两者的 Any、Editor、macOS、Android、iOS 均关闭。实际 macOS Player 构建成功（0 错误，BuildReport 1 条警告），只含两个 Pro/配套程序集，不含 Lite 或 Sprite Editor。
- **真 macOS Player 定向通过**：Brake 从 0.4 秒即时成为新播放目标；0.06/0.18 秒两档融合在 30ms 的权重分别 0.500/0.167，模型位移 6/2；旧 Dash 在淡出时确实跨过正常结束（1.010 秒），旧回调 0 次，新 Pro 自定义事件及完成回调各 1 次，两组均成立。源 384 文件逐字节保持；仅隔离副本没复制会自动检查更新的厂商欢迎资源及其 .meta，所有源码与程序集保持原样。
- 这批隔离证据不等于 7.2 Pro 项目资产兼容；没有验证移动端运行、复杂融合、同片段重复抢占或 0 秒硬切。

## Project3D 已启用（仅本地）

- 经用户确认，在主 Editor 非 Play、未编译时通过官方 Unity Package Manager 添加 `com.unity.2d.sprite@1.0.0`。实际 UPM 为 BuiltIn；对比操作前的 manifest 和 lock，其他依赖条目未变。
- 将已验的 384 个厂商文件和原 Animancer 目录 .meta 放入 `Assets/Plugins/Animancer`，回读 SHA-256 与隔离副本逐文件一致。未复制自动联网的欢迎页及其 .meta，源暂存包未改。
- 主 Editor 重新编译 exit 0，CLI 回执 0 个编译错误，落盘 `Animancer.dll` 7.4.2.25 与 `Animancer.FSM.dll`；主项目未进 Play，未改业务/场景，未提交或推送。Pro 插件不作为公开仓库内容。

## 后续工程验收

用两条项目自己的非 Legacy Clip，在 Unity 2022.3.62f3c1 实际 Player 做 Dash → Brake：事件帧让 Brake 立即接管（不等 Dash 结束）；不同的非零融合时长可区分（如 0.06、0.18 秒，另验 0 秒硬切）；从非零时间启动 Brake；旧 Dash 即便在淡出期间到末尾，也不能覆盖 Brake 或误发当前动作完成。重复抢占与重用同一个 Clip 各至少一次。上述隔离检查仅已覆盖报告明确列出的两档非零淡入、非零起点、旧回调与 Pro 自定义事件；本文不替技能层定义接口。
