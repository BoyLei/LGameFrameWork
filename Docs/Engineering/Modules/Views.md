# Views 模块（game-views，legacy）

> 当前态交接，基线 Mac HEAD `08d90f7`（2027-01-01）。本页只做有限静态核对：未运行 Unity、EditMode、PlayMode、Player、CI 或任何测试，未检查 Mermaid 实际预览，未修改其他文件。模块状态仍为 `legacy`；已有实现和测试路径不等于本轮验收。

## 0. 导航

| 项目 | 内容 |
| --- | --- |
| 模块 ID | `game-views` |
| 状态 | `legacy` |
| 负责人 | 待指定 |
| 基线 | `08d90f7`（Mac 工作区静态读取） |
| 职责 | 通用托管 View 的借出、生命周期与资源凭证清理（`ViewFactory`/`ViewObject`/`PrefabView`）；模型挂点与绑定组件（`ViewSocketMap`/`ViewMonoComponent`）；普通 FX 的请求、资源租约和播放状态机（`FxPlayer` 等）；表现层视觉同步（`ViewSync`）。不负责资源系统底层、实体/会话生命周期、技能或地图业务接线，也不实现 Timeline、后处理屏幕 FX 或业务事件系统。 |
| 源码目录 | `Assets/Game/Runtime/Features/Views/**`（含 `Motion/`）；本目录无独立 asmdef |
| 程序集 | 编入共享程序集 `LGame.Game`（`Assets/Game/Runtime/LGame.Game.asmdef`，该 asmdef 归 `game-bootstrap`）。`Views` 与 `Entities` 在同一程序集内双向引用 |
| 配置/资源 | 无独立配置表、场景或 Prefab 资产；`PrefabView`/`FxPlayer` 的 Addressables 地址均由调用方传入。`ViewSocketMap` 是挂在模型 Prefab 根上的序列化 `MonoBehaviour`（`sockets`、`modelHeight`）；本轮未核对具体 Prefab 路径或 GUID。FX 隐藏暂存根由 `SessionManager`/`AppMain` 注入 |
| 直接依赖 | `framework-core`、`framework-resource`、`game-entities`（按 `MODULES.json`）。外部：Unity（`MonoBehaviour`、`Transform`、`ParticleSystem`、`Renderer`、`SceneManager` 等）及 `AddressableResources` 类型 |
| 现有文档 | 见下方 0.1；不复制已有长篇设计和历史记录 |
| 测试入口 | 见下方第 4 节；`MODULES.json` 归属的测试路径存在，本轮均未运行 |

### 0.1 文档入口（相对链接，按主题）

- 现行设计图与边界：[FxPlayer 现行设计与待办](../../Entities/fx-player-design.md)
  - [架构图：播放、槽位与显隐各管一层](../../Entities/fx-player-design.md#架构图播放槽位与显隐各管一层)
  - [UML 类图：句柄不等于实例，配置是值数据](../../Entities/fx-player-design.md#uml-类图句柄不等于实例配置是值数据)（概念图；类名与当前 `FxPlayer`/`Playback` 实现有差异，见本页 1.2）
  - [设计流程图：交付、暂停模拟与停止](../../Entities/fx-player-design.md#设计流程图交付暂停模拟与停止)
  - [Project3D：模型未就绪时的 FX 隐藏暂存（已实现）](../../Entities/fx-player-design.md#project3d模型未就绪时的-fx-隐藏暂存已实现)
  - [Project3D：五类 FX 与生命周期归属（已确认需求，未实现）](../../Entities/fx-player-design.md#project3d五类-fx-与生命周期归属已确认需求未实现)（需求/设计；当前生产接线缺口见 [生命周期边界与 B01 候选](../../Entities/fx-lifetime-ownership-handoff.md#2-已确认五类归属)）
- 需求与字段：[Stars FX 参数需求证据清单](../../Entities/stars-fx-parameter-requirements.md)、[首版字段映射](../../Entities/stars-fx-baseline-mapping.md)、[FX 配置 Lint TODO](../../Entities/fx-config-lint-todo.md)
- 实现与验收历史（不是本轮结果）：[FxPlayer 首版实施计划](../../Entities/fx-player-implementation-plan.md)（顶部“待实施”为旧状态）、[实际实现、交叉 Review 与验收回执](../../Entities/fx-player-implementation-plan.md#实际实现交叉-review-与验收回执)、[FX 设计变更日志](../../Entities/fx-player-change-log.md)、[AOI 粒子模拟开关验收候选](../../Entities/fx-aoi-simulation-validation.md)、[FX：长循环 AOI 恢复与子发射器定向验收](../../Entities/fx-particle-aoi-acceptance.md#兼容性修正与回归)、[FX 回归素材与增量验收矩阵](../../Entities/fx-regression-material-matrix.md)、[FxPlayer 包 A 独立评审](../../Entities/fx-player-package-a-review-dog.md)
- Stars 参数独立评审（历史）：[狗子复审](../../Entities/stars-fx-parameter-review-dog.md)、[强子复审](../../Entities/stars-fx-parameter-review-qiangzi.md)、[Stars 播放架构与源码对照](../../Entities/stars-fx-architecture-reference.md)
- 视觉同步：[移动同步 · 4.6 视觉同步](../../Entities/movement-sync.md#46-视觉同步)、[M4 类图](../../Entities/movement-sync.md#m4-类图)

## 1. 设计（先图后文）

### 1.1 当前实际边界与依赖

```mermaid
flowchart LR
    subgraph Up["调用方（同一 LGame.Game 程序集或 Bootstrap）"]
        BOOT["AppMain / UnityAppEntry<br/>Tick、UpdateActivePose、关闭"]
        SM["SessionManager<br/>构造 FxPlayer、WorldSceneScope"]
        ES["EntitySession / EntityView<br/>创建、使用、释放 View"]
        EP["EntityPresentation / FxPresentationBindings<br/>Slots、显隐、PlayFollowing"]
    end

    subgraph Views["Assets/Game/Runtime/Features/Views"]
        VF["ViewFactory / ViewObject / IViewResource"]
        PV["PrefabView + PrefabResourceUsage"]
        VM["ViewMonoComponent / ViewSocketMap"]
        FX["FxPlayer + FxRequest / FxPlaybackSettings<br/>FxStarsConfiguration / FxParticlePlayback"]
        VS["ViewSync"]
    end

    subgraph Deps["直接依赖"]
        FC["framework-core<br/>RecycleFactory、FactoryBase、ExceptionService"]
        FR["framework-resource<br/>ResourceManager、AddressableResources"]
        GE["game-entities<br/>EntityPresentation、Motion 接口、Fx 绑定实现"]
        U["Unity Runtime<br/>Transform、ParticleSystem、Renderer、SceneManager"]
    end

    SM -->|"new FxPlayer / Close"| FX
    BOOT -->|"Tick / UpdateActivePose"| FX
    ES -->|"Create / Release / Close"| VF
    ES -->|"SetResources / Load / LoadBound"| PV
    VF -->|"借出、登记、回收"| FC
    PV -->|"SpawnInactive / Spawn / Recycle"| FR
    PV --> VM
    EP -->|"Play / PlayFollowing / Stop"| FX
    EP -->|"ViewSocketMap.Find"| VM
    FX -->|"SpawnInactive / Recycle"| FR
    VS -->|"IMotionSnapshotSource / ITerrainHeightProvider"| GE
    GE -.->|"仅测试 rig 实例化 ViewSync"| VS
    FX --> U
    PV --> U
```

边界与所有权：`ViewFactory` 不依赖实体或资源模块，具体 View 自带资源装配；`PrefabView` 通过宿主传入的 `ResourceManager` 借还 Prefab 实例，资源凭证交给 `ViewFactory` 统一结束。`FxPlayer` 由 `SessionManager` 构造并共享，`FxRequest` 只携带发起方提供的攻击/绑定信息；资源借还通过内部 `IFxResourceLoader`/`AddressableFxResourceLoader` 走 `ResourceManager`。`ViewSync` 实现 `Entities.Motion.IVisualCorrectionSink`，只读 `IMotionSnapshotSource` 与 `ITerrainHeightProvider`；本机生产源码未发现实例化位置，当前只出现在移动仲裁测试 rig 中。

### 1.2 当前实际类关系

#### 1.2.1 View 层（真实成员）

```mermaid
classDiagram
    class IViewResource {
        <<interface>>
        +Release() void
    }

    class ViewObject {
        <<abstract>>
        -long lifecycleVersion
        +long LifecycleVersion
        #ViewFactory Owner
        #TrackResource(IViewResource resource, long lifecycleVersion) bool
        #EndResource(IViewResource resource, long lifecycleVersion) bool
        #OnCreate() void
        #OnRelease() void
    }

    class ViewFactory {
        -Dictionary activeViews
        -bool isClosed
        +ViewFactory(RecycleFactory recycleFactory)
        +Create() TView
        +Release(ViewObject view) bool
        +Close() void
        ~ReleaseAndReport(ViewObject view) void
        ~TrackResource(ViewObject view, long lifecycleVersion, IViewResource resource) bool
        ~ReleaseResource(ViewObject view, long lifecycleVersion, IViewResource resource) bool
    }

    class PrefabView {
        -ResourceManager resources
        -PrefabResourceUsage currentUsage
        +string CurrentAddress
        +bool IsBound
        +SetResources(ResourceManager resources) void
        +Load(string address, Action onReady, Action onFailed) void
        +LoadBound(string address, Vector3 position, Action onBound, Action onFailed) void
        #OnRelease() void
    }

    class PrefabResourceUsage {
        -ResourceManager resources
        -ViewFactory viewFactory
        -RequestHandle handle
        -SpawnedInstance instance
        -ViewMonoComponent boundComponent
        -bool isReleased
        -int activeCalls
        -bool canRecycle
        +Release() void
        ~BeginLoad(PrefabView view, ResourceManager resources, ViewFactory viewFactory, long lifecycleVersion, Vector3? bindingPosition, bool hideOnArrival, Action onReady, Action onFailed) void
        ~Start(string address) void
        ~Unbind() void
        ~EndUse() void
    }

    class ViewMonoComponent {
        -bool isBound
        +bool IsBound
        +Bind(Vector3 position) void
        +Unbind() void
    }

    class ViewSocketMap {
        -Socket[] sockets
        -float modelHeight
        ~float ModelHeight
        ~Find(string id) Transform
    }

    class FactoryBase {
        <<external framework-core>>
    }
    class IFactory~ViewObject~ {
        <<interface, external framework-core>>
    }
    class FactoryObject {
        <<external framework-core>>
    }
    class Recyclable {
        <<external framework-core>>
    }
    class ResourceManager {
        <<external framework-resource>>
    }

    ViewFactory --|> FactoryBase
    ViewFactory ..|> IFactory~ViewObject~ : 实现
    ViewObject --|> FactoryObject
    PrefabView --|> ViewObject
    PrefabResourceUsage ..|> IViewResource
    PrefabResourceUsage --|> Recyclable
    ViewFactory o-- "0..*" ViewObject : activeViews
    ViewFactory o-- "0..*" IViewResource : 登记凭证
    ViewFactory ..> ViewObject : Create / Release
    ViewObject ..> ViewFactory : Owner
    ViewObject ..> IViewResource : TrackResource / EndResource
    PrefabView *-- PrefabResourceUsage : currentUsage
    PrefabResourceUsage ..> ResourceManager : SpawnInactive / Spawn / Recycle
    PrefabResourceUsage ..> ViewMonoComponent : Bind / Unbind
    ViewMonoComponent --|> MonoBehaviour
    ViewSocketMap --|> MonoBehaviour
```

说明：`~` 表示 `internal`。`ViewFactory.Create` 实际完整声明是 `Create<TView>() where TView : ViewObject, new()`；`activeViews` 是 `Dictionary<ViewObject, List<IViewResource>>`；`PrefabResourceUsage` 是 `PrefabView` 的私有嵌套类，字段所有权和精确回调参数以 `Assets/Game/Runtime/Features/Views/PrefabView.cs` 为准。`ViewMonoComponent`、`ViewSocketMap` 均继承 Unity `MonoBehaviour`（图中用外部类表示）。`ViewSocketMap.Socket` 为私有 `[Serializable]` 结构，字段 `id`/`target`；`Find` 为 ordinal 比较。`ViewObject.Owner` 实际为 `protected internal`，`ViewObject.OnRelease` 为 `protected internal virtual`，`PrefabView.OnRelease` 为 `protected internal override`。`ViewFactory` 实际继承 `FactoryBase<ViewObject>` 并实现 `IFactory<ViewObject>`。

#### 1.2.2 FX 请求、播放器与生命周期（真实成员）

```mermaid
classDiagram
    class FxPlayer {
        -List playbacks
        -List activePoses
        -IFxResourceLoader fxResources
        -Func readTime
        -Transform stagingRoot
        -bool pauseParticlesOutsideAoi
        -bool isClosed
        ~FxPlayer(ResourceManager resources, RecycleFactory recycleFactory, IFxResourceLoader fxResources, Func readTime, Transform stagingRoot, bool pauseParticlesOutsideAoi)
        +Play(FxRequest request) FxHandle
        +Stop(FxHandle handle, FxStopMode mode) bool
        +PlayAt(string address, Vector3 position, Quaternion rotation, float duration) FxInstance
        +PlayFollowing(string address, EntityPresentation target, string socketId, float duration) FxInstance
        +Stop(FxInstance fx) bool
        ~Tick(float deltaTime) void
        ~Close() void
        ~TryObserveEnd(FxHandle handle, Action~FxHandle~ observer) bool
        ~UpdateActivePose() void
    }

    class FxRequest {
        <<readonly struct>>
        +string Address
        +double TriggerTimeSeconds
        +FxPlaybackSettings Playback
        ~IFxPresentationBinding Binding
        +FxRequest(string address, double triggerTimeSeconds, FxPlaybackSettings playback, Vector3 worldPosition, Quaternion worldRotation)
        +FxRequest(string address, double triggerTimeSeconds, FxPlaybackSettings playback, Vector3 worldPosition, Quaternion worldRotation, FxWorldVisibility visibility)
    }

    class FxPlaybackSettings {
        <<readonly struct>>
        +float DurationSeconds
        +float EmissionDelaySeconds
        +float ClipInSeconds
        +float Speed
        +bool Loop
        +bool RestartWhenSeekUnsupported
        +float EstimatedResourceDurationSeconds
        +FxPlaybackSettings(float durationSeconds, float emissionDelaySeconds, float clipInSeconds, float speed, bool loop, bool restartWhenSeekUnsupported, float estimatedResourceDurationSeconds)
    }

    class FxHandle {
        <<readonly struct>>
        ~long Id
        +bool IsValid
    }

    class FxStopMode {
        <<enumeration>>
        Immediate
        Natural
    }

    class FxInstance {
        <<public sealed nested>>
        ~FxPlayer Owner
        ~FxHandle Handle
    }

    class WorldSceneScope {
        <<public sealed nested>>
        -FxPlayer player
        -Scene scene
        -List handles
        -bool closed
        +Play(string address, double triggerTimeSeconds, FxPlaybackSettings playback, Vector3 position, Quaternion rotation, FxWorldVisibility visibility) FxHandle
        ~TryTrack(FxHandle handle) bool
        ~Close() void
    }

    class Playback {
        <<private nested>>
        ~FxHandle Handle
        ~double EndTime
        ~FxRequest Request
        ~Action CancelBorrow
        ~Action~FxHandle~ EndObserver
        ~IDisposable Attachment
        ~FxResourceLease Lease
        ~GameObject Anchor
        ~FxParticlePlayback Media
        ~FxBindingSnapshot Snapshot
        ~PlaybackPhase Phase
    }

    class PlaybackPhase {
        <<private nested enum>>
        Waiting
        Running
        Paused
        Tailing
        Ended
    }

    class IFxPresentationBinding {
        <<interface>>
        +bool IsAudienceAllowedAtPlay
        +FxBindingSnapshot Read()
        +IDisposable Attach(Transform outerAnchor, Action~FxBindingSnapshot~ onChanged)
    }

    class FxBindingSnapshot {
        <<readonly struct>>
        ~FxPoseState PoseState
        ~bool UsesActivePose
        ~Vector3 WorldPosition
        ~Quaternion WorldRotation
        ~Vector3 BodyScale
        ~bool IsAoiVisible
        ~bool IsSourceVisible
    }

    class FxWorldVisibility {
        <<readonly struct>>
    }

    class FxPoseState {
        <<enumeration>>
        NotReady
        Ready
        MissingAimTarget
        AimTargetRemoved
        WaitingForModel
        ModelLoadFailed
    }

    FxPlayer *-- "0..*" Playback : playbacks
    FxPlayer ..> FxInstance : 嵌套类型
    FxPlayer ..> WorldSceneScope : 嵌套类型
    FxPlayer ..> FxRequest : Play
    FxPlayer ..> IFxResourceLoader : fxResources
    FxRequest *-- FxPlaybackSettings : Playback
    FxRequest ..> IFxPresentationBinding : Binding
    FxRequest ..> FxWorldVisibility : public 构造
    FxPlayer ..> FxHandle : Play 返回
    FxInstance --> FxPlayer : Owner
    FxInstance --> FxHandle : Handle
    WorldSceneScope --> FxPlayer : player
    WorldSceneScope o-- "0..*" FxHandle : handles
    Playback ..> FxRequest : Request
    Playback ..> FxParticlePlayback : Media
    Playback ..> FxBindingSnapshot : Snapshot
    Playback ..> PlaybackPhase : Phase
    IFxPresentationBinding ..> FxBindingSnapshot : Read 返回
    FxBindingSnapshot ..> FxPoseState : PoseState
```

说明：`FxPlayer` 的 `playbacks` 是 `List<Playback>`，`activePoses` 是 `List<Playback>`，`fxResources` 是 `IFxResourceLoader`，`readTime` 是 `Func<double>`；构造器参数实际为 `Transform stagingRoot = null`、`bool pauseParticlesOutsideAoi = true`。`Playback`、`PlaybackPhase` 是 `FxPlayer` 的私有嵌套类型；`FxInstance`、`WorldSceneScope` 是 `FxPlayer` 的公开密封嵌套类型（`FxPlayer.FxInstance`、`FxPlayer.WorldSceneScope`）。`TryObserveEnd` 的 `observer` 为 `Action<FxHandle>`，`Playback.EndObserver` 也是 `Action<FxHandle>`；`IFxPresentationBinding.Attach` 的 `onChanged` 为 `Action<FxBindingSnapshot>`。`Playback` 包含 `NeedsStart`/`Ended` 计算属性及私有字段 `Delivered`、`HasPose`、`PoseListed`、`ReadyBeforeEmission`、`StagedFromScene`、`SnapshotVersion` 等，精确列表见 `FxPlayer.Playback.cs`。`WorldSceneScope.handles` 是 `List<FxHandle>`。`FxPlayer` 的公开 `Stop` 实际有默认参数 `mode = FxStopMode.Immediate`；`FxPlaybackSettings` 的内部 `Legacy`/`SampleAt` 与 `PreserveAuthoredLifetime` 未在图中展开；`IFxResourceLoader` 与 `FxParticlePlayback` 的完整成员见 1.2.3。`IFxPresentationBinding`、`FxBindingSnapshot`、`FxPoseState` 定义在 Views 的 `IFxPresentationBinding.cs`（均为 `internal`），其 `FxPresentationBindings`/`FxSocketBindings` 实现位于 `Assets/Game/Runtime/Features/Entities/`（同程序集）。`FxWorldVisibility`/`FxVisibilitySettings`/`FxAudienceSelection`/`FxWorldAudience` 是公开值类型，位于 `FxRequest.cs`；`FxWorldVisibility` 的公开构造及 `FromSettings` 见源码。

#### 1.2.3 FX 资源、粒子与配置适配

```mermaid
classDiagram
    class IFxResourceLoader {
        <<interface>>
        +Action Borrow(string address, Action~FxResourceLease~ onDelivered)
    }

    class AddressableFxResourceLoader {
        -ResourceManager resources
        +Action Borrow(string address, Action~FxResourceLease~ onDelivered)
    }

    class FxResourceLease {
        -Action release
        ~GameObject Root
        +Dispose() void
    }

    class FxParticlePlayback {
        -GameObject root
        -Renderer[] renderers
        -bool[] rendererDefaults
        -ParticleSystem[] particles
        -ParticleDefaults[] particleDefaults
        ~bool HasParticles
        ~bool SupportsSeek
        ~bool CanFinishOnParticles
        ~SetVisible(bool visible) void
        ~StartParticles(float clipInSeconds, float elapsedGameSeconds) void
        ~PauseParticles() void
        ~StopEmitting() void
        ~HasLiveParticles() bool
        ~Restore() void
    }

    class FxStarsConfiguration {
        +string EffectName
        +string EffectPath
        +float StageStartSeconds
        +float StageEndSeconds
        +int SourceFxDurationMilliseconds
        +string SocketId
        +bool FollowPosition
        +bool FollowRotation
        +FxFollowingRotation Rotation
        +Vector3 LocalOffset
        +Vector3 LocalEulerOffset
        +FxFollowingBodyScale BodyScale
        +Vector3 ScaleMultiplier
        +bool FollowVisibility
        +FxWorldAudience Audience
        +bool ReplayOnStageLoop
        +bool StopWithStage
        +bool StopWhenBroken
        +FxPlaybackSettings Playback
        +ParseStageTrackClip(string json) FxStarsConfiguration
    }

    class ResourceManager {
        <<external framework-resource>>
    }

    AddressableFxResourceLoader ..|> IFxResourceLoader
    AddressableFxResourceLoader --> ResourceManager : SpawnInactive / Recycle
    AddressableFxResourceLoader ..> FxResourceLease : 创建
    FxResourceLease ..|> IDisposable
    FxPlayer ..> FxParticlePlayback : 创建并驱动（见 1.2.2）
    FxParticlePlayback ..> FxPlaybackSettings : 读取 Speed / Loop
    FxStarsConfiguration ..> FxPlaybackSettings : Playback
    FxStarsConfiguration ..> FxFollowingRotation : Rotation
    FxStarsConfiguration ..> FxFollowingBodyScale : BodyScale
    FxStarsConfiguration ..> FxWorldAudience : Audience
```

说明：`FxParticlePlayback` 是 `internal sealed class`，`IFxResourceLoader`/`AddressableFxResourceLoader`/`FxResourceLease` 为 `internal`；`FxStarsConfiguration.ParseStageTrackClip` 是 public static 方法。`IFxResourceLoader.Borrow` 与 `AddressableFxResourceLoader.Borrow` 的回调参数均为 `Action<FxResourceLease>`。`FxStarsConfiguration` 只解析导出的阶段 `Fxs[]` 单条 JSON，不解析 Buff/命中内嵌 `fxJson`，不订阅技能、地图、实体生命周期，也不从名称猜 Addressables 地址。`FxFollowingRotation`、`FxFollowingBodyScale`、`FxAudienceSource`、`EntityPresentation` 由 `game-entities` 提供。

### 1.3 关键流程与失败路径

现有概念流程见 [设计流程图：交付、暂停模拟与停止](../../Entities/fx-player-design.md#设计流程图交付暂停模拟与停止) 与 [模型未就绪时的 FX 隐藏暂存（已实现）](../../Entities/fx-player-design.md#project3d模型未就绪时的-fx-隐藏暂存已实现)。下面只补充源码中的实际生命周期、取消与失败清理。

#### 1.3.1 通用 View：创建、装配、释放/关闭

```mermaid
flowchart TD
    Create["ViewFactory.Create() 泛型 TView"] --> Closed{"isClosed?"}
    Closed -->|"是"| ThrowClosed["抛 InvalidOperationException"]
    Closed -->|"否"| Borrow["Borrow() 复用或新建 TView"]
    Borrow --> Register["activeViews.Add(view, resources)"]
    Register --> Begin["view.Begin(this)：lifecycleVersion++、OnCreate()"]
    Begin --> StillOwns{"仍持有本次登记?"}
    StillOwns -->|"否：View 在创建回调内结束"| Rollback["RollbackCreate：仅撤销本次登记<br/>ReleaseDetached(view, resources)"]
    StillOwns -->|"是"| ReturnView["返回活动 View"]
    Rollback --> Rethrow["重抛异常<br/>清理异常经 ExceptionService 报告"]
    ReturnView --> Load["PrefabView.Load / LoadBound<br/>校验 IsEnded、resources、address、Owner"]
    Load --> Usage["BorrowResource() 借出 PrefabResourceUsage<br/>BeginLoad / currentUsage / TrackResource"]
    Usage -->|"TrackResource 失败或异常"| LoadFail["EndResource 或 Release 撤销本次凭证<br/>报告清理异常，保留原异常"]
    Usage --> Prev{"存在 previousUsage?"}
    Prev -->|"是"| EndPrev["EndResource 旧凭证<br/>（失败则直接占位 Release）"]
    Prev -->|"否"| Start
    EndPrev --> Start{"usage 仍是当前请求?"}
    Start -->|"否"| FinishCall["finally：EndUse()"]
    Start -->|"是"| Spawn["ResourceManager.SpawnInactive / Spawn"]
    Spawn --> Delivery{"交付回调时仍是本次请求<br/>且 View 生命周期版本当前?"}
    Delivery -->|"否/已取消"| RecycleLate["成功结果直接 Recycle；不回调"]
    Delivery -->|"失败"| FailedCallback["onFailed(view)"]
    Delivery -->|"成功"| Bind{"需要绑定位置?"}
    Bind -->|"是"| BindComp["Get/Add ViewMonoComponent<br/>Bind(position)"]
    Bind -->|"否"| Ready["onReady(view, gameObject)"]
    BindComp --> Ready
    BindComp --> AssemblyErr{"绑定/装配异常?"}
    AssemblyErr -->|"是"| EndInst["EndInstance：Unbind + Recycle<br/>ExceptionService.Report，再 onFailed"]
    Ready --> Release["ViewFactory.Release(view)"]
    Release --> ReleaseDetach["activeViews.Remove 后 ReleaseDetached<br/>OnRelease() → Owner=null"]
    ReleaseDetach --> EachCred["凭证逆序 Release()"]
    EachCred --> FirstErr{"任一清理异常?"}
    FirstErr -->|"有"| RethrowFirst["保留首个异常，其余 Report<br/>Dispose 后重抛首个"]
    FirstErr -->|"无"| Reuse["RecycleFactory 帧末回收，可复用"]
    CloseEntry["ViewFactory.Close()"] --> CloseAll["拒绝后续 Create/BorrowResource<br/>快照活动 View 并逐个 Release"]
    CloseAll --> CloseErr["各 View 独立清理<br/>保留首个异常重抛，其余 Report"]
```

实现要点（`ViewFactory.cs`、`ViewObject.cs`、`PrefabView.cs`）：

- 仅主线程。`ViewObject` 每次借出递增 `LifecycleVersion`；`IsLifecycleCurrent` 与 `TrackResource`/`EndResource` 以版本拒绝旧异步回调。`OnCreate` 在执行资源加载前调用，此时还没有资源；`OnRelease` 由基类在释放时调用，业务解绑完成后才断开 `Owner`。
- 凭证由 `ViewFactory` 所有权集合托管；重复 `Release`、重复 `EndResource`、归属不符都返回 `false`，不会重复结束凭证。`Close` 可重复调用；多个清理错误保留首个重抛，其余报告到 `ExceptionService.Instance`。
- `PrefabView.Load/LoadBound/LoadHidden` 会替换旧请求：先登记新 usage，再结束旧 usage；旧实例先 `Unbind` 再 `Recycle`。回调中同步结束 View 或再次 `Load` 时，通过 `currentUsage`、`activeCalls`、`canRecycle` 防止复活或二次回收。
- 失败路径：地址为空、未配置 `SetResources`、View 已结束、`TrackResource` 拒绝都会抛出；装配失败先归还实例，再经 `ExceptionService` 记录并调用 `onFailed`；清理失败不覆盖原始加载异常。

#### 1.3.2 FxPlayer：Play、交付、Tick、Stop/Close 与归还

```mermaid
flowchart TD
    Play["FxPlayer.Play(request)"] --> Validate{"isClosed / fxResources<br/>地址、速度、触发时间合法?"}
    Validate -->|"不合法/已关闭"| ThrowArg["抛 InvalidOperationException / ArgumentException"]
    Validate -->|"合法"| EndTime["now = readTime()<br/>计算 EndTime（Duration=0 为 +∞）"]
    EndTime --> SkipCheck{"now 大于等于 EndTime<br/>或 IsAudienceAllowedAtPlay=false<br/>或首次姿态为 MissingAimTarget / AimTargetRemoved / ModelLoadFailed?"}
    SkipCheck -->|"任一成立"| Skip["返回 default(FxHandle)<br/>不登记、不借资源"]
    SkipCheck -->|"否"| Register["创建 Playback 并加入 playbacks<br/>Handle.Id = 全局递增"]
    Register --> Scope{"scope != null?"}
    Scope -->|"是且 TryTrack 失败"| EndPlay["EndPlayback；返回 default"]
    Scope -->|"否/成功"| Borrow["fxResources.Borrow(address, OnDelivered)<br/>取消函数可在未交付时保存"]
    Borrow -->|"同步或异步 OnDelivered"| Duplicate{"playback.Delivered 已为 true?"}
    Duplicate -->|"是"| DuplicateReturn["若 lease 不是当前 lease 则 Dispose<br/>直接 return"]
    Duplicate -->|"否"| Delivered{"播放已结束/已到期<br/>或 lease/root 为空?"}
    Delivered -->|"是"| EndLate["Dispose lease（若有）<br/>EndPlayback，不展示"]
    Delivered -->|"否"| Inactive{"lease.Root.activeSelf 为 false?"}
    Inactive -->|"否"| VisibilityErr["抛异常 → 捕获<br/>EndPlayback + Debug.LogException"]
    Inactive -->|"是"| Build["创建 FxParticlePlayback<br/>创建 FX Anchor 并挂到场景根<br/>root 挂到 Anchor（保留美术局部 TRS）"]
    Build --> Attach["Binding.Attach(anchor, onChanged)<br/>ApplySnapshot(Binding.Read())"]
    Attach -->|"构建/挂接异常"| CatchBuild["EndPlayback + Debug.LogException"]
    Attach --> Apply["ApplySnapshot 门控"]
    Apply --> Gate["满足：姿态就绪、AOI 可见、来源可见、时间到达<br/>才激活 root 并按 ClipIn / 延迟 / 速度补播"]
    Gate --> Tick["Tick → TickPlaybacks()<br/>到期/根丢失/尾效播完/纯粒子自然结束 → EndPlayback"]
    Tick --> Stop["Stop(handle, mode)"]
    Stop -->|"未找到或已结束"| StopFalse["return false"]
    Stop -->|"mode=Natural 且可推进"| StopNatural{"Phase?"}
    Stop -->|"其余（含 Immediate 或不可推进）"| EndPlay["EndPlayback，返回 true"]
    StopNatural -->|"Tailing"| StopFalse
    StopNatural -->|"Running 且有活粒子"| Tail["Phase=Tailing，StopEmitting()<br/>保留已发射粒子，返回 true"]
    StopNatural -->|"其他"| EndPlay
    Tail --> Tick
    EndPlay --> Cleanup["EndPlayback 清理顺序：<br/>摘状态防重入 → 取消在途 Borrow → Media.Restore →<br/>Attachment.Dispose → ReturnLease → Destroy(Anchor) → EndObserver"]
    Cleanup --> ReturnLease["ReturnLease：root 脱父（若有父）<br/>lease.Dispose() 仅一次，失败捕获并记录"]
    CloseEntry["SessionManager.Close → FxPlayer.Close()"] --> Close2["isClosed=true<br/>ClosePlaybacks 遍历全部 playbacks 调 EndPlayback"]
    Close2 --> EndPlay
```

实现要点（`FxPlayer.cs`、`FxPlayer.Playback.cs`、`AddressableFxResourceLoader.cs`）：

- `FxPlayer` 的构造器是 `internal`，由 `SessionManager` 用 `ResourceManager`、`RecycleFactory`、`AddressableFxResourceLoader`、时钟委托、`stagingRoot`、AOI 开关构造；`AppMain.Tick` 调 `Tick(deltaTime)`，`UnityAppEntry` 在更新时调 `UpdateActivePose()`，`SessionManager` 关闭时调 `Fx.Close()`。`Tick` 实际通过 `readTime()` 取时间，`deltaTime` 不参与该路径。
- `Play` 在借资源前先登记 `Playback`；同步交付时先有播放记录，迟到/已结束交付不进入场景且 `lease?.Dispose()` 一次。失败交付使播放结束，但 `Play` 仍可能返回非零 `FxHandle`；`FxHandle.IsValid` 只表示 ID 非零，不表示仍在播放；结束后再 `Stop`/`TryObserveEnd` 返回 `false`。
- `Stop` 的 `FxStopMode.Natural` 仅在 `CanAdvanceInAoiState(playback)` 为真时走特殊分支：`Tailing` 再次 Natural 返回 `false`；`Running` 且有活粒子时进入 `Tailing` 并 `StopEmitting()` 返回 `true`；其他阶段或无活粒子落到 `EndPlayback` 并返回 `true`。若不可推进（如 AOI 开关要求暂停），也直接 `EndPlayback` 并返回 `true`。`Tailing` 的粒子播完、根/Anchor 丢失、到期或 AOI 开关规则触发结束。
- AOI：`pauseParticlesOutsideAoi` 默认 `true`；`CanAdvanceInAoiState` 允许 AOI 外继续已激活粒子仅在开关关闭时成立；AOI 隐藏时非 seek 媒体用 `SetActive(false)` 阻止继续模拟。`ApplySnapshot` 只有在满足姿态、AOI、来源显隐和触发时间后才允许首次 `SetActive(true)`，避免先露出首帧；`OnEnable` 重入后会重新读取绑定并复查。
- 隐藏暂存：仅 `PoseState=WaitingForModel` 且尚未有有效姿态时，只把同一 Anchor 迁到注入的 `stagingRoot`（FX 自身保持 inactive），不启动粒子、不改时钟；首个有效姿态就绪后具备恢复场景条件的才迁回原场景，否则结束播放并归还。`ModelLoadFailed` 在尚未有有效姿态时会先于暂存分支直接 `EndPlayback`（`FxPlayer.Playback.cs:266-272`），不会暂存；已有有效姿态时 `ModelLoadFailed` 保留旧挂点并应用最新显隐。
- 资源所有权与失败：`AddressableFxResourceLoader` 只调用 `ResourceManager.SpawnInactive`/`Recycle`；`FxResourceLease.Dispose` 可重复调用且只归还一次。`EndPlayback` 先摘空所有引用再逐项清理，清理异常分别 `Debug.LogException`，不会覆盖首个业务异常；`EndObserver` 只允许一个，在清理完成后调用一次，观察者异常也只记录。
- `WorldSceneScope` 绑定一个已加载 Unity 场景：构造时订阅 `sceneUnloaded`，关闭或卸载时 `Stop` 所有已跟踪句柄并拒绝后续 `Play`；`TryTrack` 失败（关闭/场景未加载/已有 observer/播放已结束）时回收句柄。`SessionManager.GetSceneWorldFx` 在本机源码中只被测试调用，真实地图入口未接线。

#### 1.3.3 ViewSync 当前实现

实际源码为 `Assets/Game/Runtime/Features/Views/Motion/`：`ViewSync.Render(dt)` 每帧读取 `IMotionSnapshotSource.GetSnapshot()`，在 `VisualPosition = ClientPosition + VisualOffset` 后按 `ITerrainHeightProvider.SampleHeight(x, z)` 写回 Y；`CorrectionPolicy = None/Smooth/CatchUp/Snap/Freeze`，阈值与衰减参数见 `ViewSync.cs`（技能视觉阈值 `0.5m`、锁前对齐 `0.5m`、平滑 `0.5m`、强校正 `3m`；平滑速率 `12`、追赶速度 `8`）。`NotifyCorrection`、`NotifySkillActivation`、`NotifySkillActivationDeferred`、`NotifyLockStarting`、`SetFrozen`、`Reset` 实现 `IVisualCorrectionSink`。现有类图与阈值设计见 [移动同步 · M4 类图](../../Entities/movement-sync.md#m4-类图) 和 [4.6 视觉同步](../../Entities/movement-sync.md#46-视觉同步)；本机生产代码未发现 `new ViewSync`，不能把它描述为已接入运行时移动系统。

### 1.4 状态区分：当前实际 / 历史 / 计划

- **当前真实实现（本轮源码可核对）**：`ViewFactory`/`ViewObject`/`PrefabView`/`ViewMonoComponent`/`ViewSocketMap`；`FxPlayer` 的 `Play`/`Stop`/`Tick`/`Close`、AOI 暂停两档、自然收尾、迟到取消与一次归还、隐藏暂存、公开 `FxRequest`/`FxWorldVisibility`/`FxAudienceSelection` 值输入、`AddressableFxResourceLoader`、`FxParticlePlayback`、`FxStarsConfiguration.ParseStageTrackClip`；`ViewSync` 类型本身。`EntitySession` 创建 `ViewFactory` 并驱动 `EntityView`/`PrefabView`；`SessionManager` 创建 `FxPlayer`、提供场景作用域并在关闭时调用 `Fx.Close()`；`AppMain`/`UnityAppEntry` 驱动 `Tick`/`UpdateActivePose`（依据 `Assets/Game/Runtime/Bootstrap` 与 `Features/Entities` 的源码引用）。
- **已确认设计 / 需求，但本机未见生产接线**：五类 FX 生命周期归属（玩家/效果/场景/UI/屏幕）与死亡、复活、玩家独立 FX 的停止规则；本地技能预播边界；后处理屏幕 FX；地图、技能、UI 的真实入口；FX 配置/美术资源显隐 Lint（见 [Fx 配置 Lint TODO](../../Entities/fx-config-lint-todo.md)）；当前确认节点树（`Assets/Game/Runtime/Features/Views` 中没有节点树实现类型，相关模型/槽位和绑定实现位于 `Entities`）。详见 [现行设计的需求归属](../../Entities/fx-player-design.md#project3d现行需求归属与上层边界) 与 [生命周期边界与 B01 候选](../../Entities/fx-lifetime-ownership-handoff.md#2-已确认五类归属)。**注意**：设计文档中多处标题仍写“未实现/需求”，但部分底层能力（停止方式、AOI、显隐输入、暂存、配置适配）已在当前源码中出现并有对应测试文件；应以源码和本页状态区分为准，而不是把标题状态当成缺陷清单。
- **历史证据，不等同当前通过**：[实施计划](../../Entities/fx-player-implementation-plan.md) 的 12-15 至 12-18 合入/双人验收回执、[AOI 模拟验收候选](../../Entities/fx-aoi-simulation-validation.md)、[AOI 粒子定向验收](../../Entities/fx-particle-aoi-acceptance.md)、[回归素材矩阵](../../Entities/fx-regression-material-matrix.md)、[包 A 评审](../../Entities/fx-player-package-a-review-dog.md) 等记录的是当时工作区/隔离夹具结果，部分基于旧 HEAD（例如 `59cf250`）或未提交工作区；本轮未复跑，也不据此宣称当前基线通过。

## 2. 接口契约

### 2.1 通用 View

- **入口与线程**：`ViewFactory`、`PrefabView` 的公开操作只在 Unity 主线程调用；`ViewFactory(RecycleFactory)` 绑定回收工厂（`RecycleFactory` 归 `framework-core`）。`Create<TView>()` 要求 `TView : ViewObject, new()`，按具体类型借出并在 `activeViews` 登记；可在资源加载前调用。
- **View 生命周期**：`ViewObject.Begin` 递增 `LifecycleVersion` 后调用 `OnCreate`；`OnRelease` 在释放时调用一次，结束后 `IsEnded=true`、`Owner=null`。业务只能通过 `TrackResource(IViewResource, lifecycleVersion)` 把资源凭证交给工厂；凭证过期、View 已结束或所有权不符时立即释放并返回 `false`，业务不应再使用。`EndResource` 只在当前版本且已登记时释放并返回 `true`。
- **PrefabView 加载**：先 `SetResources(ResourceManager)`；`Load(address, onReady, onFailed)` 普通加载（允许根节点无 `ViewMonoComponent`），`LoadBound(address, position, onBound, onFailed)` 在实例根获取或补齐 `ViewMonoComponent` 后 `Bind(position)`。地址必填且非空白；回调可能同步执行；同一 View 再次加载会替换旧请求并归还旧实例，旧请求结果不再回调。`Load`/`LoadBound` 依赖调用方提供的 Addressables/资源后端地址，不在模块内解析或猜测资源键。
- **资源归还**：`PrefabResourceUsage` 的实现负责取消未交付请求、解除 `ViewMonoComponent` 绑定、通过 `ResourceManager.Recycle` 归还实例；成功交付结果被取消/过期时也走归还。`ViewFactory.Close()` 拒绝新创建并结束所有活动 View；结束后的回收由 `RecycleFactory` 帧末处理（`RecycleFrameDriver`），重复 `Release`/`Close` 幂等。
- **失败契约**：工厂 `Create` 失败会回滚本次登记并重抛；清理中的异常保留首个并报告后续；`PrefabView` 装配异常先归还实例、记录异常，再调用 `onFailed`；View 已结束/未配置资源/地址空直接抛出明确异常。`Close` 若任一 View 清理失败，先结束其余活动 View 再重抛首个错误。

### 2.2 FxPlayer 与 FX 数据

- **构造与生命周期**：`FxPlayer` 由 `SessionManager` 持有并共享；模块内没有公开构造器。调用方通过 `Play(FxRequest)`、`Stop(FxHandle, FxStopMode)`、`WorldSceneScope.Play` 使用；兼容入口 `PlayAt`/`PlayFollowing`/`Stop(FxInstance)` 返回非拥有型 `FxInstance`（实际播放状态仍在 `Playback`，该类型不保存资源或实例）。`Tick`/`Close`/`UpdateActivePose`/`TryObserveEnd` 为 `internal`，由 Bootstrap、Session/Entity 和测试同程序集调用。
- **请求校验**：`FxRequest` 为不可变值；`Address` 非空白、`TriggerTimeSeconds` 有限、`Playback.Speed > 0`、存在绑定，否则 `Play` 抛异常；`FxPlaybackSettings` 会校验时长、延迟、片内起点、估算值非负且 Speed 有限正数。`DurationSeconds == 0` 时结束时间为正无穷，播放由调用方 `Stop` 或纯粒子自然完成规则结束。`FxPlaybackSettings.PreserveAuthoredLifetime`/`Legacy` 仅兼容旧入口使用；新调用方应显式给出播放设置。
- **跳过与句柄**：到期（`now >= TriggerTimeSeconds + DurationSeconds`）、观众在 `Play` 时不允许、首次姿态为 `MissingAimTarget`/`AimTargetRemoved`/`ModelLoadFailed`、或作用域拒绝时不登记播放并返回 `default(FxHandle)`，不借资源；首次 `WaitingForModel` 允许等待。观众只在 `Play` 判一次，之后的身份变化不重判；`FxHandle` 只做身份标识，`IsValid` 不表示存活；重复 `Stop`/`TryObserveEnd`/关闭后的操作返回 `false` 或抛异常按各入口定义。
- **播放与显示契约**：资源必须以未激活根交付（`SpawnInactive`）；`FxPlayer` 不写 FX 美术根的局部 TRS，只创建并更新外层 `FX Anchor`，将其挂到绑定提供的位置；绑定失败/根已激活/根丢失会结束播放并归还一次。首次显示必须同时满足姿态就绪、AOI 可见、来源可见、到达触发时间；之后按显隐和 AOI 规则隐藏/暂停，不重播、不重置时钟。片内 `ClipInSeconds` 与延迟/倍速只改变媒体采样进度，不延长配置 `EndTime`；不支持 seek 的媒体默认不补播（结束或跳过），只有 `RestartWhenSeekUnsupported=true` 才明确允许从头补播。
- **停止与清理**：默认 `Immediate` 立即结束；`Natural` 仅在 `CanAdvanceInAoiState` 为真时：`Running` 且有活粒子进入 `Tailing`（停止发射、保留现有粒子），已在 `Tailing` 则返回 `false`；其余（含不可推进）走 `EndPlayback` 并返回 `true`。`Tailing` 的粒子播完或条件不允许时结束。所有结束统一走 `EndPlayback`：先置 `Ended` 并摘空状态，再取消在途、恢复粒子、释放附件、归还 lease（先脱父）、销毁 Anchor、最后调用一次 `EndObserver`；清理异常逐项记录，不跳过后续清理。
- **资源所有权**：`AddressableFxResourceLoader` 实现内部 `IFxResourceLoader`，通过 `ResourceManager.SpawnInactive` 借出资源根，`FxResourceLease` 持有一个幂等 `Dispose`；`EndPlayback`/迟到交付/失败交付的每条路径都只归还一次。`FxStarsConfiguration.ParseStageTrackClip` 只做 JSON→配置值转换（毫秒转秒、偏移/缩放 /100、角度保留、倍率校验），非法相机/空名称/非正时长/非法倍速抛出异常，不申请资源也不改变播放器状态。

### 2.3 ViewSync

- `ViewSync(IMotionSnapshotSource source, ITerrainHeightProvider terrain)` 是唯一写 `VisualPosition`/`VisualOffset` 的地方；不写 `ClientPosition`，不读取 `MovementController` 具体类型。`Render(float dt)` 每帧返回 `ViewMotionState`，`VisualPosition` 是当前渲染位置而非终点；Y 始终来自地形采样。
- 失败/边界：未初始化时直接 `Render` 会初始化零偏移；`NotifyCorrection` 在未初始化时忽略；`NotifySkillActivation` 以 XZ 误差 ≤`0.5` 保留视觉差并标记 `KeptWithinThreshold`，>`0.5` 锁前 `Snap` 并标记 `AlignedBeforeLock`；锁期间收到延迟通知只记录 `DeferredWhileLocked`、不移动；`NotifyLockStarting` 总是设置冻结/`Freeze` 并按当前 `ClientPosition` 调用 `WriteVisualPosition`，仅在 `visualOffset.LengthXZ > 0.5` 时先将偏移归零；`SetFrozen(false)` 在有剩余偏移时进入 `Smooth`，否则 `None`；`Reset` 清空 `visualPosition`、`visualOffset`、策略为 `None`、冻结/初始化标记、`frame`、`VisualWriteCount` 和 `lastSkillAlignment`（没有版本字段）。当前没有生产调用链，验收以 `MovementArbitration` 测试为准。

## 3. 扩展方式（可操作示例）

以“新增一个不直接改实体/资源底层的托管 View 类型”为例：

1. **源码位置**：在 `Assets/Game/Runtime/Features/Views/` 新增 `MyView : ViewObject`（如需要加载 Prefab，可组合或扩展 `PrefabView`，不必新建 asmdef）。在 `OnCreate` 中只建立本地状态并记录 `LifecycleVersion`；异步结果必须在回调时把捕获版本传给 `TrackResource(resource, version)`，在 `OnRelease` 中解除订阅、清除引用。不要自己持有 `ResourceManager` 跨 View 生命周期，也不要在 `OnCreate` 中假定资源已到达。
2. **资源与凭证**：若需要新的资源类型，实现 `IViewResource.Release()`，保证重复结束不重复归还；由宿主（或所属业务工厂）在资源到达时 `TrackResource`，最终结束交还 `ViewFactory`。如果使用 `PrefabView`，只通过 `SetResources`、`Load`/`LoadBound`，不要绕过 `ViewFactory` 直接销毁克隆；需要模型挂点时在模型 Prefab 根挂 `ViewSocketMap` 并配置 `sockets`（`id` → `Transform`）与 `modelHeight`，不要手改 GUID。`ViewMonoComponent` 由 `LoadBound` 在实例根获取或 `AddComponent`，源 Prefab 可预挂也可不挂；`Bind` 已绑定会抛异常，释放前必须 `Unbind`。
3. **接入与影响**：`ViewFactory` 由 `EntitySession` 创建并供 `EntityView` 使用；如新增类型需要进入实体表现生命周期，修改 `Assets/Game/Runtime/Features/Entities/EntityView.cs` 或对应装配入口（会触达 `game-entities`，同程序集内双向引用需独立复核）。通用层保持不知道实体/资源模块；若新增 FX 请求字段或绑定方式，改 `FxRequest.cs`/`FxPlayer.Playback.cs` 并检查 `FxBindingSnapshot`/`IFxPresentationBinding` 的 `Entities` 实现，且保持观众只在 `Play` 判定、资源一次归还。
4. **验收**：在 `Assets/Game/Tests/EditMode/ViewFactoryTests.cs` 增加与现有 factory 约定一致的用例（正常创建/释放顺序、凭证失败仍清理其余、重复释放/版本过期拒绝），资源装配分支放到 `Assets/Game/Tests/PlayMode/EntitySessionTests*.cs` 的真实入口链路或新增 `Fx*` PlayMode 夹具；`FxStarsConfiguration` 的字段变更先在 `Assets/Game/Tests/EditMode/FxStarsConfigurationTests.cs` 覆盖合法、缺省、非法和失败交付用例；运行对应 EditMode/PlayMode 测试并记录源版本与环境。若新增 Unity Prefab/组件，验收需同时检查 GUID/序列化引用未被改写、Prefab 实例在失败/取消/关闭路径只回收一次；本轮未执行这些命令或 Unity 验证。

## 4. 测试与证据

`MODULES.json` 归属 `game-views` 的测试文件均存在，但本轮**未运行**；下表“状态”均为静态核对结果，不能读作通过。环境中 Unity 版本/测试运行器未由本轮校对。

| 场景 | 入口与断言重点 | 源版本/环境 | 状态或证据 |
| --- | --- | --- | --- |
| ViewFactory 正常/边界/失败 | `Assets/Game/Tests/EditMode/ViewFactoryTests.cs`：按具体类型复用、释放顺序 `OnRelease` 先于凭证、凭证异常不阻断其余、View 清理失败隔离脏对象、创建重入回滚 | 08d90f7 / 未运行 | 文件存在；关键用例名如 `CreatesAndReusesViewsByConcreteTypeAfterFrameEnd`、`ReleaseEndsViewBeforeCredentialsAndEndsEachOnce`、`CredentialFailureDoesNotSkipOtherCredentials` |
| PrefabView 绑定/替换/迟到 | `Assets/Game/Tests/PlayMode/EntitySessionTests.cs`（同目录 `EntitySessionTests.*.cs`）中的 `BindsPrefabAndReturnsTheUnboundInstanceOnRetirement`、`StandalonePrefabViewLoadsWithoutEntityOrViewMonoComponent`、`ReloadingBoundModelUnbindsBeforeReusingPrefab`、`ReplaceDuringFirstLoadIgnoresLateOriginalAndKeepsEntity` 等；这些文件按 `MODULES.json` 归 `game-entities`，是 Views 的真实入口覆盖 | 08d90f7 / 未运行 | 文件存在；不属于 `game-views` 的 `testPaths` 条目，作为跨模块证据列出 |
| FX 播放正常/边界/失败 | `Assets/Game/Tests/EditMode/FxPlayerPlaybackTests.cs`：同地址独立句柄、过期/停止后迟到只归还一次、失败交付终止、观众只判一次、首次门控、AOI 两档、自然收尾、片内起点/倍速/延迟、不支持 seek、暂存迁移/到期/失败替换等；使用 `Assets/Game/Tests/Support/FxPlayerActivationProbe.cs` 观察激活 | 08d90f7 / 未运行 | 文件存在；该测试用 `FxPlayer` 内部构造和替身 `IFxResourceLoader`，非真实 Addressables/Bundle 验收 |
| FX 绑定（Entities 实现） | `Assets/Game/Tests/EditMode/FxPresentationBindingTests.cs`：真实 Unity Transform/Renderer 验证 `FxPresentationBindings` 与 `FxSocketBindings` 的槽位、换模、根平移、固定世界点、朝向、显隐；被测实现位于 `Entities` | 08d90f7 / 未运行 | 文件存在；跨 Views/Entities 边界，按 `MODULES.json` 列入 Views 测试路径 |
| Stars 配置与失败交付 | `Assets/Game/Tests/EditMode/FxStarsConfigurationTests.cs`：单位独立换算、ClipIn、缺省/显式零与 false、非法/相机/零时长拒绝、同步/异步失败交付只结束一次 | 08d90f7 / 未运行 | 文件存在；使用 JSON 夹具和 `FailingLoader`，不代表真实技能/Addressables 已接入 |
| PlayMode 探针与作用域 | `Assets/Game/Tests/PlayMode/FxActivationProbe.cs`、`FxPresentationLazyCreateProbe.cs`、`FxStagingStartupTests.cs`（`AppOwnsOneInactiveFxStagingRootAcrossSceneUnloadAndClosesIt`）、`FxWorldScopeTests.cs`（`ScopeCloseRejectsLateLeaseKeepsPersistentAndDoesNotTouchReplacement`、`PublicWorldVisibilityReadsLegacyAudienceOnlyWhenPlaying`）；测试夹具 `Assets/Game/Tests/Support/FxPlayerActivationProbe.cs` | 08d90f7 / 未运行 | 文件存在；探针/夹具本身不等于已运行测试 |
| 跨模块真实入口（EntitySession/FX/AOI） | `Assets/Game/Tests/PlayMode/EntitySessionTests.FxIntegration.cs`、`FxStagingFlow.cs`、`FxStagingBindings.cs`、`FxResourceDelivery.cs`、`FxPresentationFixes.cs`、`FxFollowingEntry.cs`、`FxWorldScene.cs`（按 `MODULES.json` 归 `game-entities` 的 `EntitySessionTests*.cs`） | 08d90f7 / 未运行 | 文件存在；覆盖真实 `EntitySession`、`PrefabView`、`FxPlayer`、真实场景/粒子与夹具，但本轮未执行 |
| ViewSync 移动仲裁 | `Assets/Game/Tests/EditMode/MovementArbitration/S01PositionOwnership.cs`、`S05AtomicLockPending.cs`、`S08SkillWhileLocked.cs`、`S09VisualPositionIsCurrent.cs` 及 `TestMotionRig.cs`；`MovementArbitrationScenarioTests` 是入口（归 `game-entities`） | 08d90f7 / 未运行 | 文件存在；历史记录见 [unity-test-report](../../Entities/unity-test-report.md)，非本轮结果 |
| 历史验收记录 | 实施计划 12-15～12-18 回执、AOI 验收、Stars 配置验收、回归矩阵 | 历史基线/旧工作区 | 仅历史证据（见 0.1）；不等同于当前 HEAD 通过 |

**明确缺口**：本模块 `MODULES.json` 的 `docsPaths` 尚未包含本页 `Docs/Engineering/Modules/Views.md`（本轮按指示未改其他文件，需索引维护时另行更新）；`game-views` 没有针对真实技能、UI、地图、玩家死亡/复活、完整 Addressables/Bundle/Player 的专属测试文件；`ViewSync` 没有 Views 模块自己的测试路径，仅有 `Entities` 仲裁测试覆盖；`FxStarsConfiguration`、`FxParticlePlayback` 的真实美术素材/性能未由本轮验证。

## 5. 已知限制、未验证项与下一步

- **当前实现限制**：`FxParticlePlayback.SupportsSeek` 仅对纯粒子（无 `Animator`/`Animation`/`TrailRenderer`/`MonoBehaviour`）且无启用子发射器的载荷成立；`CanFinishOnParticles` 还要求所有 Renderer 都是 `ParticleSystemRenderer`。其他媒体默认不能按进度精确补播，`RestartWhenSeekUnsupported=false` 时按跳过/结束处理。FX 资源交付必须 inactive；`FxPlayer` 在交付时发现根已激活会抛异常、清理并仅通过 `Debug.LogException` 记录，`Play` 返回值不保证仍在播放。`FxPlayer` 是主线程单线程结构，`playbacks` 按 ID 查找依赖单线程和帧末移除；尚未做性能/规模测量。`ViewSync` 尚未发现生产实例化位置。`PrefabView`/`FxPlayer` 的资源地址和美术根约定依赖调用方与资源系统，不在模块内校验资源目录结构。
- **未验证项（本轮）**：未运行 Unity Editor/EditMode/PlayMode/Player、Addressables/Bundle、静态检查工具或 CI；未打开任何场景/Prefab 检查 GUID；未验证 Mermaid 渲染和链接锚点实际解析；未运行历史验收记录中的测试，历史记录只作证据索引。`MODULES.json` 中模块状态仍为 `legacy`，不应据此页升级为 pilot。
- **工程决策/待确认**：五类 FX 生命周期归属（01～05）的玩家/效果/场景/UI/屏幕接线与死亡/复活规则、本地技能预播边界、后处理屏幕 FX 方案、资源显隐 Lint 工具，仍是既有文档中的已确认需求或待确认设计，尚未由当前生产链路证明；`MODULES.json` 的 `docsPaths` 是否纳入本页、是否升级模块状态需按模块交付规范另行确认。当前最合理的下一步是最小真实链路验证（真实地图/技能/死亡入口与真实 FX/模型资源），在此之前继续把本文与已有历史文档分别标注为静态当前态与历史证据；不要把计划或历史回执当作现有功能。

## 维护检查

- [ ] 实际目录、类型、方法签名与源码一致，图中无虚构内容。
- [ ] `MODULES.json` 的 `sourcePaths`/`docsPaths`/`testPaths` 与实际一致且不跨模块重叠。
- [ ] 文档、测试路径和未验证项已标明；新自研模块不以 legacy 逃避准入。
- [ ] Mermaid 语法已检查；未实际预览渲染时写明（本轮未预览）。
