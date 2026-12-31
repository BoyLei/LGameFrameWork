# FxPlayer 首版实施计划

状态：待实施。以 [三张现行设计图](fx-player-design.md) 和 [FX-001～024 需求](stars-fx-parameter-requirements.md) 为准，历史图不作为接口约束。先并行实现，交叉验收后再接项目入口。只做普通 FX；不实现技能事件、相机事件、Timeline/Audio 播放器及后处理型屏幕 FX。

## 目标、模块与验收

- **Goal**：交付可按现行设计播放、跟随、补播并正确回收的普通 FX 模块。
- **Module**：一次普通 FX 的播放、资源借用、挂点与可见性。上层负责触发、命中、技能阶段与预播配对；播放器不补这部分策略。
- **Constraints**：保留当前未提交基线；同一样例不二次归还、不闪首帧、不因换模／重新可见重计时。两包用单独文件与测试；只跑定向验证。
- **Acceptance**：A、B 各有独立定向结果并互审；集成后按下述真实 Prefab 矩阵验收。实现结束再在现有变更日志和独立验收报告汇总变更、交叉审查、测试结果及未完事项，不预报通过。

## 起点与保护措施

- Mac Project3D 的实际 Runtime 归同一个 `Assets/Game/Runtime/LGame.Game.asmdef`，引用 `LGameFramework.Runtime`、`AddressableResources.Runtime`；EditMode/PlayMode 已有独立测试程序集。本轮不拆 asmdef。
- 现有 `FxPlayer.cs`、`EntityPresentation.cs` 是本地新增文件；`EntityView.cs`、`AoiSession.cs`、`SessionManager.cs`、`PrefabView.cs` 和现有测试含未提交改动。Git HEAD 不是现行实现。并行时优先在当前 Mac checkout 编辑约定的独占文件；若需单独 patch，复制受影响文件的**当前工作树版本**并记录基线哈希，不强求另建 worktree。不要用裸 HEAD 代替，不清理或重置 Mac，不共同写文件。回收 diff 只合并各自白名单；发现同文件已变化先对比，不覆盖。
- 当前 FxPlayer 以 `HasStarted / Remaining` 计时，`Rebind/StopFollowing` 扫播放器记录，实体 `Attach` 会 `SetActive(true)`；这些不是首版设计。现有 `IViewResource.Release()` 是幂等资源生命周期凭证，不承诺首次激活前隐藏；`PrefabView.LoadHidden` 在交付回调中隐藏，不能据此宣称零闪帧。

## 兼容接线准备（只读清点）

- `AppMain.cs:133` 已有 `Sessions?.Fx.Tick(Time.deltaTime)`；原则上保留启动和 Tick 入口，不重复建播放器。
- `EntityPresentation.cs:65,115` 还调用旧重绑和 `StopFollowing`；`EntityView.cs:157–171` 先通知 presentation 再切两个模型节点。集中集成时在既有换模边界接绑定刷新，先保留旧接口，不让两包在未接线时破坏编译。
- `AoiSession.cs:10–11` 现注释仍把 AOI leave 描述为退役；仔细区分网络真正删除与客户端只离开视野。保留 `EntitySession.ReleaseView` 的真实释放语义，不为 AOI 隐藏全局改写。
- `EntitySessionTests.cs:1349–1388` 的既有 PlayMode 用例显式使用 `FxPlayer.FxInstance`、`PlayAt`、`PlayFollowing`。兼容桥或测试调用点迁移由彪子集中处理，仅在两包接缝齐备后改；新增测试不共享这些脏文件。

### 集成硬验收：时钟与资源激活

- **交付用当前权威播放时钟**：`AppMain.cs:129–134` 先跑 `Resources.Tick()`，再跑 `Fx.Tick()`，所以资源回调不能用 Fx 上一次 Tick 保存的时间。接入给播放器注入与 `TriggerTimeSeconds` 同一时基的 `readTime`；如果维护帧时钟，必须先于资源派送发布。如果交付所在帧已经到期，即使 Fx.Tick 还没跑，回调也直接归还。
- **未激活交付不是 LoadHidden**：`ResourceManager.cs:127–156` 现有 Spawn/TrySpawn 没有这个选项；`ResourceManager.Operations.cs:21,551–594` 冷建在非活动暂存根下，但借出时会激活，然后才给业务回调。最小备选：新增显式未激活异步借用入口，只让此路径跳过借出激活；保持已有 Spawn/TrySpawn 签名、默认行为、场景移动、取消和归还不变。FX 用内部 loader 包装借用句柄与幂等归还。暂不改资源公共契约，等集成时确认。
- **定向验证**：新建、池命中都应在获准实际展示之前保持未激活（OnEnable 探针为 0）；默认 Spawn/TrySpawn 继续维持既有激活语义；再验已停止、权限撤销、同帧到期、场景卸载的交付与借用只归还一次。先做可控回调/假时钟验证，再在允许的项目 Unity 中验证真实 Prefab；不跑全量。
- **基线**：已逐文件保存并比对潜在集成文件及回归测试的 Mac 当前版本，包含未跟踪的 EntityPresentation 与已修改的 ResourceManager 两文件。当前仅完成准备，未开始改生产接线。

- **集成准备进度**：在隔离副本实现候选 `ResourceManager.SpawnInactive`，两路普通借出仍显式使用原激活行为。它跨 Runtime 程序集供 FX 适配调用，因此是窄 public 入口；开关和公用实现保持 private。按 Mac 当前 Core 源码重建隔离依赖，资源候选、FX loader 和含 OnEnable 探针的 PlayMode 测试程序集均 0 编译错误。探针覆盖冷建、同键普通借用改 TRS 归还后再用 inactive 借出、旧异步及同步借出兼容。只有 inactive 借出按源 Prefab 根复位局部 TRS，不改变普通借出。Mac 项目资源文件未改。真实 Unity 2022.3 PlayMode 探针已在独立工程通过 1/1：冷建和池命中 inactive 的 OnEnable 门、跨模式根 TRS 复位、旧异步 Spawn 与同步 TrySpawn 均实际验过。未触碰主 Unity。候选 SessionManager 用 Unity 当前帧 `Time.timeAsDouble` 注入 `readTime`，保留资源泵顺序；主动姿态在候选 UnityAppEntry LateUpdate 接入。等两包交叉验收后，基于 Mac 实际文件集中集成。

- **集成新增硬验收**：拒绝观众／过期／已停／AOI 外的交付不能首次 OnEnable；首次来源状态隐藏也先不激活，首次获准时按原时钟补播。已激活再隐身只关渲染。换模时单独锁住新模型的 Renderer，保持旧模型活跃，先激活新模型层级、再迁挂外层锚点，最后按最新状态交换显隐。必须用实际 inactive standby 和运行中的粒子测迁挂不中断，不能用两个从未停用的模型替代。可解析的目标实体只因自身首模仍在途暂不可挂时等绑定、时钟不停；目标对象本身不存在正常跳过，模型已就绪却缺配置槽则按既定 Root 告警。

- **旧入口迁移清点**：当前生产代码没有调用旧 `PlayAt/PlayFollowing/FxPlayer.FxInstance`，只在既有 PlayMode 用例中使用；`Rebind/StopFollowing` 只有旧 EntityPresentation。集成在迁完用例后去掉旧桥，避免两套播放器长期并行。隔离候选已让内部 `PrefabView.LoadHidden` opt-in `SpawnInactive`，不改变公开普通 Load。另备了真实 inactive standby／运行粒子、外层挂点和美术根局部姿态的定向探针，尚未验证集成换模路径。无现成网络归属／观看者来源时留最小连接接口并用可控输入测试，不补网络或技能系统。

- **集成 PlayMode 证据（已过 1/1）**：在非主工程的独立 Unity 2022.3 上，真实 inactive standby A→B→A 后挂点迁移，粒子数、播放时间和 OnEnable 计数均不变，美术根 local TRS 不变。AOI 保留同一 View；真退役停止显式登记的循环 FX，未登记但空间跟随丢源的 FX 脱父、保留世界姿态并不自行 Stop，时钟继续；固定世界 FX 不随宿主停，同 ID 新宿主不受旧句柄影响。相同已验证的非播放内核接线已在按文件核对当前 Mac 完整基线后合入。旧兼容入口收敛到唯一播放内核的最后一轮验证仍待跑。
- **宿主生命周期边界**：只有业务显式关联本次宿主的句柄随真退役 Stop，播放结束立即摘关联。AOI、换模、空间或显隐绑定不推导生命周期。空间来源移除后脱父且不再显示、时钟继续；固定世界仅失去显隐来源时保持最后一次有效显隐结果，不被这条自动停或关。

## 唯一共享接缝

狗子负责在 `Assets/Game/Runtime/Features/Views/IFxPresentationBinding.cs` 写公共约定，强子只消费，不修改。以下是并行开发契约，类型可内部可见；若反馈签名不能闭环，先由彪子对齐再改，两边不各自造版本。

```csharp
internal interface IFxPresentationBinding
{
    FxBindingSnapshot Read();
    IDisposable Attach(Transform outerAnchor, Action<FxBindingSnapshot> onChanged);
}
```

- 一个 binding 对应一次请求的配置和运行时来源，不对应资源键、不持有播放器实例或资源。快照为只读值数据，提供：位置与朝向解算结果（含首次瞄准缺目标、播放中目标真正移除的可区分状态，及主动解算是否必要）、当前体型缩放输入、AOI 可见、跟随状态可见、当前客户端观众可见。生命周期、播放时钟和素材恢复位置不放入快照。世界点／UI 可用简单 binding；非随身 FX 不继承实体 AOI，但可以拥有独立显隐来源。
- `Read` 在加载前可判断首次缺目标，在异步交付及需要首次允许展示时由播放器再次读；主动解算项每帧读缓存数据，不按名扫骨骼。普通挂载由 binding 在 `Attach` 和换模变更时处理父节点（不写美术根 local TRS）；主动挂载由播放器根据 binding 的解算结果写外层姿态，binding 只刷新来源和缓存；同一模式只一个外层姿态写入方。
- `Attach` 注册变更、绑定外层锚点，返回可幂等注销的凭证；无生命周期所有权。播放器在结束前释放凭证。通知只传表现输入，不直接启用 Renderer、不启动播放或归还实例。运行时唯一渲染写入点合并 AOI、来源显隐、观众、播放有效性和资产自身状态。换模不是停止，实体真正退役的停止由调用方的所有权／Scope 决定。
- 共享边界用各自 fake 可独立对接；双方暂不改现场调用方。Fx 请求、句柄、停止方式与资源端口属于狗子的 Runtime 包；具体实体／场景绑定属于强子的表现包。组件精确跳转能力、发射延迟与已有 Prefab 延迟的合成及特殊屏幕表现若遇到缺规则，记录样例和影响，不替策划补需求。

## 包 A：狗子，播放内核与租约

**只改** `Assets/Game/Runtime/Features/Views/FxPlayer.cs`，在同目录新增共享接缝及请求、句柄、记录、必要的资源／资产适配文件；测试新建 `Assets/Game/Tests/EditMode/FxPlayerTimingTests.cs`、`FxPlayerDeliveryTests.cs` 或同前缀文件。保留现有入口的兼容适配，删除旧桥方法由集成步骤统一处理，不扩散改签名。

- `Play` 每次真实调用得到独立句柄；资源键不等于播放身份。用本次触发时钟和独立结束时间，不由加载／显示／观众变化重新开始；循环无时长不自行到期。ClipIn 按已确认公式采样，速度不改变播放有效期。
- 异步交付同时校验播放身份、是否已停止／过期、资源归属和当前 gate；晚到结果只归还一次。零闪帧需要交付前受控激活，验证真实资源适配是否做得到；做不到先报告，不把 `LoadHidden` 当保证。
- 默认 Stop 立即停止并回收；指定自然收尾只停止新发射，结束后归还；自然收尾的随身 FX 出 AOI、强制清理、场景卸载均立即归还。尚未开始的播放没有残留可保留。正常播放的随身 FX 出 AOI 停模拟但逻辑时钟继续；回 AOI 按原进度，过期不显示、不支持精确恢复默认跳过，只有显式配置才从头补播且不延寿。
- **集中用例**：同资源两个句柄互不影响；加载迟到且过期/已停止/换了权限，不显示、不重复还；新观众只看剩余时间；独立发射延迟、循环与恢复时钟；ClipIn=1、2×、已过 0.5 秒取样 2 秒；自然收尾/立即停/出 AOI 后强制结束。

## 包 B：强子，槽位与显隐绑定

**只新增** `Assets/Game/Runtime/Features/Entities/FxPresentationBindings.cs`、`AoiVisibilityGroup.cs` 及必要的同目录独立辅助文件；测试新建 `Assets/Game/Tests/EditMode/FxPresentationBindingTests.cs` 和必要的 `Assets/Game/Tests/PlayMode/FxPresentation*Tests.cs`。不要改包 A、已有 `EntityPresentation.cs`、`EntityView.cs`、`ViewSocketMap.cs` 或会话文件。

- 表现绑定处理宿主／槽位和独立位置／朝向来源；缓存 Transform，直挂只迁外层锚点，独立解算刷新引用。模型加载成功后再切换，旧槽在等待期可用。明确指定槽却不存在按已定规则挂根并告警；首次瞄准缺目标正常跳过，播放中目标真正移除保留最后有效朝向。实现首帧持续面向摄像机的既定优先级。
- AOI 逻辑组只标记跟位置移动的随身表现，不销毁 View；模型 Renderer 采集在挂运行时附件前，不把局部动画节点 Active 当角色显隐。世界 FX 可绑定玩家状态、不继承其 AOI。按已定死亡二级开关、复活重新跟随及来源移除留末次结果传快照。客户端观众读取服务器给出的当前拥有者，按释放者／拥有者选择匹配本机，不能拿挂载关系代替。
- **集中用例**：A→B→A 直挂迁移、主动挂点引用更新、固定世界 FX 不迁；模型藏而不跟隐身的 FX 仍显示；出 AOI 只降随身 gate，世界 FX 仍受独立显隐；死亡开关与复活；来源移除后留末次显隐；拥有者切换后旧观众退出或因同时是释放者仍保留；保持美术根局部 TRS。

## 24 项逐项归属与交叉验收

| 编号 | 主责 | 交付边界 |
|---|---|---|
| 001 | 强子／集成 | 播放入口不限制调用者；上层解析可配宿主，世界点单独输入 |
| 002 | 强子 | 运行时槽与回退；导入 BindDummy 检查走美术工具接线 |
| 003 | 强子 | 位置模式、角色根平移、初始槽位采样 |
| 004 | 强子 | 朝向独立，纯旋转合法 |
| 005 | 强子 | 挂点局部位置偏移 |
| 006 | 强子 | 挂点局部旋转偏移 |
| 007 | 强子 | 瞬时／持续面向施法者；首次缺目标与丢失规则 |
| 008 | 强子 | 面向相机默认关、首帧优先，持续互斥约束 |
| 009 | 强子 | 体型不跟／快照／持续 |
| 010 | 强子 | 独立 XYZ 缩放倍率 |
| 011 | 强子／狗子 | 状态来源、死亡／复活、AOI gate；内核执行渲染及停模拟 |
| 012 | 上层边界 | FxPlayer 消费既定触发，不实现 Timeline 驱动 |
| 013 | 狗子 | 循环无时长不自行结束 |
| 014 | 狗子 | 独立发射延迟，默认 0；触发时间不变 |
| 015 | 狗子 | 有效补播、过期丢弃、明确降级开关 |
| 016 | 狗子 | 自循环开关默认关闭 |
| 017 | 上层边界 | 首轮／重触发由技能系统负责，播放器可独立接多请求 |
| 018 | 狗子 | 倍速不缩放配置时长 |
| 019 | 上层边界 | 阶段结束是否 Stop 由上层决定 |
| 020 | 上层边界 | 暂沿 Stars Broken；保留待沟通注释，不实施技能 |
| 021 | 强子／狗子 | 客户端观众过滤与身份更新；异步和剩余时间由内核约束 |
| 022 | 狗子 | 资源估算时长只辅助补播，不覆盖配置时长 |
| 023 | 上层边界 | 独立相机事件，不混入普通 FX |
| 024 | 狗子 | ClipIn、倍速与恢复换算；真实组件能力验证 |

- **双向验收**：强子先审 A 的计时、迟到租约、停播和卸载；狗子先审 B 的绑定边界、显隐真值表和换模无闪帧路径。可先测各自独立包，随首个可验证补丁完成即交叉看，不等全包。
- **彪子集中集成**：先按本地现状复查外部调用，单人修改确实需要的 `EntityPresentation.cs`、`EntityView.cs`、`AoiSession.cs`／调度入口、`SessionManager.cs`、场景或 UI 已有接入点；只有资源适配证明必须改时才触及 `PrefabView.cs`。接通后移除 `FxPlayer.Rebind` 和有冲突的旧直接显示路径。对已有未提交修改做小块合并；不影响无关实体调度、View 缓存或工厂生命周期。
- **最终聚焦验证**：在真实运行环境定向跑上述新增测试、受影响的实体换模／会话回归，再用一个绑定骨骼的真实 FX 和一个世界 FX 验证首帧、AOI、隐身、迟到与收尾。记录哪些被真实 Prefab 验证、哪些仍只是假资源测试。未确认前不跑全量。美术 Lint 是独立任务：只在美术工具 `dl/` 增加编辑器扫描和 README，列明对象、检项（模型／FX 含动画，检查 Renderer 开关写入）、覆盖与未覆盖项、告警及运行方式。不改 Runtime，不替代首版播放器或阻塞两包并行；是否同批取决于运行时进度。

## 实际实现、交叉 Review 与验收回执

| 核对 | 发现与处理 | 定向真实 Unity 结果 |
|---|---|---|
| A：播放内核 | 强子抓到首交付未获准也可能 OnEnable，以及准点等待发射但普通跨帧被误判成补播。A 改为首次许可才激活、进入显示前再读最新规则，区分普通跨阈值和真实迟到；校验 Clip In 而不能 seek 的媒体时，不能借独立发射延迟提前激活。 | 狗子隔离 PlayMode 17/17。早期 14 项包含于该批，不重复加。Clip In 前置闸源码交叉回执和最终组合另看下方。 |
| B：表现绑定 | 狗子抓到 inactive standby 会使仍在跑的 FX 经 OnDisable/OnEnable，及真实退役前仍在模型名下的锚可能随池走。B 增加逐模型交换闸、区分瞄准目标模型在途及目标不存在、真退役先保世界姿态脱父。 | 强子隔离 Unity 9/9。这里是 B 本身，不代表已接真实 EntityView。 |
| 集成接线 | 真实资源显式未激活借出，旧借出不变；当前帧权威时钟先于 FX 是否已 Tick 的判断；宿主显隐、AOI、观众与显式生命周期分离；旧 Play 入口改薄转调，移除播放器 Rebind/StopFollowing 及并行旧播放记录。 | 最终实装同字节的独立 Unity PlayMode **3/3**，缺槽分支最终 EditMode **1/1**；资源和集成探针的早期单跑及旧夹具复跑不另计。后者重跑的是 B 旧 32 项之一，不再以新增独立用例计数。 |

**可复核的独立源式交叉**：强子在 Unity 2022.3.62f3c1 合计 32/32，即 A 的 17 项、B 的 9 项及 6 项独立组合／反例，没有重复累加。额外用例：`UnapprovedFirstDeliveryDoesNotInvokeRealOnEnable`、`EndingWhenParentInactiveDoesNotEnableItOnDetach`、`ActualParticleTimeMatchesClipInAndSpeedAfterLateDelivery`、`OnTimeMixedFxDoesNotTreatNextFrameEmissionAsLateRecovery`、`WorldFxThroughRealBindingUsesOriginalClockAndIndependentAudience`、`UnsupportedClipInAndEmissionDelayDoesNotFlashFromBeginning`。输入为真实 Unity Renderer/粒子/OnEnable 探针，加受控时钟和借用、独立世界显隐和授权来源；不是已接网络或主工程完整运行。

- 截取时 `FxPlayer.Playback.cs` SHA-256：`c6611a835ba3435f9387e078d05898acbf012b57537601fab6898f846a420dd1`。
- 32 项独立交叉当时的 `FxPresentationBindings.cs` SHA-256：`3ed3440eef7724a2f3faabf9ac4ad3ff9aab6b1455f722399644c4b91f48f02d`。随后旧 PlayMode 夹具指出：直挂位移＋朝向在缺槽时应落当前模型根，不应跟仅平移走同一稳定平移根。已修正运行时而非放宽断言。强子静态复审确认只有 `ModelRoot` 引用和直挂显式缺槽的回退分支改变，正常槽、空槽、仅平移、目标瞄准和退役不变。最终解决版本 `FxPresentationBindings.cs` SHA-256：`b74bce7cbced000d55e9c5d384df3c55271e1b47217605ec78ff6a0d00a8b7ec`，其专用真实分支回执见最终验证。
- 狗子以真实 Unity 源导入 smoke 验证测试专用 Support 程序集及 EditMode 引用：探针可 AddComponent，OnEnable 计数为 0→1→2，原 GUID 不变，无测试程序集的 Player 脚本列表不包含 Support（并未打正式 Player）。日志 SHA-256：`45667c0aac911af90e112c15abb920a2303377c6a34d480f2a926ef4b7f6f1e1`。
- 独立交叉输出日志 SHA-256：`b68d8edb49eeda6efcc61b9b13ecac0be9c72dff87ecb75c7461ff5f56a34977`。

**最终实际接线的真实 Unity 定向回执（2022.3.62f3c1，非主工程，两个批次 exit 0）：**

| 批次 | 用例 | 输入与核验 |
|---|---|---|
| EditMode 1/1 | `FxPresentationBindingTests.PendingModelAndMissingAimAreDistinctAndExplicitMissingSocketFallsBack` | 同一显式缺槽：位置＋旋转直挂回当前模型根，模型转 75° 时外锚同转；只跟平移的外锚回稳定根且不转，两绑定各告警一次。 |
| PlayMode 3/3 | `EntitySessionTests.InactiveFxBorrowDoesNotEnableColdOrPooledInstance` | 冷建和池命中时无提前 OnEnable；同键旧借出改根 TRS 再归还，inactive 入口恢复源 Prefab 局部 TRS；旧 Spawn/TrySpawn 继续激活。 |
| 同上 | `EntitySessionTests.ModelSwitchMovesWeaponAndFollowingFxButKeepsWorldFx` | 薄兼容入口走新播放；真实 EntityView 直挂缺槽回当前模型根且跟转，武器与 FX 换回槽位，世界 FX 不移，真退役保留旧跟随入口的停止语义。 |
| 同上 | `EntitySessionTests.FxIntegrationUsesInactiveStandbyWithoutInterruptingParticleAndRetiresOnlyExplicitScope` | 真实 inactive standby A→B→A，外锚迁移、粒子时间/数量与 OnEnable 不变；AOI 保留 View；真退役停止显式循环、非 scope 空间脱父、世界 FX 独立、同 ID 不串句柄。 |

- 最终确认 **26 个实际工作树运行时与测试源文件**逐个与隔离运行输入字节一致；相对路径及 SHA-256 排序清单的聚合 SHA-256：`e489bee57b7b9a1ceb3dc96a7004b732fe4fdebfa4ce773c4f29eb73d9f430b9`。未把临时工程的 asmdef 减配、启动脚本或替身写回主项目。
- 最终 PlayMode XML SHA-256：`ed9a96ae10acb4f0369ebd4949b4856cd95943111d9a88040096fa7727fb30fb`；最终 EditMode XML SHA-256：`ad142dce2196e88071b1a49d385b5b4084d9e3ba5ce46a4dea7d1979b355e213`。

**未接边界：**

1. 技能阶段、技能事件派发与预播对齐由技能系统处理，本轮未实现。
2. 真实网络观众身份／控制权变更的业务入口未接；仅接表现接口，并用可控业务输入验证。
3. 镜头事件与后处理型屏幕 FX 未接，不把它们塞入普通 FX。
4. 没启动主工程 Editor 测试、没跑全量或大规模性能压测；复杂非粒子媒体补播仍按已经确认的能力边界处理。

生产接线只应用逐文件核对过的 Mac 当前基线；未暂存、未提交或推送，无关文件未被这轮操作改写。单元测试和组合测试的计数按批列出，避免把相同用例前后复验叠加。

## 终审修复与本地合入回执（12 月 16 日）

- 已合入普通 FX：定点世界 FX 的显隐跟随由配置决定，默认不跟随；显式场景作用域随旧会话关闭，迟到租约不激活且只归还一次。修复换模 OnEnable 懒建表现、首模前空槽使用实体逻辑坐标，以及粒子恢复同时保留美术原速和独立 Clip In。普通武器未改。
- Mac 完整源码隔离 Unity 2022.3.62f3c1 定向验证：EditMode **34/34**、PlayMode **8/8**，含新增 **9** 例；其中 4 个粒子用例覆盖晚到／AOI 恢复和 Clip In，另有 5 个世界 FX、场景会话和模型用例。修正了两个测试夹具，把场景测试和探针放到正确阶段，没有放宽生产规则。合入后 **19 个文件**与隔离验证输入逐字节一致，暂存区和无关工作区状态没变；未动主 Editor 或跑全量。
- 真实项目没有找到调用旧 PlayAt 的生产代码，也没有实际地图业务调用场景会话的入口。明确场景归属的定点 FX 用场景作用域，地图业务应在卸载前关闭对应会话；等业务接入后再验。全局隐藏暂存根是后续 TODO，不在本轮实现。未接技能、屏幕 FX、服务器接线或性能验证。
- 当前 HEAD `59cf250` 仍缺此前未入库的实体／FX 前置，因此本轮不能当作可独立构建的提交；未暂存、提交或推送。
- 复核 SHA-256：合入补丁 `ec26a81c009565033c7000c82f6dec61e00e40c767ae66853ad1623e175c95c9`；测试夹具增量 `b515c74c8f939d443a1cf6876c37e3adbadca72451e371a9f601190496e55491`；EditMode XML `6da6d103e99f071d05490d1a616a31a7cab3f8c912b28f95ba5b2a8a234f8b88`、PlayMode XML `6ad263798e942e91060cbf5adc76a35f7bc5a26e579af19f359eb48476747213`。

## 增量：模型未就绪隐藏暂存及失败

- 目标：在绑定目标模型未就绪且没有可用挂点时保留同一 FX 借用；就绪后迁到实际绑点，不重播、不漏光、不复写美术 Prefab 局部姿态；终止只归还一次。换模候选失败时不打断旧有效模型和旧 FX。不改技能、网络、武器、屏幕特效；不启动主 Editor 或全量。
- 分工：彪子负责 AppMain 常驻隐藏根、SessionManager 注入与启动／关闭验证；狗子负责播放器暂存与租约，强子负责发出真实模型的等候／失败／就绪状态和外锚迁挂。按当前本地代码保存各自原始基线，不用 HEAD 覆盖。
- 接缝：`FxPoseState.WaitingForModel` 只指依赖目标模型且尚无可用绑定；`ModelLoadFailed` 明确终止无可用绑定的请求。模型就绪时先解析合法挂点并迁移外锚，再通告播放器允许首激活。即使就绪，仍按原 AOI、角色显隐、观众以及原始触发时钟决定显示；原缺目标或空槽默认根的区别不变。
- 验收：真 Unity 检查启动常驻根未激活、卸普通场景后仍为同一根、关服后销毁；然后检查 FX 先到、模型到达仍不获显示、模型候选失败保旧／重试换新、已停止和过期请求迟到只归还一次。夹具和生产差异（若有）单列。
- 最终验收由狗子、强子对同一冻结候选分别实际复验，Mac 隔离 Editor 窗口串行使用；两份回执都通过后才合回，音频不在本轮。

### 隐藏暂存增量：本地合入与双人独立验收（12 月 16 日）

- Mac 完整源码隔离 Unity 2022.3.62f3c1。狗子和强子**串行、各自实跑同一冻结版本**，每人 EditMode **43/43**、PlayMode **10/10**，无跳过；这两次是复验，不叠加成 106 个不同用例。冷启动阶段另单跑常驻根 1/1，预组合 PlayMode 4/4 都包含在最终覆盖，不另计通过数。
- 真实验证：初始隐藏根初始化只建一个，卸场仍是同一根，关闭后销毁；模型先未就绪、FX 到达不会 OnEnable，最终迁同一外锚／实例且保留美术局部 TRS，仍受独立 AOI／观众／配置显隐判断。真实粒子在暂存不模拟，逻辑时钟走过 2 秒，允许后从同一进度补播；无精确定位的资产仍走既定降级。首次模型失败／宿主真退役的无限等待结束，已停、超期及空租约只归还一次；恰到期但尚未 Tick，模型完成前置检查不迁挂。候选失败保留旧模型与旧 FX；过时模型回调不抢占当前请求，重试走新请求。
- **已回写 Mac 工作区**；17 项目标读回与冻结版逐字节一致，原暂存区、其它文件状态和武器现有处理逻辑保持原样。没有启动主 Editor、没有跑全量、没有暂存／提交／推送。未覆盖真实地图业务接线、技能、网络、屏幕效果、以及复杂非粒子素材或真机 GPU／性能；音频不是这轮范围。
- 冻结输入清单 SHA-256：`fca775acf174c2683b81cd714c618a8ac994bfcc7ec1ec04b0b9336590d94e55`；实际回放补丁：`96d977cccdb27f9b44e86c3abac415290d4d54679f48b59d9343efd43f27f420`。狗子 Edit／Play XML：`50459fc259ab92c8d41a0a45841e046d323997bf016c2c014e8084f2771871f1`／`040196bbb55cd2a83eda7c8425cbd8faf1fd54381d95a9ba30d1f80f583187e9`；强子 Edit／Play XML：`cde36738f6e2e961eb20fab0549fa297ef15dd3dbaba4139c1ad3d17406eb92f`／`7f698565af6f3245c09dd8017d1e4124df8ca4aabf45d2f78446d79f8668f2cb`。

### FX-024 首版：片内起点与模拟时间分开（12 月 17 日）

- 目标和范围：复用已有 `FxPlaybackSettings.ClipInSeconds`；不迁 Timeline、不改真实地图/技能接线，不改变资源估时单位、逻辑到期、AOI 或不支持 seek 的既有降级。先测原生 Unity 的传参，再按实际播放入口做回归。
- 变更：`FxPlayer.Playback.cs` 把 Clip In 素材起点和经过发射延迟后的实际游戏秒数分别传给 `FxParticlePlayback.cs`。第一段按 1×采样，随后恢复运行倍速（美术原速 × 配置倍速），第二段只传实际经过秒数；采用既有固定步长。零值不做额外素材采样。扩展 `FxPlayerPlaybackTests.cs`，同测首播和迟到的不能 seek 路径。
- 复核与验证：同一个 `~/unity/Project3D-Fx-Validation`，Unity 2022.3.62f3c1。原生时钟探针 4/4；播放器真粒子 EditMode 回归 31/31（总 35/35）。覆盖 0/非零 Clip In、不同美术原速、配置倍速、等待发射、晚到与 AOI、原时钟到期、默认跳过及显式从头。前一次运行将 MonoBehaviour 探针误放 Editor-only 测试程序集，导致夹具错误，不计通过。最终 XML SHA-256 `ed45be705efcc79c82369483c4ab78270b77bc18194dafb32df23b2fa6c3835a`，三个改动源与主工程逐字节一致。
- 验收状态：作者定向验证通过，待狗子独立交叉复核、Lei 验收。隔离编译使用实际 FxPlayer／绑定／粒子源码及 Unity 组件，外围资源服务、实体入口不接、使用替身；未跑主场景、Player、复杂素材视觉一致性或性能。未提交／推送。下一步仍按反馈跟踪表分项推进。

### B02／FX-009：第一次有效挂载锁体型（12 月 17 日）

- 目标：请求、资源交付前预读、隐藏暂存都不提前锁体型；实际有效挂载时取样一次。隐身和观众只影响显示；随后换模、恢复可见、体型再变均不重新取值。
- 变更仅在 FxPresentationBindings.cs 及 FxPresentationBindingTests.cs；首个有效外锚绑定提交后取样，挂载后通知读取同一份冻结值。持续跟随与不跟体型不变；未扩展随身公开接口。
- 同一隔离 Unity 2022.3.62f3c1，真实 Transform／Renderer／ViewSocketMap：合跑 47/47（12 绑定、31 播放器、4 原生时钟）。用例覆盖模型先于 FX 交付、FX 先于模型、隐身中挂载、变体型/换模/解除隐身后仍保留冻结值。首次试跑夹具把 ViewSocketMap 放进 Editor-only 程序集，重新按 Runtime MonoBehaviour 布置后全过。验证输入与主工程目标文件逐字节一致，XML SHA-256 b9dc120512104a774ae135ae101055f93609b94a675e20626cfaea47b8de2c3d。作者通过，待狗子独立互验和 Lei 验收；未跑主场景或发行业务。

### 随身 FX 公开位姿入口：阿福 2C 最小合入（12 月 17 日）

- EntityPresentation.PlayFollowing 新重载接收 FxFollowingPlacement：随身位置、朝向、局部偏移、逐轴倍率和体型模式；旧入口使用同一路。缺失或跨运行上下文的施放者正常跳过，不借资源。现有生命周期归属及显隐参数未改，不含私人观众、固定世界锚点只跟朝向、配置 Lint 或生产技能/地图调用。
- 旺财与阿贵静态复核。阿福用唯一隔离工程的真实 EntitySession、资源服务和 PrefabView，PlayMode 定向 1/1；检查偏移/旋转/XYZ、美术根局部位置、无效或跨上下文目标不借资源、显式归属退役回收。不是主场景或成品素材验收。
- 三份本次 C# 源和冻结的同批其他 294 份现有 C# 源，合入后逐字节相同；也确认 B02 绑定实现是同一版。XML SHA-256 c2bcd2dc623a15d935e193fa61ccceeb18e3dd5d6ead0b2283a488ebdab62662，未提交/推送，待 Lei 验收。

### AOI 会话级模拟开关：彪子实现、强子独立互验（12 月 17 日）

- 已合入 Mac，默认开启；SessionManager 给同一会话的 FxPlayer 配置。关闭时只隐藏已经启动的随身粒子；保持播放进度、自然尾和原到期，不因返回重播；没通过首次交付可见门的借用不会激活。世界 FX、显隐/观众条件、技能和生命周期接线不改。
- 作者与独立批分别 EditMode 48/48、真实帧 PlayMode 1/1（不是相加的不同用例）。强子 EditMode 先产出 XML，测试后的进程退出卡住，只对已出结果的本轮隔离进程 TERM；PlayMode exit 0。真实 SessionManager 配置静态编译，不宣称实际会话/主场景已实跑。阿贵静态反审，合入的 5 文件与冻结候选 SHA manifest 逐一一致。

### Stars-X 阶段 FX 配置转换与底层失败交付（12 月 17 日）

- 新增外围 FxStarsConfiguration 适配：只解析已有运行导出的普通阶段 Fxs[] 单条记录，转换已确认的毫秒、位移/角度/倍数、显隐和观众等；FxStarsConfiguration 不订阅技能、地图、实体生命周期，也不从名称猜真实 Addressables 地址。新增字段用既定默认；保持估算与正式时长分开。内嵌 Buff/命中效果、镜头分类、批量业务绑定不在本适配验收范围。
- 狗子独立复核锁定源及原始样本；发现内嵌零时长（Bullet_117022 BoY 罩子）的生命周期反例后，候选收窄并加入拒绝案例。最终范围版解除静态阻断。真实阶段导出样本、显式 0/false 与缺省、Clip In、非法倍速/镜头、同步及异步资源借用失败均有用例。
- 同唯一隔离 Unity 2022.3.62f3c1，最终合跑 EditMode 58/58（含该配置/失败用例 6 项），XML SHA-256 ea91e6f328b16b0fcb7466c7bed54a70db67d403ecc83dc406bc10c4c0745cbd。两份运行时/测试 C# 和对应 meta 已回写至 Mac 主工程并逐字节核对。外围实体与 Addressables 由受控夹具模拟，不代表真实技能、地图、主场景或成品素材验收。未提交或推送，待 Lei 验收。

### 独立显隐来源与私人观众的公开入口（12 月 17 日）

- 新增随身 PlayFollowing 显式 FxVisibilitySettings 入口；保留旧重载的默认可见性及宿主登记语义。世界 FxWorldVisibility 外观保持原行为，与随身共享同一值规则；挂载宿主、播放朝向用的施放者、显隐来源、CasterId、传入的当前 Owner/Viewer 各自独立。随身入口会在借用前拒绝异上下文或已关闭的显隐来源。源移除保留末态，不拥有 FX，也不触发 Stop。
- 真实 EntitySession 与世界回归 PlayMode 合批 5/5：Caster、Owner、CasterOrOwner、旧随身入口、旧世界公开显隐。验证缺 viewer、Owner/Viewer 更新、跨上下文拒绝不借用、显隐/AOI 分层和来源真移除。阿福对三份实际候选独立静态复核无阻断；旧调用若曾用裸 default 位置参数表示可选 caster，改用命名 caster: null 或 default(EntityPresentation) 可消除源码重载歧义，当前项目未用该写法。
- 3 文件合入 Mac 后与测试输入逐字节一致；XML SHA-256 ee9303bd2fbe3d29a37ea94226b243a403ade8e97df2e9eb430230da0b7be6fd。真实上层网络身份订阅、地图、技能、成品素材和主场景不是本轮定向结果；未提交或推送。

### FX-021：观众只在 Play 判一次（12 月 18 日）

- 观众匹配从运行态显隐拆出：Play 在登记、绑定和借用前按调用方提供的 self/Builder/Owner 判断，未命中返回无效句柄。已获准的在途及活动特效不随身份变化；新播放按当前传入值判断。AOI 与状态显隐继续动态。旧世界身份容器保持入口兼容，只在新 Play 读取，不订阅；随身新显式入口 PlayFollowingWithVisibility 不改旧重载集合。
- 原唯一隔离 Unity（2022.3.62f3c1）EditMode 54/54、PlayMode 6/6。阿福独立核对 XML、覆盖和 11 份输入哈希，无阻断。合入前主工程 11 份均匹配冻结底稿，合入后 11 份与测试候选完全相同。Edit XML SHA e8c13537e2a5f1e1d896eaf6ab344eb988e26f40ef25cf3630775afd69f8bac3；Play XML SHA 9a1d52dd59f615044516318d353993b9e0e5be8ee5e007e8973555836b8e9778。
- 定向结果不等同真实地图、技能、网络身份或成品素材验收。主工程 Editor 未主动打开或操作，未提交或推送，待 Lei 验收。
