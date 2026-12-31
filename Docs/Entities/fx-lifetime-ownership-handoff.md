# Project3D FX 生命周期边界与 B01 候选｜强子

**状态：** 源码复核与接线候选，未改运行时代码、未跑 Unity。基线是 Mac 当前工作区，HEAD `59cf250`（含未提交和新增文件，HEAD 不能代替实物）。依据 [FxPlayer 设计](fx-player-design.md) §五类生命周期 223–238、§显隐与死亡 197–207。目标：明确由玩家持有的独立 FX 随该次玩家生命周期结束，而不是随 View、AOI 或挂点结束。不误停独立世界 FX 和效果自身持有的播放。B02、参数入口、AOI 模拟、武器不在此包。

## 1. 证据：B01 和 View-only 是一对反例

下文 `E` = `Assets/Game/Runtime/Features/Entities`，`V` = `Assets/Game/Runtime/Features/Views`。

| 分支 | 工作区真实入口 | 现状与边界 |
| --- | --- | --- |
| 玩家死亡／复活 | `E/EntityPresentation.cs:77–87` → `FxVisibilitySource.SetState`；`E/FxPresentationBindings.cs:426–448` 计算显隐。 | 不是业务死亡事件，不取消句柄；全 `Assets` C# 非测试／非 vendor 未找到调用。 `E/Sessions/PlayerSession.cs:12–24` 只有构造，`E/Entity.cs:15–58` 无生死来源。不能从表现回调推断玩家生命结束。 |
| 真退役／关会话 | `E/EntitySession.cs:159–197` → `E/EntityFactory.cs:147–180`：先摘两张旧表，再释放旧逻辑对象和捕获的旧 View。 | 默认 `PlayFollowing` 不登记（`E/EntityPresentation.cs:90–126`），Close 只停显式关联者。其余已挂载者在失去宿主后脱父及 NotReady（`E/FxPresentationBindings.cs:147–159,390–398`），已播放的实例只隐藏、不因此结束（`V/FxPlayer.Playback.cs:338–373,511–537`）。所以 duration=0 / loop=true 的**玩家独立**调用会继续占租约；不说明所有无归属跟随者都该停。 |
| 仅释放／重建 View | `E/EntitySession.cs:127–156` → `E/EntityFactory.cs:109–129` → `E/EntityView.cs:234–261` → 同一个 `EntityPresentation.Close`。 | 逻辑实体仍在；Close:221–266 停 tracked 句柄并移除显隐源与槽点。兼容 `V/FxPlayer.cs:151–163` 传 true。把默认 false 改 true 会误停；只加 retired bool 但还把登记放旧 View，也会随旧 View 丢失。 |
| AOI 隐藏 | `E/Sessions/AoiSession.cs:40–49` 仅 `presentation.Aoi.SetVisible`，不走 Release；搜索只见测试调用。 | 无所有权变化；模拟两档由 2B 实现，不在本包重复处理。手动已 Stop 的尾效，与玩家死亡的立即 Stop 无关。 |
| 独立世界／场景与效果归属 | `V/FxPlayer.Playback.cs:19–69` 可直接 Play；`V/FxPlayer.cs:27–98` Scene scope 有真实卸载/关闭；`E/Sessions/SessionManager.cs:135–162` 校验当前场景会话。 | GetSceneWorldFx 仅测试调用；无生产地图进退、玩家发场景/UI/屏幕 FX 或技能/Buff/被动句柄所有者。场景卸载仍强制清理，不把触发者或空间父节点当 owner。 |
| 迟到与同 ID 重建 | `V/FxPlayer.Playback.cs:57–80,92–139,182–209,562–624`：先登记播放、Stop 取消在途、迟到归还；结束幂等，EndObserver 仅单槽。 | 沿用这一条借还链。实体能复借（`E/Entity.cs:29–47`），ID 或可复用对象引用并不能单独确定旧业务生存期。不能给同一个句柄竞争安装多个 EndObserver。 |

现有测试作为构造样本、非本轮重跑：`EntitySessionTests.FxIntegration.cs:35–43,73–103` 证的是显式归属、非归属脱父和同 ID；`EntitySessionTests.FxStagingBindings.cs:68+` 是**从未绑定成功**的首次等待真退役，并非 B01 的已显示无限循环；`EntitySessionTests.FxWorldScene.cs:18–39` 是显式场景生命周期，不是玩家死亡。

## 2. 已确认五类归属

| 分类 | 谁持有／何时停 | 不做的推断 |
| --- | --- | --- |
| 01 玩家独立绑定 FX | 发起该独立播放的玩家业务生存期持有；死亡或真退役立即停止。 | 缺槽回根、改固定世界位置不改归属。普通跟随调用不证明是玩家发起。 |
| 02 玩家发起场景 FX | 策划显式开启：玩家死亡/真退役或 FX 自身结束，先到先停；关闭：不随玩家死亡。非玩家发起不自动归玩家。 | 场景卸载仍是强制清理边界；不为开关填默认。 |
| 03 玩家发起 UI FX | 同 02 的显式开启／关闭。 | 挂 UI 节点不代表 owner；不为开关填默认。 |
| 04 玩家发起屏幕 FX | 同 02 的显式开启／关闭。 | 不实现后处理/Timeline；不为开关填默认。 |
| 05 特殊效果驱动 FX | 技能、Buff、被动等**该次效果实例**持有，效果结束才由它 Stop。 | A 死时不可顺手停止尚有效的 B/C/D 链；对目标实体还有效与继续挂消失的骨骼是两回事。 |

死亡解除跟随隐藏是**另一个**已确认为默认关闭的二级开关，只作用于仍活跃 FX（挂身、世界位置都可跟随显隐）。复活立即用当前隐身重算，不补发 Play；真来源移除保留最后有效显隐结果。一般 AOI 及 View-only 不发 Stop。

## 3. 交阿贵的最小接线候选

1. **把句柄放业务 owner，不放 EntityPresentation 或资源池。** 真实玩家入口明确分类后，玩家 scope 只持有非拥有型句柄，作用域绑定到一次 entity lease／玩家运行实例，跨 View 重建；不让所有 Entity 预分配 FX 表。退役时按工厂摘表所捕获的旧 owner 清退，先关闭生存期并摘集合再 Stop，禁止按旧 ID 回查和把旧终止通知给新对象。真正死亡从业务事件接入，不从 View 的 SetVisibilityState 反推。复活不重播旧代；尚未约定死后能否发起某类新 FX，不自设默认。
2. **仅 View 重建只断表现，不断生存期。** 旧模型回收前让仍有效的外锚安全脱离。声明有必要的目标槽在新模型就绪后应迁回同一锚；不播第二次、不改 trigger/end/本地 TRS。缺真实宿主/首次显式槽暂存/暂时重建要分开；不能把换模含继续有效旧模型的 `WaitingForModel → previous Ready` 逻辑拿来处理旧 View 已销毁（`V/FxPlayer.Playback.cs:269–291`）。候选沿用表现不可用状态时，要验证实际跨场景根、迟到期间时钟、模型回来与挂接恢复；不能以已验首模暂存替代。真退役再报告永久不可用；从未获得必要槽且宿主真退役仍结束等待。
3. **在可能同步交付前确立 owner。** 参考场景 scope 先 `TryTrack` 后 `Borrow`（`V/FxPlayer.Playback.cs:62–69`）；或等价原子接线，防同步交付的 OnEnable 回调里死亡/退役时尚未登记。归还仍通过同一 Stop/结束，释放观察留一个。场景硬卸载与玩家开关可同时约束一条播放，不等于 SceneScope 和玩家各安装一个 EndObserver（目前只允许一个）；真实场景接线时由唯一 owner 收到另一个停止信号。
4. **本轮只交接，不写生产实现。** 没有可核实的玩家业务事件可挂，且阿福参数候选与阿贵接线将触及同一 `EntityPresentation`／绑定文件，彪子另负责 AOI。先交 B01 的语义和反例；阿贵可先将 01 的强类型显式 owner 与已存在的真退役入口在隔离用例证明，不为生产伪造玩家、地图、Skill stub 或 SampleScene。旧兼容入口的行为变更需审调用和现有用例。02–05 待真实上游，避免同时引入泛型 owner 框架。

## 4. 定向验收候选（未运行）

最小夹具复用现有 `EntitySessionTests.FxIntegration.cs` 和测试 loader，以资源借出／归还、旧锚及 OnEnable 次数核实，不能把 `FxHandle.IsValid`（非零）误当活动。

| 用例 | 可检查的观察结果 |
| --- | --- |
| B01-A 已交付的无限玩家独立 FX／真退役 | 同时播玩家 own、世界独立、效果 own；真退役只终止玩家 owned 句柄，此后一再 Stop 返回 false、借用归还一次；作用在其他存活目标的效果和世界不误停。 |
| B01-B View-only rebuild | 保留逻辑实体；旧模型回池不带走有效外锚，不新发 Play，不改时钟/句柄/lease。重建后须解除旧源订阅、以**同一次**业务生存期订阅新模型并迁挂同实例；仅脱父不算重挂，同 ID 的新实体不能接旧实例。等待间有限 FX 到期，模型回来零迁移/零激活。空槽根与显式槽等待分开。 |
| B01-C 死亡、隐身、复活 | 01 与显式开 02–04 立即结束，关/非玩家/效果 own 不停；存活实例才测试死亡解除→复活且仍隐身再隐藏。死前已停的句柄或迟交付始终不复活。 |
| B01-D 等资源、同步重入、同 ID 复用 | 在途先死亡/退役，然后送迟到 lease：取消一次、归还一次、OnEnable 总数为零。另让已经进入的那次 OnEnable 同步触发退役：允许触发终止的第一次 OnEnable，但不得露出或再次激活，资源只归还一次；同 ID 新实例不被旧回调停掉。 |
| B01-E 结束竞态与 AOI | 自然到期、玩家终止、场景硬关闭、效果 Stop 可各自先到，但共用同一次归还/结束登记。常规 AOI 出入/换模/候选失败不结束；两档模拟与尾效由 2B 独立验证。 |

未验证：真实玩家生死／地图生命周期、UI/屏幕入口、效果结束规则、可选字段未填如何处理及实际复杂资产。没有打开 Unity、未改工程或 Git。彪子独立只读复核 B01 与 View-only，对照通过；上述订阅替换与 OnEnable 次数已按互审明确。阿贵统一整合。
