# Project3D：给执行模型和验收模型的指令词

这不是当前执行授权。以下文字给模型时，推荐复制 **共同约束 + 一张任务卡**；若由同一个高能力模型从头做，复制 **共同约束 + 总控指令 + 对应任务卡**。不要一次把整个仓库及日志喂给执行者。改完后，独立验收只给任务卡、diff、直接调用者和测试摘要。

## 共同约束（每次派工都附上）

```text
你在 Mac 本地 Project3D 工作树工作。上次评审基线是 main 的 0dcf9f06830139a50350d8fd0eca1715850ca36a，加当时未提交的 EntitySession 和未跟踪的 Motion / View Motion / Bullets / MovementArbitration。先读取 git status、实际 HEAD、涉及文件的 diff 及生效的项目标准。若当前源码与任务描述不同，给出路径和原因，先报告，别把旧问题当现状或重做已有修复。不要 reset、clean、stash、覆盖用户改动、提交、推送，不改全局标准。

你只负责本卡。先核对触发顺序、真实调用者与既有设计；只改影响该行为的最小函数和定向测试。若需要超出允许文件或修改 API / 协议，停在边界说明，不自行扩大。项目标准要求的约束、角色和生命周期保持现状。避免为兼容假想需求新增 Manager、Scope、引用账本、公共接口或生产测试探针；禁止靠吞异常或改断言获得“通过”。

测试按“输入序列 → 可观察行为”验收，不能只测内部字段或最后跑了多少条。先查 Editor 是否占用；EditMode 优先用项目现有 Tools/run_unity_tests.sh 的单一用例或最小过滤范围；PlayMode 用项目真实支持的入口，不占用正在工作的 Editor，不以托管或 EditMode 代替。环境阻塞或需扩大范围时标记未验证，不反复跑；明确是本改动导致的失败只允许一次定向修复和一次定向复跑。完整日志留原处。

回报格式：[任务 ID／基线]；[实际触发条件与代码路径:行]；[改动和未改边界]；[每条验收条件及测试名、结果、日志位置或未验原因]；[仍存在的限制]。只写关键事实，不声称跑了没跑的测试。
```

## 总控指令（推荐交给高能力主模型）

```text
按 R1 → R2 → M1/M2 → M3/M4 → D1 的顺序实施最小改动。先核基线；R1、M1/M2 和最终接线判断由你负责设计、收口和验收，R2、M3 和明确的测试样例可委派。不要让两个执行者同时改 MovementController 或 PathFollower。每组改完核新行为及回归边界，进行最窄对应验证；四个运动问题均交付后再跑一次已有 S01–S19 和新增场景。保留代码中当前资源、会话和逻辑/表现的归属。不接网络、AOI、正式 M4 业务或 AppMain，单实体集成等另行批准。最后按任务卡逐条给证据、列未验证事项，不提交。
```

## R1 · 资源关闭链（主线程负责关键生命周期设计）

```text
只处理资源服务终止时残留的 Pooled 账本记录。读 Assets/LGameFramework/AddressableResources-Source/DESIGN.md §4–6，限定源码在同目录 Runtime 下的 GameObjectPool.Get、ResourceManager.TrySpawn/Release、ResourceManager.Operations.ReleaseOwnedPools/BeginDestroy、ResourceRuntime 对应状态查询。回溯调用后，仅允许调整 ResourceManager 相关终止阶段代码和同测试程序集中的定向 PlayMode；若确有必要改其他层，先说明现有边界为何无法解决，不先改。

场景：借出 → 归还 → 托管对象仍在但 Unity 原生对象已销毁 → 同地址 TrySpawn 摘走死库存 → 资源轮转确认前调用 Release。先证实该路径剩余账本是否仍为 Pooled，以及清完池后如何回查池地址。修改的目标是终止阶段能正确处理已摘池的残留记录，不放宽运行期借还校验，不提前释放仍需保留的资产，不引入 OwnerRecord/Scope，不全局吞异常。

验收：真实 Unity 假 null 场景中 Release 不抛；用既有测试 provider 核对句柄释放配对，最好有另一资源以证明后续释放未被跳过；同进程 Init 后能再借还；普通池内存活和在途关闭不退化。不能仅写调用没抛而不核资源释放。
```

## R2 · 会话关闭门禁（可独立派执行模型）

```text
只改 Assets/Game/Runtime/Features/Entities/EntitySession.cs 的 RequestView 入口，以及 Assets/Game/Tests/EditMode 中已有的 EntitySessionLifecycleTests.cs 定向场景。只读对照同目录 EntityFactory.Retire、会话 Close 及 Docs/Entities/session-architecture.md。保留该工作树其他修改，不把 EnsureOpen 移到整个工厂、不限制 TryGet/清理，不改变退出顺序。

构造 A、B：A 的 OnEnd 被同步调用时，B 仍活动且无 View；在该回调对 B RequestView。先核实当前场景可进入，再恢复/修正入口门禁。预期：会话已开始关闭，请求在尝试 Spawn 前被拒绝，资源调用数不增加；正常开放时的 RequestView 仍可申请。验证的是 RequestView，不用现有 Create 重入用例替代。
```

## M1/M2 · 移动 pending 仲裁（同一执行者，现有协议不变）

```text
只改 Assets/Game/Runtime/Features/Entities/Motion/MovementController.cs 的相关入口与 pending 消费点及 Assets/Game/Tests/EditMode/MovementArbitration 的用例。只读 PathFollower 入口和 Docs/Entities/movement-sync.md §4.2–4.4、§6。若必须改变 PathFollower API，先停并汇报，不自作主张。不要接 M4 到业务入口；不更改锁内位移、技能、地形或服务端协议。

先 M1：区分“还没收到 index”与“显式 index=-1”。锁内路点 → stop → 解锁 → tick，必须静止且旧路不复活；锁内只有首次路点 → 解锁 → tick 仍静止，收到配对的正 index 才开始走；stop 后收到真正的新路径与有效 index 则仍能走。保留已有同路径推进与锁内无位移约束，不无条件清整批 pending。

再 M2：Forced/击退期间普通坐标 X=2 入 pending，未锁时强同步 X=20，随后无新输入的一次上锁/解锁，位置仍是 20。只淘汰早于已应用强同步的旧普通校正；更新的普通校正与锁内强同步/技能原点的既定次序不受影响。验证 ClientPosition 实际变化，不只检查日志或 pending 标志。
```

## M3/M4 · PathFollower（同文件，先后做）

```text
只改 Assets/Game/Runtime/Features/Entities/Motion/PathFollower.cs 和 Assets/Game/Tests/EditMode/MovementArbitration 的对应场景；可以读 MovementController 的入口和 tick，不改变它。如 M1/M2 尚在修改同一调用链，等其工作快照稳定再验。

M3：延后的新路径先整体在当前运动方向身后，旧段走完到安全点之前收到新路径 index=2；构造点 0/1 比点 2 更近。接入必须使用已经保存的 index，而不是读取被 ClearDeferredReplan 重置的字段。验收实际接入目标/经过的点不回到已消费的 0/1；不能只看 LastPathIndexHint，也不能把测试 index 设为 0。

M4：自然走完 A→B 后收到同前缀 A→B→C 及指向 C 的有效 index，从 B 继续走到 C；仍在活动段时追加不截断当前段；重复同长路径不重启；显式停止后的旧追加不复活；每 tick 位移不超过速度 × dt。只补自然耗尽后的合法续接，不重写路径合并和重规划算法，不引入 PathId。
```

## D1 · 生产默认不采集逐帧明细

```text
仅处理 Assets/Game/Runtime/Features/Views/Motion/ViewSync.cs 与 Assets/Game/Runtime/Features/Entities/Motion 下 EntityMotion、Diagnostics/PositionWriteLog 的诊断调用，以及现有 MovementArbitration 测试装配。先查 PositionWriteLog 当前调用者。优先沿现有构造/注入路径让默认生产装配不采集明细，测试显式带 recorder；不要新加通用日志服务、额外派发层或面向生产的测试查询 API。

验证：关闭时，静止帧、冻结帧和正常移动不会累计明细，但逻辑位置、视觉偏移与冻结行为不变；显式开启时，现有诊断断言和观察点继续工作。仅报告明细记录变化，不据此宣称“零 GC”。不改子弹墓碑、渲染或网络。
```

## 只读独立验收指令

```text
你是验收者，不写代码。输入是本次任务卡、diff、直接调用者及测试摘要。先确认改动只覆盖任务卡，未抹掉已有工作树修改。逐条核对“触发 → 可观察结果 → 测试证据”；只有通过数量、截图或内部字段不能证明契约。优先查：是否让关停跳过其他资源、是否改变业务告警入口、取消是否破坏其它消费者、路径是否从已消费点重走、是否把测试观测塞进生产、关闭日志是否顺带改了状态。

指出具体遗漏和代码行，分“必须返工／建议／未验证”。若未跑 Unity，明确说静态；若 PlayMode 环境不具备，不签收 R1 的运行验收。不要重写实现、增加范围或另行提交。
```
