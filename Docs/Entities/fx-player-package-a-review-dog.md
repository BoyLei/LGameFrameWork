# FxPlayer 包 A 实施及包 B 交叉审查（狗子）

以 [实施计划](fx-player-implementation-plan.md) 与 [现行设计](fx-player-design.md) 为准。本报告不代替集成验收。

## 包 A

- `FxPlayer.cs` 保留现行未跟踪基线与临时兼容入口；新 `FxPlayer.Playback.cs`、`FxRequest.cs`、`IFxPresentationBinding.cs`、`IFxResourceLoader.cs`、`FxParticlePlayback.cs` 处理独立句柄、原始时钟、未激活借用、唯一回收、AOI 暂停与自然收尾。先停用美术根再解绑，防止隐藏父节点脱挂触发启用。
- `Assets/Game/Tests/EditMode/FxPlayerPlaybackTests.cs`、`FxPlayerActivationProbe.cs` 以假时钟和资源回调覆盖同地址、晚到、停止／过期、首次权限、首允按原时长、OnEnable 内撤权限、发射延迟、倍速、素材采样、AOI＋尾段、不可 Seek 的显式降级与同步交付。
- 静态：用 Unity 2022.3.62f3c1 当前编译参数在临时目录重编 Framework、AddressableResources、Game 和 A 的 EditMode 测试程序集，4 个 exit 0；首屏修订后 Game 与 A 测试程序集再编，2 个 exit 0。尚未在真 Unity 运行 A 的本轮代码，不能把编译标为功能通过。
- 只对识别出的普通粒子／静态表现候选做按内容时间补播；Animator、Animation、TrailRenderer 和任意 MonoBehaviour 不当作精确可 Seek。显式从头降级也不延寿。发射延迟只挡粒子发射，保留 Prefab 原 `startDelay`；更多媒体能力、复杂子发射器和自定义脚本尚未实证。真实 FX 必须由彪子的 inactive 资源适配交付，不以 `PrefabView.LoadHidden` 冒充。

## 包 B 交叉审查

独立读了强子候选的绑定、挂点源、AOI、显隐源、观众及测试。`FxPresentationBindings.cs` 初审 SHA-256 `883f4dc79ef86ba4cb6d78426ea53d9feab3d9108a51ec75e2edfcc2fc2d9c8f`。普通只迁外锚，主动读缓存，显隐闸分离，解绑凭证幂等，边界正确。强子的 6/6 是其隔离自测，不是狗子的独立实跑。

| 发现 | 证据与验收 |
|---|---|
| **inactive 备用模型迁挂的续播风险** | B `FxPresentationBindings.cs:498–521` 迁到新槽；主 `EntityView.cs:157–171` 此前先 Rebind 再激活新根。B 换模夹具 :34–37、57–59 两模型原本都 Active，不能验证真正备用模型。彪子确认接线先关新模型 Renderer、激活目标层级、迁挂再交接显隐。用 inactive standby 实测 FX 不触发 Disable/Enable、粒子进度与美术 local TRS 不重置。 |
| **活瞄准目标首载与真正缺目标** | B 初版 `FxPresentationBindings.cs:147–150,457–465` 将活目标但指定槽尚未可取也归 Missing。彪子确认活目标模型在途应 NotReady，按原钟等待；真正无目标才跳过；模型就绪但缺美术槽回根告警。初版测试 :142–174 未覆盖指定目标槽首载，待强子修订回执。 |
| **首帧及停止顺序** | 强子发现 A 初版只关 Renderer 仍先激活；A 已改为未获首次展示许可保持 inactive，并加实际 OnEnable 探针。B `Detach():318–321` 会脱父，A 先停用根，再退订／脱父／归还。实际 A/B 联跑待验。 |

未改 B 候选或主 Project3D 的资源、实体调度、会话、PrefabView 和 AppMain；未运行主 Unity、Node，未提交。

## A 首次真 Unity 回执与追加对照

- 第一版在独立临时 Unity 2022.3.62f3c1 运行白名单的 NUnit 用例（真实 Renderer、ParticleSystem、ExecuteAlways OnEnable；资源回调和时钟为替身）：**14 通过、0 失败、0 跳过，exit 0**。非主工程 Test Runner；未验证真实 Addressables、池复用或实际技能接线。批日志 SHA-256 `5759f242662d53664ac81056eb60705fbd1d650e237ddf7dbbcce9b15c3f90d9`。
- 强子另外发现普通发射会跨帧阈值。例如已经就绪、设置延迟 0.2 秒而下一帧是 0.216 秒，旧内核会把 0.016 秒视作历史补播。已拆分“发射点前就绪、等下一帧首次发射”和“资源实际晚到／AOI 恢复”。ClipIn、有效期和显式降级仍按原约定；追加同输入正反两项。
- 增加一次播放的内部结束观察口，用于显式宿主的句柄索引清理。活句柄仅能登记一个观察者；资源及挂点先清理，再按原句柄通知一次。不新增实体生命周期推断。增加过期回收与重复通知验证。
- 新版一共 17 例；本段只记录改动与第一版本真实结果，新版本实际回执需另记。强子正在独立验证，未并开隔离 Editor。

## A 修订版真 Unity 回执与主工程探针装配

- 修订版中性 DLL 的 17 例全部在隔离 Unity 2022.3.62f3c1 跑过：**17 通过、0 失败、0 跳过，exit 0**。0.216 秒实际晚交付未启用、同一时刻正常跨过发射点能发射，结束观察者只在归还后发一次。批日志 SHA-256 `a3e6adbc0306cc5e90d072fcab57bbc1515ace37b7117a38f05654a2e9bdaf6a`。该回执不证明实际项目 Editor-only asmdef 内的 MonoBehaviour 可挂载。
- 强子的源式复验揭示原放置确会拒绝 AddComponent。已把未改源码的 `FxPlayerActivationProbe.cs` 连同原 `.meta`（GUID `827f2038b64a43b2971f0ede62fec41d`）原样移到 `Assets/Game/Tests/Support/`，使用非 Editor-only、TestAssemblies、autoReferenced=false 的 `LGame.Game.Tests.Support.asmdef`。现有 `LGame.Game.Tests.EditMode.asmdef` 只增加一条引用，未改 PlayMode 或生产程序集。已准备在同版本临时 Unity 中从源码重导、真挂组件，并核普通 Player 的编译列表不含 Support；实跑回执待隔离窗口释放。

- 实跑回执：同版本独立 Unity 从 Probe 原样源码和两个原样 asmdef 导入（无业务行为；其余三条框架引用用空桩），`AddComponent` 成功，真实 `OnEnable` 计数为 0→1→2，同一 GUID。用 `CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)` 核对普通 Player 编译列表包含非测试程序集，不含 Support 与 EditMode，未实际构建 Player。exit 0。日志 SHA-256 `45667c0aac911af90e112c15abb920a2303377c6a34d480f2a926ef4b7f6f1e1`。
