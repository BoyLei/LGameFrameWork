# 随身 FX · AOI 粒子模拟开关验收候选

规格来源：fx-player-design.md §停止及可见性（行 195、202–206）。已定：由每个游戏会话统一配置，默认开启。候选从 SessionManager 创建时传给该上下文共享的 FxPlayer；不增加每条 FX 字段，不提供运行时热切换。

| 情况 | 开（默认） | 关 |
|---|---|---|
| 已启动随身粒子离开 / 返回 | 只关 Renderer 并 Pause；时钟不断，返回当次通知按原 elapsed 补模拟，之后合成其余可见条件 | 只关 Renderer，持续模拟；返回只恢复渲染许可，不重新 Start/Simulate |
| 原始正时到期 | 内外都一次回收，不再靠返回触发 | 相同；无显式时长的纯粒子非循环 FX 在 AOI 外自然结束也要及时回收 |
| 已 Stop 正在自然收尾，再离开 | 当次回收已停残留 | 仅隐藏，收尾耗尽自然回收；若返回之前仍存在，只恢复可见性 |
| 已在 AOI 外才主动 Stop(Natural) | 沿旧实现即时回收（模拟已暂停） | 已经存在的粒子才能进入自然收尾；仍未开始的直接收掉 |
| 固定世界 FX / 玩家隐身 / 观众限制 | 不由这项开关处理；继续独立的可见性、初次交付和业务退役规则 | 相同 |

核心危险不是一处 if。当前 `FxPlayer.Playback.cs:105–120` Natural 必须在 AOI 内；`:338–368` 硬编码隐藏、暂停或杀尾；`:521–537` 离场时禁止推进未发射项或回收粒子自然终止。整合时应用已确定的有效策略到这些一致的分支，不去改 Snapshot.IsAoiVisible 的含义，也不跨过未授权交付。原本已激活、等独立发射延迟的 FX，在关档且 AOI 外到达发射点应保持素材自身进度；但此前从未激活的实例，AOI 外不首播、不触发 OnEnable（沿用零帧闪与初次交付门）。返回有效则仍用首次晚交付规则，不能误称任何返回都“不能补播”。关档仅已开始实例免二次补播；新发射的“首次允许展示”不是恢复。混合/不可 seek 素材仍按设计的支持范围验证，不能凭粒子断言覆盖 Animator、脚本或 VFX Graph。对主动采样挂点的资源，考虑关档后 AOI 外仍需维持有效姿态输入，避免世界空间发射器继续在旧位置发射；不为开启或世界 FX 增额外采样。

定向验证（不跑全量）：

1. 默认已有 `UnboundedLoopPausesOutsideAoiAndNaturalStopKeepsOnlyExistingParticles`，检 Pause→恢复→尾效离场归还；已有 `AuthoredSpeedScalesProgressButNotClipIn` 的 resumeFromAoi=true 对照真实进度。新增隔离补丁 `default-aoi-expiry.patch`：有限时循环离场，过期当帧归还一次；返回行为无激活、无活句柄。
2. 关档用原速非 1、带世界空间定点手动发射的纯粒子；离场断言 Renderer 关闭、已启动实例 active、particle 没 Pause。测试主动推进 Unity 粒子 0.25s（或 PlayMode 实时采样），返回后粒子数、剩余寿命和位置保留，不能被 Stop/Clear/Simulate 后重建。配置原时长到期按原触发钟结束一次。
3. 关档分别测试先 Stop(Natural) 后出 AOI、及已出 AOI 才 Stop(Natural)；只停止发射，保留现存粒子、隐藏，也不依赖重新可见才能回收。补第三例：无显式时长的原生非循环纯粒子，离场耗尽后立即回收。开启策略的相反行为不能回归。
4. 至少用一个源隐身场景、一个固定世界场景及一个从未激活的资源迟到场景做负控；不可由 AOI Stop 玩家或固定世界 FX，不绕过观众。对启用手段决定后，同一测试夹具组合两种策略。

初始静态复核记录：在开关归属尚未决定时，默认档新增测试仅以独立补丁检查可应用；该阶段未启动 Unity。会话级候选的后续执行结果见下。

## 2026-12-17 会话级候选验证

- 游戏会话创建时向共享播放器传入固定策略，默认开启；不为单条 FX 增字段、不允许热切换。关闭只控制随身粒子 AOI 的模拟分支，保留首次交付门、实际挂点采样、独立生命周期与素材 culling 设置。
- 当前完整 Runtime 源（含真实 SessionManager/AppMain）用现场 Unity 工程引用编译通过。隔离 Unity EditMode：FxPlayerPlaybackTests + FxPresentationBindingTests，48/48，包括 5 个本轮用例；XML 完成后该隔离 Editor 卡退出，仅停止自己的进程，不把它写成 exit0。
- 隔离 Unity PlayMode：SessionAoiRenderOnlyContinuesRealParticleFramesWithoutRestart 1/1、exit0。真实粒子（美术 culling 设 AlwaysSimulate 的合成夹具）AOI 外寿命持续经过，Renderer 隐藏，回场未重建或跳时。首次夹具缺 Animation 内建运行时模块，补启只在该临时项目。其他 culling 模式、主项目场景和实际性能未验。
- 候选 patch SHA-256 6038006b6dae383e2f2ab98f1e67a2f694d8f61219cc3c27f0fcf33ac8ecd39e；冻结源清单 SHA-256 106493b39d3d939cfe776f233495c39ff76ecb15b411d2bd7fec695599a14995。候选未写到主项目，已交强子独立验收及阿贵复核集成。
