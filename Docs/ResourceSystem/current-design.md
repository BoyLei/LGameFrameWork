# 资源管理：运行时设计

[接口契约](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md) · [交接](next-round.md) · [详细 UML](uml-after-fixes/index.html) · [详细类图](uml-after-fixes/classes.svg) · [详细架构图](uml-after-fixes/architecture.svg)

> 本页对应 2026-12-14 的资源设计。本次发布只更新文档和图，不包含运行时代码与测试。

**适用范围**：Project3D 游戏主链，2026-12-14 本地工作区。以 `ResourceManager` 为业务入口，`ResourceRuntime` 记账。示例里的 `ResourceService / ResourceScope` 不是这条链路。历史归档：[1.0 修复前](../旧版本设计/资源管理/1.0版本/README.md) · [1.1 关闭与重试调整后](../旧版本设计/资源管理/1.1版本/README.md)。

## 1. 类图：谁持有状态

```mermaid
classDiagram
    direction TB
    class ServiceModule~T~
    class ResourceManager {
        -retiringLoads
        -PruneRetiringLoads()
        +Load()
        +Release(asset)
        +Spawn()
        +TrySpawn()
        +Recycle()
        +Prewarm()
        +Tick()
        +Release()
    }
    class ResourceRuntime {
        -entriesByKey
        -assetDeliveries
        -nodesByInstance
        -instancesById
        RegisterAssetDelivery()
        ConfirmDestroyedInstance()
    }
    class IResourceReference {
        <<interface>>
        Handle
        RefCount
        IdleSince
    }
    class AssetEntry {
        RefCount
        IdleSince
    }
    class PrefabRecord {
        Address
        instances
        RefCount
    }
    class InstanceState {
        <<enumeration>>
        Reserved
        Borrowed
        Pooled
        Destroying
    }
    class GameObjectPool {
        idleInstances
        pendingReleases
        Capacity
        IdleSeconds
        ~Get()
        ~Put()
        +Release()
    }
    class Request {
        Version
        Owner
        DetachLoadCompletion
        IsCancelled
        IsDone
    }
    class RequestHandle {
        <<struct>>
        version
        +Cancel()
    }
    class SpawnedInstance {
        <<struct>>
        instanceId
        borrowVersion
        GameObject
    }
    class IObjectPool {
        <<interface>>
    }
    class AsyncOperationHandle~TAsset~
    Request ..> AsyncOperationHandle : 同一泛型委托退订
    ServiceModule <|-- ResourceManager
    ResourceManager *-- "0..1" ResourceRuntime : 当前运行账本
    ResourceManager --> "0..*" Request : 按资源键保护请求
    ResourceManager --> "0..*" GameObjectPool : 每地址一池
    ResourceManager ..> Addressables : 加载和释放句柄
    ResourceManager ..> SpawnedInstance : 交付借用凭证
    ResourceManager ..> RequestHandle : 返回请求凭证
    RequestHandle --> Request : 按版本取消
    SpawnedInstance ..> ResourceRuntime : 弱引用查验借用版本
    ResourceRuntime --> "0..*" IResourceReference : 地址和类型索引
    IResourceReference <|.. AssetEntry
    IResourceReference <|.. PrefabRecord
    Recyclable <|-- PrefabRecord
    PrefabRecord --> InstanceState : 每个克隆登记状态
    ResourceRuntime --> RecycleFactory : 借还 PrefabRecord
    IObjectPool <|.. GameObjectPool
    PoolManager --> GameObjectPool : 仅按键登记
```

- 条目按地址和资源类型索引。普通资源以交付记录计数；Prefab 以已登记克隆计数，实例身份、借出版本和状态是 `PrefabRecord.instances` 中的元组，并非另一个实例记录类。
- `GameObjectPool` 只实现非泛型 `IObjectPool`，仍占用全局唯一键。`PoolManager.Find<GameObject>(资源地址)` 返回 null；普通泛型池的查找不变。资源池借还只能从资源管理入口走。
- `RequestHandle` 校验请求版本，`SpawnedInstance` 校验这一次借用；两者不可代替。资源请求订阅的是实际加载类型对应的泛型事件，关闭时用同一委托解绑。

## 2. 生命周期设计：引用、库存与销毁

```mermaid
flowchart TD
    L["Load / Spawn / Prewarm"] --> K{"同键的旧操作还在收尾？"}
    K -->|是| W["Tick 重查，其他键不受影响"]
    W --> K
    K -->|否| H["按地址和类型共享加载句柄，每份请求单独订阅"]
    H --> C{"交付前请求仍有效？"}
    C -->|取消或 owner 被销毁| SK["不回调，不替其他请求释放共享句柄"]
    C -->|有效| T{"加载结果"}
    T -->|失败| FAIL["回调失败；仅业务主动重请才在原批次结束后再加载"]
    T -->|普通资源| AST["先登记再交付：引用数 +1"]
    AST --> REL["Release 归还一次交付：引用数 -1"]
    T -->|Spawn| HAS{"有可借实例？"}
    HAS -->|无| MAKE["在未激活节点下克隆并登记：实例数 +1"]
    T -->|Prewarm| PRE["每个预热请求每次 Tick 至多创建一个"]
    PRE --> MAKE
    MAKE --> P["Pooled：空闲库存"]
    HAS -->|有| B["借出版本递增，进入 Borrowed 后激活"]
    P -->|借出| B
    SY["TrySpawn 只查库存；无库存返回 false"] -->|命中| B
    B --> REC["Recycle 验证实例和版本；旧凭证失效"]
    REC -->|可以回池| P
    REC -->|不留库存| D["提交 Destroy，等待确认"]
    P -->|到期或超量被摘除| D
    D --> CONF["确认对象已销毁并注销：实例数 -1"]
    REL --> ZERO{"引用数为零、加载终结、无保护请求且达到淘汰条件？"}
    CONF --> ZERO
    FAIL --> ZERO
    SK --> ZERO
    ZERO -->|是| E["摘除条目，归还所持 Addressables 引用"]
    ZERO -->|否| WAIT["留在账本，后续轮扫"]
    E -->|Prefab 记录| F["提交 RecycleFactory，帧末再回收记录对象"]
```

**取消只影响未交付部分。** 失效 owner 不接收新结果，不会代替业务归还已交付的实例或资源；已完成的预热库存也不会因取消被回滚。借出与归还均不改变已登记克隆数。运行中，即使 Unity 已接收 Destroy，仍须确认对象消失；服务关闭则走下述独立清退顺序。

**等待按键隔离。** 重开遇到旧服务仍在启动、释放或尚未完成的同键操作时暂缓。句柄一旦失效，不必等待。若首次观察到完成的帧为 N，且其他持有者使它仍有效，N 和 N+1 帧仍保护，最早在 N+2 帧的 Tick 移除保护。随后重新获取服务自己的引用；SDK 复用同一个资产不等于旧请求再次交付。该记录不持有额外引用，也不会再次释放句柄。

## 3. 架构图：启动、业务与驱动

```mermaid
flowchart TB
    subgraph Host["启动与驱动"]
        U["UnityAppEntry"] -->|Awake / Update| A["AppMain"]
        Q["ResourceQuality.json / ResConfig"] -->|资源配置| A
        A -->|初始化 / Tick| M["ResourceManager"]
        A -->|初始化 / Tick| PM["PoolManager"]
        A -->|初始化| RF["RecycleFactory"]
        A --> S["SessionManager"]
    end
    subgraph Use["业务使用"]
        S --> EV["EntityView"]
        EV --> PV["PrefabView / PrefabResourceUsage"]
        PV -->|Spawn / Recycle| M
        US["普通资源调用方"] -->|Load / Release| M
    end
    subgraph Work["资源服务内部"]
        M -->|请求保护、重启等待、预热、淘汰| R["ResourceRuntime：资源与实例账本"]
        M -->|借还与清理| P["每个地址一个 GameObjectPool"]
        M -->|登记和注销资源池| PM
        R --> AS["AssetEntry：普通资源交付"]
        R --> PR["PrefabRecord：实例身份与版本"]
        R -->|借还 PrefabRecord| RF
    end
    subgraph Backend["Unity 与 Addressables"]
        M -->|加载与释放| AD["Addressables"]
        AD -.->|泛型完成回调| M
        M -->|克隆、激活、销毁| GO["Unity GameObject"]
        DR["RecycleFrameDriver.LateUpdate"] -->|ProcessPendingRecycles| RF
    end
```

- **每帧**：`AppMain.Tick` 先推进通用池，再推进资源服务。资源 Tick 先清理旧键等待记录、推进已排队的重请，再处理预热、池清理、实例扫描和条目淘汰。手动推进到期清理与常规池清理共用本帧预算。
- **帧末**：`RecycleFactory.Init(host)` 绑定的 `RecycleFrameDriver` 处理托管对象回收，不负责资源卸载、销毁确认或场景切换。
- **关闭**：业务会话 → 资源服务 → 通用池 → 回收工厂 → 异常服务。资源内部先终结请求、清实例账本并注销所属池，再保护所有旧键，最后逐项交还 Addressables 引用。原评审中的关服顺序、同键失败后主动重请已在本轮之前修正。

### 当前边界

普通资源仍按对象引用归还，无法防止同一调用方重复归还别人的份额。本轮不引入逐次交付凭证，不合并预热和清理预算，也不拆分管理器。当前按完成观察帧保护回调收尾，不为一直未完成的底层加载设置超时。
