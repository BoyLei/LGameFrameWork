# FxPlayer 历史评审 1.0：早期播放计划

> 原样保留旧评审，不作为当前方案。参见 [现行 FX 设计](../../../Entities/fx-player-design.md)。

## 历史评审图：早期播放计划、类图与时序（已被现行三图取代）

以下内容保留早期方案的来龙去脉，**不作为实现要求**。其中 `FxPlayer.Rebind`、播放器主动迁挂、实例等同句柄、结束即归还等描述均不覆盖现行方案。

### 历史建议类图（不适用）

```mermaid
classDiagram
    class SessionManager
    class FxPlayer {
        PlayAt()
        PlayFollowing()
        Stop(handle)
    }
    class FxInstance {
        handle
        optionalHost
        optionalSocketId
        attachmentAnchor
    }
    class EntityView {
        current
        standby
    }
    class EntityPresentation
    class PrefabView
    class SceneCaller
    SessionManager *-- "1" FxPlayer : 同一运行上下文共享
    FxPlayer *-- "0..*" FxInstance : 唯一播放记录
    FxInstance --> "0..1" EntityPresentation : 可选跟随宿主
    EntityView *-- "0..2" PrefabView : 主模型双槽
    EntityView *-- "0..1" EntityPresentation : 同步换模与退出
    EntityPresentation --> "0..1" PrefabView : 持有武器租借
    EntityPresentation ..> FxPlayer : 同步槽点来源或停止跟随 FX
    SceneCaller ..> FxPlayer : 持句柄并在退场时停止
```

### 历史播放计划与装配（不适用）

下列早期装配图保留供参考，主图以本轮“两层播放契约与 FxPlayer”为准。

### 整体架构图

```mermaid
flowchart LR
    A["技能 / Buff / 场景：解析宿主、定触发和停止时机"] -->|"FxRequest：已解析宿主或世界点位"| P["Sessions.Fx：共享 FxPlayer"]
    A -->|"持句柄，按业务需要 Stop"| P
    A --> C["相机模块：震动与偏移"]
    L["配置 lint：两个持续朝向互斥"] -.-> A
    V["EntityView：当前 / 备用模型"] -->|"换模交付"| E["EntityPresentation：武器与槽点"]
    E -->|"换模 / 退场通知"| P
    P --> R["资源服务：借用／取消／归还"]
    S["真实槽点、角色平移根、瞄准源（只读）"] --> P
    P --> M["外层挂点：唯一姿态写入目标"]
    M --> F["FX Prefab 根：保留美术 local TRS"]
```

### 播放与装配流程图

```mermaid
flowchart TD
    A["收到请求 → 生成播放计划，登记句柄和既定触发时钟"] --> B["异步借用，等待宿主或挂点就绪"]
    B --> C{"仍为有效请求，且未过期？"}
    C -->|否| D["跳过显示；归还已交付实例"]
    C -->|是| E["解析并缓存槽点；未指定走根，指定但缺失才告警"]
    E --> N{"是否需要独立求解世界姿态？"}
    N -->|否| H["普通挂载：由层级继承；仅跟位置取一次槽点，之后随角色根平移"]
    N -->|是| J["主动更新：动画后分别读位置与朝向源，写外层挂点"]
    H --> V["就绪才显示；按触发时钟的已过进度补播，不重启有效期"]
    J --> V
    V --> X{"换模 / 结束"}
    X -->|普通槽点挂载| Y["迁外层挂点，保留本次播放"]
    X -->|主动更新| Z["更新缓存槽点引用，不迁外层父节点"]
    X -->|停止 / 到期 / 所属生命周期结束| K["先摘记录和更新列表，再取消或归还"]
```

### 最小类图

```mermaid
classDiagram
    class FxRequest {
        已解析宿主或世界点位
        资源地址及挂载输入
    }
    class FxPlan {
        PositionSource
        RotationSource
        MountPath
        局部偏移及播放参数
    }
    class FxInstance {
        句柄及触发时钟
        外层挂点与实例借用
        缓存引用及在途状态
    }
    class FxPlayer {
        Play(request) Handle
        Stop(handle)
        Rebind(presentation)
        UpdateActivePose()
    }
    class EntityPresentation
    class EntityView {
        current
        standby
    }
    FxPlayer ..> FxRequest : 创建计划
    FxPlayer *-- FxInstance : 唯一活动记录
    FxInstance *-- FxPlan : 本次播放的配置结果
    FxInstance --> "0..1" EntityPresentation : 匹配本次显形
    EntityView --> EntityPresentation : 同步换模与退出
    EntityPresentation ..> FxPlayer : 通知重绑或停止
```

位置和朝向各选一个来源，用值类型和枚举表达，不做 24 个组件。通常按节点树挂接；只有位置实时追槽点且朝向独立、固定位置却持续转向等组合才进入主动更新列表。时间轴、宿主解析与阶段退出由上层处理；可见对象、ClipIn 与恢复进度合成规则仍按需求清单待定。

播放有效期从约定触发时钟计算，不从加载完成或宿主可见时重新起算。只有实例、挂点就绪且仍有效才显示，按已过进度补播。未来实现先验普通挂载与换模，再验主动姿态更新。

### 详细 UML（提议接口，未实现）

```mermaid
classDiagram
    class SessionManager {
        +FxPlayer Fx
    }
    class EntityView {
        -PrefabView current
        -PrefabView standby
    }
    class EntityPresentation {
        -GameObject modelRoot
        -PrefabView weapon
        ~Rebind(GameObject root, string address) void
        ~Close() void
    }
    class ViewSocketMap {
        +Find(string socketId) Transform
    }
    class PrefabView
    class FxPlayer {
        -List~FxInstance~ active
        -List~FxInstance~ poseUpdates
        +Play(FxRequest request) FxInstance
        +Stop(FxInstance handle) bool
        ~Rebind(EntityPresentation presentation) void
        ~StopFollowing(EntityPresentation presentation) void
        ~UpdateActivePose() void
        ~Close() void
    }
    class FxRequest {
        +string Address
        +EntityPresentation Host
        +string SocketId
        +FxPoseInput Pose
        +FxAppearance Appearance
        +FxTiming Timing
    }
    class FxPlan {
        +FxMountPath MountPath
        +FxPoseInput Pose
        +FxAppearance Appearance
        +FxTiming Timing
    }
    class FxPoseInput {
        +PositionSource Position
        +RotationSource Rotation
        +Vector3 WorldAnchor
        +Quaternion InitialRotation
        +Vector3 LocalPositionOffset
        +Quaternion LocalRotationOffset
        +FxAimTarget AimTarget
    }
    class FxAimTarget {
        +EntityPresentation Target
        +string TargetSocketId
    }
    class FxAppearance {
        +BodyScaleMode BodyScale
        +Vector3 AxisScale
        +bool FollowHostVisibility
    }
    class FxTiming {
        +TriggerTime
        +Duration
        +EmissionDelay
        +ClipIn
        +Speed
        +bool Loop
    }
    class FxInstance {
        -FxPlan plan
        -FxState state
        -PrefabView borrowedFx
        -Transform outerAnchor
        -Transform cachedHostSocket
        -Transform cachedAimSocket
        -sampledBodyScale
    }
    class FxMountPath {
        <<enumeration>>
        Hierarchy
        ActivePose
    }
    class FxState {
        <<enumeration>>
        Pending
        WaitingForMount
        Playing
        Ended
    }
    SessionManager *-- "1" FxPlayer : 共享
    EntityView --> "0..2" PrefabView : current／standby
    EntityView --> "0..1" EntityPresentation : 同步交付新模型
    EntityPresentation --> "0..1" PrefabView : 武器借用
    EntityPresentation ..> ViewSocketMap : 解析槽位 ID
    EntityPresentation ..> FxPlayer : 换模与退场通知
    FxPlayer ..> FxRequest : 创建计划
    FxPlayer *-- "0..*" FxInstance : 唯一活动记录
    FxPlayer ..> FxInstance : 主动列表引用同一记录
    FxInstance *-- "1" FxPlan
    FxInstance --> "0..1" EntityPresentation : 本次显形宿主
    FxInstance --> "0..1" PrefabView : FX 实例借用
    FxInstance --> FxState
    FxPlan *-- FxPoseInput
    FxPlan *-- FxAppearance
    FxPlan *-- FxTiming
    FxPlan --> FxMountPath
    FxPoseInput --> "0..1" FxAimTarget
    FxAimTarget --> "0..1" EntityPresentation : 只读目标表现
```

### 详细播放与回收时序（未实现）

```mermaid
sequenceDiagram
    participant U as 业务调用方
    participant P as FxPlayer
    participant I as FxInstance
    participant R as PrefabView／资源服务
    participant E as EntityView／EntityPresentation
    participant A as 外层挂点
    U->>P: Play(request，含约定触发时钟)
    P->>I: 生成计划并登记
    P->>R: 请求借用
    P-->>U: 返回本次播放句柄
    alt 交付前停止／退场／会话关闭
        P->>I: 标 Ended 并摘记录
        P->>R: 取消请求
        opt 迟到的成功交付
            R-->>P: 实例
            P->>R: 直接归还，不挂接或显示
        end
    else 收到正常交付
        R-->>P: 借用结果
        alt 失败或就绪时已过期
            P->>I: 结束并摘记录
            P->>R: 若已有实例则归还
        else 等到挂载有效且仍未过期
            P->>E: 解析并缓存槽点，指定却缺失才告警
            alt 普通挂载
                P->>A: 按跟随模式选择父节点
            else 主动更新
                P->>A: 稳定根下初始化世界姿态
                P->>I: 加入主动更新列表
            end
            P->>R: 依触发时钟的已过进度补播并显示
            opt 宿主或瞄准目标换模
                E->>P: 交付新模型
                alt 直挂且槽点受影响
                    P->>A: 迁挂，保留同一次播放
                else 主动更新引用受影响
                    P->>I: 改缓存引用，不迁父节点
                end
            end
            loop 只有活动的主动更新项
                P->>I: 动画后读取位置源与朝向源
                P->>A: 写一次世界姿态
            end
            U->>P: Stop，或到期／生命周期结束
            P->>I: 标结束，先摘活动记录与更新列表
            P->>R: 分离并归还 FX 实例
            P->>A: 释放外层挂点
        end
    end
```

换模不重播、不续时、不换句柄。美术 FX 根的 local TRS 保持原样；真实槽点只读。世界 FX 不因施法者退出自动停，所属场景按句柄收尾。

