# Project3D 实体与表现工厂

源码基线：`b3accbd`；以下 Mermaid 类图的表现入口已按 2026-12-14 工作区修订，旧导出图片仅作历史参考。业务结束、归还借用权、允许复用是三个时点。**实体和 View 自身清理失败都进入隔离队列；凭证清理失败不连带丢弃已清理成功的 View。**

## 工厂类图

`+` 公开，`−` 私有，`#` 受保护，`~` 程序集内。图中列关键签名；`FactoryObject.ReleaseInFactory`、`OnRelease` 和 `ViewObject.Owner` 的实际可见性为 `protected internal`。为兼容 Mermaid，字典字段省略泛型参数。实线空心三角表示继承，虚线空心三角表示接口实现。

```mermaid
%%{init: {"theme":"base","themeVariables":{"background":"#ffffff","primaryColor":"#eff6ff","primaryBorderColor":"#377ac2","primaryTextColor":"#16324f","lineColor":"#377ac2","edgeLabelBackground":"#ffffff","fontFamily":"Arial, PingFang SC, Microsoft YaHei, sans-serif","fontSize":"16px"},"class":{"hideEmptyMembersBox":false}}}%%
classDiagram
    direction TB
    class EntitySession {
        -EntityFactory entities
        -ViewFactory views
        -Dictionary entityViewsById
        -bool isClosed
        +Create~TEntity~(long entityId, Vector3 position) TEntity
        +RequestView(long entityId) void
        +TryRelease(long entityId) bool
        +ReleaseView(long entityId) bool
        +Close() void
    }
    class EntityView {
        -long entityId
        -ViewFactory views
        -PrefabView current
        -PrefabView pending
        ~RequestModel(Vector3 position) void
        #ReleaseInFactory() void
    }
    class EntityFactory {
        -Dictionary activeEntities
        +int ActiveCount
        +Create~TEntity~(long entityId, Vector3 position) TEntity
        +TryGet(long entityId, out Entity entity) bool
        +Release(Entity entity) bool
        ~CopyActiveIds(long[] buffer) int
        -RollbackCreate(Entity entity) void
    }
    class ViewFactory {
        -Dictionary activeViews
        -bool isClosed
        +Create~TView~() TView
        +Release(ViewObject view) bool
        +Close() void
        ~BorrowResource~T~() T
        ~RecycleResource~T~(T resource) void
        ~ReleaseAndReport(ViewObject view) void
        -ReleaseDetached(ViewObject view, List~IViewResource~ resources) void
    }
    class IFactory~TObject~ {
        <<interface>>
        +Create~T~() T
        +Release(TObject item) bool
    }
    class FactoryBase~TObject~ {
        <<abstract>>
        #RecycleFactory Pool
        #Borrow~T~() T
        #ReleaseAndRecycle(TObject item) void
        #ReleaseObject(TObject item) void
        #Submit(TObject item) void
    }
    class IRecycle {
        <<interface>>
        +bool IsInUse
        +OnRecycle() void
    }
    class Recyclable {
        <<abstract>>
        +bool IsInUse
        #OnRecycle() void
    }
    class IFactoryObject {
        <<interface>>
        +bool IsEnded
    }
    class FactoryObject {
        <<abstract>>
        +bool IsEnded
        #ReleaseInFactory() void
        #OnRecycle() void
    }
    class Entity {
        <<abstract>>
        +long EntityId
        +Vector3 Position
        ~Initialize(long entityId, Vector3 position) void
        #OnCreate() void
        #ReleaseInFactory() void
        #OnRelease() void
    }
    class ViewObject {
        <<abstract>>
        +long LifecycleVersion
        #ViewFactory Owner
        ~Begin(ViewFactory owner) void
        #IsLifecycleCurrent(long version) bool
        #TrackResource(IViewResource resource, long lifecycleVersion) bool
        #ReleaseInFactory() void
        #OnRelease() void
    }
    class PrefabView {
        -PrefabResourceUsage currentUsage
        +string CurrentAddress
        +bool IsBound
        +SetResources(ResourceManager resources) void
        #OnRelease() void
    }
    class IViewResource {
        <<interface>>
        +Release() void
    }
    class PrefabResourceUsage {
        -ViewFactory viewFactory
        -RequestHandle handle
        -SpawnedInstance instance
        -int activeCalls
        -bool canRecycle
        ~Start(string address) void
        +Release() void
        ~EndUse() void
        -TryRecycle() void
        #OnRecycle() void
    }
    class RecycleFactory {
        -Dictionary availableByType
        -Queue~IRecycle~ pendingRecycles
        -Queue~FactoryObject~ failedReleases
        -RecycleFrameDriver frameDriver
        +Init(Transform host) RecycleFactory$
        +Create~T~() T
        +Recycle(Recyclable item) void
        ~Borrow~T~() T
        ~Submit(Recyclable item) void
        ~Quarantine(FactoryObject failed) void
        ~ProcessPendingRecycles() void
        -RecycleItem(IRecycle item) void
        +Release() void
    }
    class RecycleFrameDriver {
        -RecycleFactory factory
        ~Bind(RecycleFactory owner) void
        -LateUpdate() void
    }
    class ExceptionService {
        -Action~Exception~ destination
        +Report(Exception exception) void
    }
    class ViewMonoComponent {
        +bool IsBound
        +Bind(Vector3 position) void
        +Unbind() void
    }
    class PrefabRecord {
        +int RefCount
        +double IdleSince
        #OnRecycle() void
    }
    SessionManager --> EntitySession : 管理会话
    EntitySession <|-- PlayerSession
    EntitySession <|-- AoiSession
    EntitySession <|-- SceneContentSession
    MonoBehaviour <|-- ViewMonoComponent
    EntitySession *-- EntityFactory : 逻辑实体
    EntitySession *-- ViewFactory : 表现对象
    EntitySession *-- "0..*" EntityView : 按实体 ID
    Entity --> "0..1" EntityView : 同 ID 由会话关联
    EntityFactory ..> EntityView : 借还
    EntityView --> ViewFactory : 按需创建模型
    EntityView --> "0..2" PrefabView : current 和 pending
    FactoryBase <|-- EntityFactory : Entity
    FactoryBase <|-- ViewFactory : ViewObject
    IFactory <|.. ViewFactory : ViewObject
    FactoryBase --> RecycleFactory : 注入原池
    FactoryBase ..> FactoryObject : 结束业务
    EntityFactory --> "0..*" Entity : 活动索引
    ViewFactory --> "0..*" ViewObject : 活动登记
    ViewFactory ..> IViewResource : 逆序释放
    IRecycle <|.. Recyclable
    IRecycle <|-- IFactoryObject
    Recyclable <|-- FactoryObject
    IFactoryObject <|.. FactoryObject
    FactoryObject <|-- Entity
    FactoryObject <|-- EntityView
    FactoryObject <|-- ViewObject
    ViewObject <|-- PrefabView
    Recyclable <|-- PrefabResourceUsage
    Recyclable <|-- PrefabRecord
    IViewResource <|.. PrefabResourceUsage
    PrefabView --> "0..1" PrefabResourceUsage : 当前凭证
    PrefabResourceUsage --> "0..1" ViewMonoComponent : 绑定
    PrefabResourceUsage ..> ResourceManager : Spawn 和 Recycle
    RecycleFactory ..> Recyclable : 写入借用状态
    RecycleFrameDriver ..> RecycleFactory : 帧末处理
    RecycleFactory ..> ExceptionService : 报告回收异常
```

`IFactoryObject` 不提供业务清理方法。只有 `ViewFactory` 实现无参创建契约；实体必须带 ID 和位置。公共池拒绝直接借还业务对象，普通托管凭证使用原池的 `Create` 和 `Recycle`，Prefab 实例由 `ResourceManager` 管理。

## 生命周期流程图

```mermaid
%%{init: {"theme":"base","themeVariables":{"background":"#ffffff","primaryColor":"#eff6ff","primaryBorderColor":"#377ac2","primaryTextColor":"#16324f","lineColor":"#377ac2","edgeLabelBackground":"#ffffff","clusterBkg":"#ffffff","clusterBorder":"#b6d1ed","fontFamily":"Arial, PingFang SC, Microsoft YaHei, sans-serif","fontSize":"16px"},"flowchart":{"curve":"stepAfter","nodeSpacing":24,"rankSpacing":38}}}%%
flowchart TB
    subgraph CreateGroup["01　创建与登记"]
        EC["EntityFactory.Create：校验非零、未占用 ID"] --> EB["Borrow：IsInUse = true，IsEnded = false"]
        EB --> EI["Initialize → OnCreate → 登记 ID"]
        EI -->|成功| EOK["交付实体；可独立存在"]
        EI -->|失败| ERB["回滚本次借用，保留创建首错"]
        VC["ViewFactory.Create：检查工厂未关闭"] --> VB["Borrow：IsInUse = true，IsEnded = false"]
        VB --> VI["先登记凭证列表 → Begin → OnCreate"]
        VI -->|仍持有本次登记| VOK["交付 View"]
        VI -->|失败或重入| VRB["只清理本次借用，不碰复借后的对象"]
    end
    subgraph ExitGroup["02　退役与凭证清理"]
        EOK -->|TryRelease| Find{"实体仍活动？"}
        Find -->|否| No["返回 false"]
        Find -->|是| Detach["摘下旧 EntityView，按 ID 和引用核对实体并摘索引"]
        Detach --> EEnd["ReleaseAndRecycle → ReleaseObject：IsEnded = true<br/>OnRelease 后 finally 清 ID、位置"]
        ERB -->|未登记，不查旧表现| EEnd
        EEnd -->|自身成功| SubmitE["Submit：正常队列，IsInUse = false"]
        EEnd -->|自身抛错| QE["Quarantine：隔离实体，IsInUse = false"]
        SubmitE --> Old{"本次退役有摘下的旧表现？"}
        QE --> Old
        Old -->|无| Finish["保留首错，次级异常只报告"]
        Old -->|有| EClose["按旧引用 Close：先 pending 后 current"]
        EOK -->|ReleaseView 只摘表现| EClose
        EClose --> VEnd["ViewFactory.Release：核对 Owner 并摘本次记录"]
        VOK -->|直接释放| VEnd
        VEnd --> VSelf["ReleaseObject：IsEnded = true<br/>OnRelease 后 finally 清 Owner"]
        VRB -->|仍需清理| VSelf
        VSelf -->|自身成功| Cred["逆序逐个 Release 凭证；出错仍继续"]
        VSelf -->|自身抛错| QV["Quarantine：隔离 View，IsInUse = false"]
        QV --> Cred
        Cred -.-> Pref["取消请求并归还实例；清理成功且 activeCalls 为 0 后凭证归原池"]
        Cred --> Clean{"View 自身清理成功？"}
        Clean -->|是| SubmitV["Submit：正常队列，IsInUse = false"]
        Clean -->|否，已隔离| Finish
        SubmitV --> Finish
    end
    subgraph FrameGroup["03　帧末回收"]
        Tick["RecycleFrameDriver.LateUpdate<br/>记录 count 和 failedCount"] --> Next{"本批还有正常项？"}
        Next -->|有| Iso{"出队项命中隔离队列？"}
        Iso -->|是，跳过| Next
        Iso -->|否| Callback["IRecycle.OnRecycle"]
        Callback -->|成功| Put["按实际类型入空闲池，允许复借"]
        Callback -->|失败| Drop["上报并丢弃"]
        Put --> Next
        Drop --> Next
        Next -->|无| Added{"正常队列有新增项？"}
        Added -->|无| Clear["清空隔离记录"]
        Added -->|有| Keep["只移除前 failedCount 条隔离记录<br/>新增归还与隔离记录留到下一轮"]
    end
    Finish -.->|由帧驱动另行推进| Tick
```

- **提交失败不同于对象清理失败。** 普通提交抛错不进隔离队列。实体提交失败仍关闭旧表现；View 凭证失败不阻止已清理成功的 View 提交。
- **回滚不按 ID 查旧表现。** 尚未登记的实体只回滚本次借用；若会话在创建中关闭，会话复核后释放已登记实体。
- **关停时**停用帧驱动，处理当前批次，再清除两条队列和空闲库存。
