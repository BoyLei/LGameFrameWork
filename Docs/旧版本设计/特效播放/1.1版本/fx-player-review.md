# FxPlayer 历史评审 1.1：两层播放契约

> 原样保留旧评审，不作为当前方案。参见 [现行 FX 设计](../../../Entities/fx-player-design.md)。

## 历史评审图：两层播放契约的早期版本（已被现行三图取代）

本节仅保留原评审图。这里的接口、直挂迁移责任和即时停止流程不作为当前方案。

```mermaid
flowchart LR
  A["上层调用：技能／场景／UI<br/>给触发时钟、已解析输入与可选 Scope"] --> B["强类型 Play；仅可停止者提供 Stop"]
  B --> F["FxPlayer"]
  B --> O["AudioPlayer / CameraPlayer / TimelinePlayer<br/>各用自己的请求与结果"]
  S["单游戏运行上下文：每类共享一个实例，不跨会话静态单例"] -.-> F
  S -.-> O
  F --> W["世界点位"]
  F --> E["实体宿主／槽点"]
  F --> U["UI 锚点"]
  F --> R["实例与资源归还由 FxPlayer 唯一负责"]
  U -.-> T["屏幕覆盖效果与后处理归属待定"]
```

```mermaid
flowchart TD
  A["Play 请求：播放设置＋本次绑定＋时钟／Scope"] --> B["登记句柄；借用资源并等挂点"]
  B --> C{"本次仍有效且未过期？"}
  C -->|否| D["摘记录，取消／归还；迟到实例直接还"]
  C -->|是| E{"姿态需要主动解耦？"}
  E -->|否| F["普通层级继承；仅跟位置只随角色根平移"]
  E -->|是| G["动画后只读缓存引用，写外层挂点"]
  F --> H["就绪才显示；从既定触发时钟补播，不续时"]
  G --> H
  H --> I{"换模或结束"}
  I -->|直挂换模| J["迁外层挂点；不重播"]
  I -->|主动更新换模| K["换缓存引用，不迁父节点"]
  I -->|到期／Stop／Scope 关闭| D
```

```mermaid
classDiagram
  class SessionManager {
    +FxPlayer Fx
    +AudioPlayer Audio
    +CameraPlayer Camera
    +TimelinePlayer Timeline
  }
  class FxPlayer {
    -List~FxInstance~ active
    -List~FxInstance~ poseUpdates
    +Play(FxRequest request) FxInstance
    +Stop(FxInstance handle) bool
    ~Rebind(EntityPresentation host) void
    ~UpdateActivePose() void
  }
  class FxRequest {
    +FxPlaybackSettings Settings
    +FxBinding Binding
    +TriggerTime
    +OptionalScope
  }
  class FxPlaybackSettings {
    +Address
    +Duration
    +EmissionDelay
    +ClipIn
    +Speed
    +Loop
  }
  class FxBinding {
    +Space
    +PositionSource
    +RotationSource
    +SocketId
    +LocalOffset
  }
  class FxInstance {
    -State
    -BorrowedPrefab
    -OuterAnchor
    -CachedSocketRefs
  }
  class EntityPresentation {
    -CurrentModel
    ~Rebind() void
    ~Close() void
  }
  SessionManager *-- "1" FxPlayer
  FxPlayer *-- "0..*" FxInstance : 记录与句柄是同一个对象
  FxPlayer ..> FxRequest : 接收并解析一次
  FxRequest *-- "1" FxPlaybackSettings
  FxRequest *-- "1" FxBinding
  FxInstance --> "0..1" EntityPresentation : 本次显形宿主
  EntityPresentation ..> FxPlayer : 换模／退场
```

Scope 只是调用方声明的批量结束边界，不拥有第二份实例。只写外层挂点，保留美术根 local TRS。上层决定何时触发、何时停止；阶段清理不补播起始事件。既有预播决定不变。图示名称和签名供评审，不代表已实现或冻结。镜头震动／偏移仍是相机事件；面向相机仍是普通 FX 朝向，屏幕覆盖与渲染后处理的归属不在本图定案。

