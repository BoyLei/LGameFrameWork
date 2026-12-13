# 实体、表现工厂与借还状态

基类借出对象，并在实体结束时决定正常回收或异常隔离。关联清理由会话和具体工厂负责。对象负责清自己的字段。业务立即结束，托管对象通过帧末校验后才能复用。

## 工厂分工

```mermaid
classDiagram
    class IRecycle {
        <<interface>>
        +bool IsInUse
        +OnRecycle()
    }
    class Recyclable {
        <<abstract>>
        +bool IsInUse
        #OnRecycle()*
    }
    class IFactoryObject {
        <<interface>>
        +bool IsEnded
    }
    class FactoryObject {
        <<abstract>>
        +bool IsEnded
        #ReleaseInFactory()*
        #OnRecycle()
    }
    class IFactory {
        <<interface>>
        +Create~T~() T
        +Release(TObject item) bool
    }
    class EntityFactory {
        +Create~T~(long id, Vector3 position) T
        +Release(Entity entity) bool
    }
    class EntitySession {
        +TryRelease(long entityId) bool
        +ReleaseView(long entityId) bool
    }
    class ViewFactory {
        +Create~T~() T
        +Release(ViewObject view) bool
    }
    class FactoryBase {
        <<abstract>>
        #Borrow~T~() T
        #ReleaseAndRecycle(TObject item)
        #ReleaseObject(TObject item)
    }
    IRecycle <|.. Recyclable
    Recyclable <|-- FactoryObject
    FactoryObject <|-- Entity
    FactoryObject <|-- ViewObject
    RecycleFactory ..> Recyclable : 写入借用状态
    IRecycle <|-- IFactoryObject
    IFactoryObject <|.. FactoryObject
    IFactory <|.. ViewFactory
    ViewObject <|-- PrefabView
    EntitySession --> EntityFactory
    EntitySession --> EntityView : 按实体 ID 管理
    EntitySession --> ViewFactory
    EntityView --> ViewFactory : 创建与替换
    FactoryBase <|-- EntityFactory : Entity
    FactoryBase <|-- ViewFactory : ViewObject
    FactoryBase --> RecycleFactory : 注入的托管池
    FactoryBase ..> FactoryObject : 写入业务状态
    EntityFactory --> Entity : 活动索引
    ViewFactory --> ViewObject : 活动记录
    ViewFactory --> IViewResource : 登记与结束
    PrefabView --> PrefabResourceUsage : 当前请求
    IViewResource <|.. PrefabResourceUsage
    Recyclable <|-- PrefabResourceUsage
    Recyclable <|-- PrefabRecord
    PrefabResourceUsage --> ResourceManager : 借还实例
    EntityFactory ..> ExceptionService : 创建回滚错误
    ViewFactory ..> ExceptionService : 次级错误
    EntitySession ..> ExceptionService : 次级错误与批量关闭
    RecycleFactory ..> ExceptionService : 帧末错误
```

- [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) 为每个会话创建两个工厂并传入同一份托管池。EntityFactory 先校验 ID，初始化成功后才登记。ViewFactory 先登记活动记录和空凭证列表，再 Begin，以便创建时登记凭证。
- 实体可以独立存在。`RequestView` 首次创建，`ReplaceView` 成功绑定后才切换，失败保留旧表现；`ReleaseView` 不退役实体。可选地址解析器按实体类型选择保底地址，不传时使用原地址。
- `EntityView` 是会话内的托管协调对象，维护 current 和 pending；Prefab 根节点绑定的是 `ViewComponent`，不持有逻辑实体。原 EntityView 组件的脚本 GUID 随组件迁移到 ViewComponent。

## 创建和释放接口

[`IFactory<TObject>`](../../Assets/LGameFramework/Runtime/Core/IFactory.cs) 只约定无参数的 `T Create<T>() where T : TObject, new()` 和 `bool Release(TObject item)`。它适用于不需要额外参数就能交付可用对象的工厂。

- **通用借出：** `FactoryBase.Borrow<T>()` 是受保护的非虚方法，只调用托管池借实例并设置 `IsEnded = false`。基类不接收创建参数，不决定初始化或登记顺序。
- **实体：** 业务调用 `EntityFactory.Create<T>(id, position)`。调用方负责业务参数；索引保留两条不变量：0 表示未初始化，活动 ID 不能重复。子工厂借到实例后自己调用 `entity.Initialize(id, position)`，成功后才登记。它不实现无参创建接口，防止拿到没有身份、未登记且无法按归属释放的实体。
- **View：** `ViewFactory` 实现 `IFactory<ViewObject>`。直接调用或通过接口调用 `Create<T>()` 都先借实例，登记本次凭证列表，再执行 `Begin(this)`，不能绕过归属和生命周期初始化。
- **释放：** 具体工厂的公开 `Release` 对空值、重复或外厂对象返回 false。工厂各自核实归属、摘自己的活动索引。基类的 `ReleaseObject(item)` 置 `IsEnded = true` 并调用 `ReleaseInFactory()`。
- **实体工厂：** `EntityFactory.Release(entity)` 按 ID 和实例引用核实归属，摘索引后只调用 `FactoryBase.ReleaseAndRecycle(entity)`。基类负责结束自身、成功提交正常回收、清理失败送异常隔离队列并原样重抛。尚未登记的创建回滚也走此路径，但仍以原创建异常为首错。工厂不接收旧表现或关联回调。
- **会话：** `EntitySession.TryRelease(id)` 找不到活动实体时返回 false；否则先摘下旧表现，再调用一次实体工厂的 `Release`，最后关闭摘下的旧表现。实体释放抛错也关闭旧表现，清理异常不会转成 false。`ReleaseView(id)` 仍只关闭表现。
- **表现工厂：** `ViewFactory.Release(view)` 用 Owner 和活动表核实归属，结束本次登记的全部凭证，再按 View 自身清理结果决定是否提交。

```mermaid
flowchart TD
    E["EntityFactory.Create(id, position)"] --> ED["检查保留 ID 和重复登记"]
    ED --> EB["Borrow：借出，IsEnded = false"]
    EB --> EI["entity.Initialize：写身份和位置，执行 OnCreate"]
    EI --> ER["按 ID 登记，返回活动实体"]
    V["ViewFactory.Create() / IFactory.Create()"] --> VD["检查工厂未关闭"]
    VD --> VB["Borrow：借出，IsEnded = false"]
    VB --> VR["登记本次凭证列表"]
    VR --> VI["view.Begin：记录 Owner，执行 OnCreate"]
    VI --> VC{"仍是本次登记？"}
    VC -->|"是"| OK["返回活动 View"]
    VC -->|"否"| REJECT["拒绝返回，不碰下一次借用"]
    EI -.->|"失败"| R["具体工厂自行清理已借实例，保留原创建异常"]
    ER -.->|"登记失败"| R
    VR -.->|"登记失败"| R
    VI -.->|"失败且仍持有本次登记"| REMOVE["先摘除本次记录"]
    REMOVE --> R
```

## 状态与时点

[IRecycle](../../Assets/LGameFramework/Runtime/Core/IRecycle.cs) 只提供 `IsInUse` 的 getter 和入池回调。[Recyclable](../../Assets/LGameFramework/Runtime/Core/Recyclable.cs) 保存唯一一份 `public bool IsInUse { get; internal set; }`，并把显式接口回调转给受保护的 `OnRecycle()`。[FactoryObject](../../Assets/LGameFramework/Runtime/Core/FactoryObject.cs) 封闭该回调并统一校验 `IsEnded`。其非公开清理入口由工厂调用，再交给实体或 View，具体业务类只实现自己的 `OnRelease()`。

- [RecycleFactory](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs) 用 `Create<T>() where T : Recyclable, new()` 借出普通对象，用 `Recycle(Recyclable item)` 接收普通对象归还。业务对象只通过所属工厂借还。只有 `IRecycle` 接口引用不足以提交。业务工厂的对象必须继承实现了 `IFactoryObject` 的 `FactoryObject`；可池化的 View 凭证还必须实现 `IViewResource`。
- 跨程序集的普通业务代码不能写入；同程序集类型、子类和获授权的友元程序集可见 internal setter。只有 `RecycleFactory` 可写 `IsInUse`，只有 `FactoryBase` 可写 `IsEnded`，[回收 lint](recycle-lint.md) 按真实符号拦截其他写入。这是工程约束，不是 C# 对某个独立类的私有授权。

| 业务对象的时点 | IsEnded | IsInUse | 能否复用 |
| --- | --- | --- | --- |
| 直接构造，尚未借出 | false | false | 否，不在池中 |
| FactoryBase.Borrow 返回，进入 OnCreate | false | true | 否 |
| 摘除登记，进入 ReleaseInFactory / OnRelease | true | true | 否，尚未提交 |
| Recycle 校验通过并提交 | true | false | 否，进入正常待回收队列 |
| 对象自身清理抛错，Quarantine 隔离 | true | false | 否，隔离记录保留到对应回收批次或关停 |
| View 自身清理抛错 | true | false | 否，继续结束凭证，View 进入隔离队列 |
| OnRecycle 成功后进入空闲池 | true | false | 是 |
| OnRecycle 失败 | 不变 | false | 否，报告错误并丢弃 |

`IsEnded` 表示业务生命周期已结束；`IsInUse = false` 只表示没有借用权，不代表已可复借。实体的正常待回收队列和异常隔离队列都由借出时注入的 `RecycleFactory` 持有。隔离对象不执行 `OnRecycle`、不重试、不进库存；对应回收批次结束或关停时清除队列引用。未借出、已提交或隔离的对象再次 Recycle 会抛错。View 仍按自身结束、逐个释放凭证、成功才提交的原顺序处理。

## 释放链

```mermaid
sequenceDiagram
    participant S as EntitySession
    participant F as EntityFactory
    participant B as FactoryBase
    participant E as Entity
    participant C as EntityView
    participant V as ViewFactory
    participant O as ViewObject
    participant P as RecycleFactory
    S->>S: TryRelease(id) 找到活动实体，摘下旧 EntityView（若有）
    S->>F: Release(entity)
    F->>F: 按原 ID 和引用核对归属，再摘索引
    F->>B: ReleaseAndRecycle(entity)
    B->>E: 置 IsEnded = true，再调用 ReleaseInFactory()
    E->>E: OnRelease，finally 清 ID 和位置
    alt Entity 自身清理成功
        B->>P: Submit(entity)，IsInUse = false，帧末前不可复借
    else Entity 自身清理失败
        B->>P: Quarantine(entity)，IsInUse = false，不进入库存
        B-->>F: 原样抛出清理异常
    end
    F-->>S: 返回或抛出原始错误
    opt 有旧表现记录
        S->>C: 直接 Close()，实体清理失败也继续
        loop 先 pending 后 current，跳过空项
            C->>V: Release(view)
            V->>V: 核对 Owner，摘活动记录，保留本次凭证列表
            V->>O: FactoryBase 置 IsEnded = true，再调用 ReleaseInFactory()
            O->>O: OnRelease，finally 清 Owner
            opt View 自身清理失败
                V->>P: FactoryBase 将 View 隔离，不进库存
            end
            V->>V: 逆序移除并逐个 Release 凭证
            opt View 自身清理成功
                V->>P: Submit(view)
            end
        end
    end
    Note over S,F: 处理完后重抛首错，次级错误只报告
    Note over P: 帧末处理本轮队列
    P->>P: 正常对象逐个 OnRecycle，成功后按类型入池
    P->>P: 清除本批隔离记录，不调用 OnRecycle
```

[FactoryBase](../../Assets/LGameFramework/Runtime/Core/FactoryBase.cs) 在借出时将 `IsEnded` 置 false；退役和创建回滚都先置 true，再调用对象的非公开 `ReleaseInFactory()`。Entity 的 OnRelease 为抽象方法，ViewObject 的 OnRelease 为虚方法；基类在 finally 清理自己的字段，不要求子类记住调用 base。自身清理成功与否独立决定能否提交。关联清理失败不连带丢弃本对象。

[PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs) 通过原 ViewFactory 的内部 BorrowResource 和 RecycleResource 借还凭证，不向业务开放通用池。凭证取消请求并归还已交付实例，成功且加载入口和回调全部退出后才提交回收。工厂关闭后拒绝新借出，仍允许已借凭证归还原池。托管的 PrefabRecord 和凭证参与 IRecycle 回收，不是 IFactoryObject；Prefab 实例及其 Mono 组件由 ResourceManager 管理。

## 回调重入

- **业务约束：** `Entity.OnCreate` 和 `OnRelease` 只处理当前实体，允许查询配置，不在钩子里创建实体。新实体由外部业务入口创建；[P3D003](recycle-lint.md#实体钩子创建限制) 检查直接调用和可解析的同类辅助方法。
- **底层防御：** 实体退役时先把旧表现从会话索引摘下，再执行实体的 `OnRelease`。旧表现按摘下的引用关闭，不按 ID 二次查找。正常情况下，关闭旧表现时实体已提交（`IsInUse = false`），但帧末之前创建同类型实体不会借到它。即使测试通过外部回调模拟同 ID 重建，新实体也查不到旧表现，旧退役流程不会取消新请求。
- `ViewFactory.Create` 在 `OnCreate` 返回或抛错时，核对活动记录是否仍指向本次创建的凭证列表。正常情况下，创建回调里结束自身并立刻再创建，会借到另一个对象，外层不得返回已结束的 View。仅在测试中强制提前处理回收队列，可以模拟同一对象立即复借；外层不能返回或回滚新借用，异常时保留原创建异常。

## 错误边界

- 同步工厂尝试完成所有清理后保留堆栈重抛首错；创建失败保留原异常，回滚错误只报告。会话关闭时按实体捕获并报告，不中断后续退出。
- **错误不复活对象。** 摘除后不恢复字典。自身清理失败仍释放关联项，但不提交正常回收。自身清理失败的实体或 View 进入异常隔离队列，普通提交错误直接上抛，不混入该队列。实体清理或提交出错时，旧表现的关闭错误只上报，不覆盖实体错误。只有旧表现关闭出错时，实体已提交，会话原样抛出表现错误。
- 基类只为隔离失败对象捕获自身清理异常，用 `throw;` 保留原异常和堆栈；不包装、不写入异常 `Data`。同步首错由调用方捕获；创建回滚错误、被首错压住的次级错误和异步边界错误交给现有 `ExceptionService`，不重复记录每次重抛。
- 表现失败不退役实体。异步通知或替换成功后的旧表现清理错误由 ReleaseAndReport 报告，不撤销新绑定。
- AppMain 最先启动 ExceptionService，最后关闭，默认写入 Unity 日志。启动时，回收工厂在应用宿主绑定框架内部的 `RecycleFrameDriver`。它在较晚执行的 `LateUpdate` 中推进本轮队列；业务只能 `Recycle` 提交，不能调用 `ProcessPendingRecycles`。回收期间新提交的对象留到下一轮。关闭服务会停用驱动，处理本轮队列并清空库存。当前按帧驱动，不按 0.1 秒节流。
