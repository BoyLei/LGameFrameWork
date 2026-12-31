# Stars 相机与屏幕效果参考实现

核对来源：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。本页记录原项目实现，不作为 Project3D 的接口设计或插件选型。

## 震屏和镜头偏移

```mermaid
flowchart LR
    A["技能 FX 帧"] --> B["SkillStage 分流"]
    B --> C["Impulse 事件 → CameraShakeEvent"]
    C --> D["Cinemachine 虚拟相机修正"]
    D --> E["Brain 写真实世界相机"]
    B --> F["Offset 事件 → 临时 Follow 锚点"]
    B --> G["普通 FX：另一路"]
```

- **配置和样本。** `Assets/DevTools/SkillEditor/Scripts/SkillEditorUtils.cs:337–340` 识别 `Impulse_` / `CameraOffset_` 前缀。`Assets/Res/Config/Skill/Bullet_102051.json:313–317` 的 `Impulse_skill_11005` 确实开启 Impulse；该样本没开启 Offset，未找到开启 Offset 的导出正样本。
- **技能帧路由。** `Assets/Scripts/StarGame/Game/Skill/SkillStageFrame.cs:206` 发起播放；`SkillStage.cs:1153–1177,1224–1233` 以零进度作为相机事件的起播点。非零进度恢复时，Impulse 发停止，Offset 跳过；普通 FX 走其自己的回调。该停止方法没有独立的 Offset 停止分支。
- **震动执行和结束。** `Assets/Scripts/StarGame/Service/CameraShakeManager/CameraShakeManager.cs:72–79,352–378,444–451` 监听事件，并对主角或怪物来源放行。相邻的 `CameraShakeEvent.cs:14–52,82–145` 用实体 ID + 效果名替换同键播放，异步从池取 emitter，在本地主角位置发 impulse，按素材定义时长定时关闭；停止后资源晚到则归还，不再播放。
- **输出。** 仓内 `LocalPackages/com.unity.cinemachine@2.8.4/Runtime/Impulse/CinemachineImpulseManager.cs:356–404` 对通道相符的有效事件叠加平移、组合旋转，并剔除过期事件；`CinemachineImpulseListener.cs:195–222` 写虚拟相机的位置与旋转修正；`Runtime/Behaviours/CinemachineBrain.cs:876–885` 把最终状态写到实际相机。未见该样本的 emitter Prefab 或场景监听绑定，实际通道、曲线和实机表现未验证。
- **镜头偏移。** `CameraShakeManager.cs:88–153,337–347` 读出资源中的方向、距离和进/停/回时长，用临时 Follow 锚点，回程结束恢复主角目标。此处是代码路径证据，不是样本运行结果。

## Timeline 屏幕特效与转场白场

```mermaid
flowchart LR
    A["Timeline：屏幕特效事件"] --> B["TimelineManager"]
    B --> C["UIManager 异步加载效果 Prefab"]
    C --> D["挂到 UIRoot；关闭时销毁"]
    E["场景流程：转场白场"] --> F["LoadingView"]
    F --> G["WhiteBlock CanvasGroup 淡入淡出"]
```

- **Timeline 路径。** `Assets/Scripts/StarGame/Service/TimelineManager/TimelineEventDefine.cs:17,62` 把「屏幕特效」映射为 `SetScreenEffect=8`；`TimelineManager.cs:83,303–320` 注册并处理事件，将第一个参数拼为 `ScreenUIEffects/<名称>`、第二个参数 `1` 作为显示标志，再调 `SetScreenUIEffect`。实现会读两个参数，但入口只检查了至少一个参数。 `Assets/Scripts/StarFramework/UI/Framework/UIManager.cs:573–617` 按路径去重、异步加载、挂在 `UIRoot.UIROOT` 并置为第一个同级节点；关闭时销毁实例并移除记录。`GameManager.cs:4417,4422` 有同一 API 显示和关闭 Dream 的调用，不能拿它当作 Timeline 已配置 Dream 的样本；未见闪白走这条 API。
- **独立的闪白实证。** `Assets/Scripts/StarGame/Service/ScenesManager/StarScenesManager.cs:430` 实际调用 `Loading.OnPlayWhiteDOFade(true, 1f)`。`Assets/Scripts/StarGame/LoadingView.cs:69,514–557,587` 读取 `WhiteBlock` 的 CanvasGroup，调 alpha 做白场淡入淡出，并调用 HUD 隐藏流程。它不改相机位姿；不是已证实的战斗闪白或通用 Timeline 闪白。
- **HUD 边界。** `UIManager.cs:124–133` 从逻辑上的 `UICam` 取 UI Canvas；`Assets/Scripts/StarGame/Service/CameraManager/CameraManager.cs:578–585` 从 `StarWorldCam` 取 Brain。固定版本缺少实际场景或 Prefab，无法证实 Canvas 的 Render Mode、相机父子层级和 URP Camera Stack；不能据此断言所有 HUD 都不会震动。

## 两张总览图

范围：固定提交中已追到出口的屏幕呈现路由；已注册但无实现的事件、缺失的素材和实际绑轨不算作验证过的效果。图中只描述 Stars。

```mermaid
flowchart LR
    T["Timeline 事件"] -->|"屏幕特效／报幕"| U["UIManager：ScreenUIEffects Prefab"]
    T -->|"黑屏"| B["任务模块：BlackMovie 配置 → BlockWidget"]
    T -->|"震屏"| I["Cinemachine Impulse"]
    T -.->|"Blur：有入口，未执行模糊"| X["无模糊输出"]
    W["场景转场"] --> F["LoadingView：WhiteBlock 白场"]
    S["技能 FX 帧"] -->|"Impulse"| I
    S -->|"Offset"| O["临时 Follow 锚点，回程恢复"]
    E["GameEffect：屏幕特效参数"] -->|"Shake"| J["CameraShake：旧事件链"]
    E -->|"Zoom"| Z["GameCameraFeel：目标 FOV"]
    I --> C["世界相机"]
    O --> C
    J --> C
    Z --> C
    U --> H["UI 层"]
    B --> H
    F --> H
```

```mermaid
flowchart TD
    A["剧情／全局功能调用 PlayTimeline(id)"] --> B["读取配置，拒绝重复播放"]
    B --> C{"TimelineType"}
    C -->|"0"| D["在场景中找节点"]
    C -->|"1"| E["异步加载 Timeline 资源并实例化"]
    D --> F["取得子节点 PlayableDirector"]
    E --> F
    F --> G["BaseTimeline：准备 Brain、按条件绑定 Player 动画轨"]
    G --> P["PlayableDirector.Play"]
    P -->|"具备对应轨道绑定时"| V["Cinemachine Shot → 虚拟相机 → Brain → 世界相机"]
    P --> M["CustomEventMarker → Receiver → TimelineManager"]
    M --> U["UI：特效／报幕／黑屏"]
    M --> Q["相机：Impulse 震动"]
    M --> S["声音／角色挂点 FX 等"]
    P --> K["停止／跳过／定时兜底"]
    K --> L["恢复 HUD、实体与相机更新，按配置销毁 Director 节点，清播放索引"]
```

### 总览证据补充

- 入口：`Assets/Scripts/StarGame/Service/GlobalFunctionManager/GlobalFunctionManager.cs:1528–1547`；`TimelineManager.cs:514–605,706–727`。真实类型 1 配置例：`Assets/Res/LuaScripts/Common/Config/TimelineConfig.lua.txt:27–35` 的 2060101 指向 `TimeLine/GroupDisplay/FB_MengJ/Timeline06`，但该提交未收录其 Prefab/Playable，不能核实它实际挂了哪些轨。
- 播放前与结束：`BaseTimeline.cs:85–97,110–177,201–207,296–323,334–483`。准备阶段把 Brain 及其混合更新设为 LateUpdate，按条件给 Player 动画轨绑模型；正常停止、显式跳过、以时长加 0.1 秒计时兜底进入结束处理。结束恢复 HUD/实体/模型，Brain 更新设为 FixedUpdate（不是恢复先前保存的值）；`TimelineManager.cs:482–512` 清索引/对话队列，按配置退黑幕并设回 EaseInOut。未见结束统一清空 `SetScreenUIEffect` 的证据，UI 效果显隐另有事件。
- 相机轨：`Assets/DevTools/SkillEditor/Scripts/Timeline/StarCinemachine/StarCinemachineTrack.cs:23` 继承 CinemachineTrack；仓内 Cinemachine `Runtime/Timeline/CinemachineTrack.cs:18–21` 声明 Shot 和 Brain 绑定，`CinemachineMixer.cs:151,185–193,262` 设/撤相机接管。Stars 的剧情运行代码确认会准备 Brain，并不是每段都在运行时重绑相机轨；无法举证某个实际配置资源绑定了具体虚拟相机。
- 事件路由：`CustomEvent/CustomEventNotificationReceiver.cs:10–20` 接 Marker 并发布，`TimelineManager.cs:76–99,155–209,213–320,444–464` 分派音频、角色挂点 FX、震屏和 UI。Timeline 的黑幕由 `TaskHelper.cs:227–230` 通知任务模块，`Assets/Res/LuaScripts/LuaModule/TaskModule.lua.txt:182–202` 读取 BlackMovie 配置后打开 BlockWidget；报幕与 SetScreenEffect 同走 UI Prefab。Blur handler 只校验，没有实际模糊；没有现场配置证明 Timeline 驱动全屏后处理。
- 旧技能 FX 命名：`Assets/Scripts/StarGame/Service/LocalFxManager/Base/GameEffect.cs:517–588` 的「屏幕特效」处理的是 Shake/Zoom 两类相机事件。独立于 Timeline 直接发 Impulse 的路径；`Assets/Scripts/StarGame/Game/StarsCamera/GameCameraFeel.cs:213–252` 分别发相机摇动事件、发带目标 FOV 的 Zoom 事件。
- **屏幕效果 Prefab 自带 Timeline：未证实。** `UIManager.cs:580–615` 只异步载入、挂载和销毁 UI Prefab，没有取 Director 或显式 Play。Timeline 管理器确实支持载入带 Director 的**演出资源**，不能反推 UI 特效资源也带 Director。
