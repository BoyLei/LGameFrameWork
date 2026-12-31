# 角色动画核心与 Animancer Pro 验收回执

本轮合入每角色 `AnimationPlayer` 与 `AnimancerProBackend`：位于 `Assets/Game/Runtime/Features/Animation/`，代码命名空间 `LGame.Game.Animations`，Pro 仅由适配程序集引用。动作读已发布的逻辑键，核心不引用厂商类型。改名避免与旧 FX 使用的 `UnityEngine.Animation` 发生名称遮蔽，未改 FX 文件。

| 验证 | 实际结果 |
|---|---|
| C# 9 核心契约 | 15/15。Idle/Move 更新和恢复、重复动作身份、旧／其他角色句柄不生效、缺资源保留当前动作、同步回调及失败行为。 |
| 真实 Unity 2022.3.62f3c1 Editor 隔离定向 | 7/7。真正的 `Animancer` 7.4.2.25，手动驱动图和实际骨骼曲线。包含 60ms 与 180ms 两种过渡（实际权重和骨骼姿态）、恢复到 0.34s、失败不抢占、旧尾帧隔离、连段中第三动作接管、自然结束回最新 Move、同片段另一个播放状态和独立角色。两种融合时长是不同测试，同片段和角色隔离并在覆盖项中。 |
| 文件读回 | 16 个新增文件（含文件夹和脚本的 meta）与实际 Unity 测试输入逐字节一致，没有覆盖原文件或修改 Git 暂存。 |

真实 Unity XML SHA-256：`08eefc192b872035178993c86d7939760037100a3fac6915934298a672ff0804`；合入源清单 SHA-256：`30a35cb63027ad978a1c00583f71345a31c8bb93836923621b8aa77e4e0a37a3`。上一轮强子的 macOS Player 探针证明厂商包能力，不等同于这套适配器做过 Player 构建。真实模型资产、业务接线、主场景、Root Motion、分层动作和联网尚未验／未接；本轮未启动主 Editor、未提交或推送。

下一步从实际角色表现入口接已交付模型的 Animator / AnimancerComponent 和动作映射，再接基础移动输入及真实技能动作帧；不要把前端接口通过误当作业务已接。参见 [设计说明](animation-player-design.md)。

## 模型交付与移动输入接缝

- `ModelAnimationBinding` 是可选的角色模型根组件。在根上配置同模型的 AnimancerComponent、Idle/Move 两个片段和移动标准速度；可选填写逻辑动作键到动画片段。角色模型先经 `PrefabView.cs:321–341` 绑上 View，再由 `EntityView.cs:197–229` 激活已成功交付的模型。组件只在同根的 View 已绑定、模型实际开启时构造播放器；模型关闭时注销旧动作结束回调。未加组件的现有模型行为不变。
- `ApplyMotion(MotionSnapshot, speed)` 当前只接受普通 Idle、摇杆和路径，不猜测技能、强制、冻结的姿态，也不写世界位置。全仓原有 `MovementController` 和 `ViewSync` 的构造接线只出现在 `Assets/Game/Tests/EditMode/MovementArbitration/TestMotionRig.cs:15–19`；真实游戏中的移动宿主和角色动画资产还没接，不能用测试装配冒充生产调用。
- 隔离真实 Unity PlayMode **3/3**：首模交付才起播、接真实 MovementController 快照 Move→Idle 且不写位移；异步换模保旧动作直至新模型成功，旧后端结束通知不影响新模型；既有换模失败仍保留旧模型。夹具使用独立测试片段，没有更改项目 Prefab/场景。回写三文件与隔离实测逐字节一致，没有更改 `EntityView`、`EntityPresentation`、`PrefabView`、`AppMain`、厂商、主编辑器或 Git 暂存。未接技能帧。
- 审核值：Unity XML `896e11b8cb58c054f1023a598fddf42a1b0f084a0d2a176d298c725084d413f1`；三文件清单 `459721f5f120ef9d429bc1d9711cc00ed86daccbfc7c4e0d168463d4279cbcea`。
