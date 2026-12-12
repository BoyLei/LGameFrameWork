# 实体、表现工厂与借还状态

工厂只编排创建、退役和关联清理。对象负责清自己的字段。业务立即结束，托管对象通过帧末校验后才能复用。

## 工厂分工

```mermaid
classDiagram
    class IRecycle {
        <<interface>>
        +bool IsInUse
        +OnRecycle()
    }
    class IFactoryObject {
        <<interface>>
        +ReleaseInFactory()
    }
    class FactoryBase~TObject~ {
        <<abstract>>
        #RecycleFactory Pool
        #Borrow()
        #ReleaseObject()
        #RollbackCreate()
    }
    IRecycle <|-- IFactoryObject
    IFactoryObject <|.. Entity
    IFactoryObject <|.. ViewObject
    ViewObject <|-- PrefabView
    EntitySession --> EntityFactory
    EntitySession --> EntityView : 按实体 ID 管理
    EntitySession --> ViewFactory
    EntityView --> ViewFactory : 创建与替换
    FactoryBase <|-- EntityFactory : Entity
    FactoryBase <|-- ViewFactory : ViewObject
    FactoryBase --> RecycleFactory : 注入的托管池
    FactoryBase ..> IFactoryObject : 类型约束
    EntityFactory --> Entity : 活动索引
    ViewFactory --> ViewObject : 活动记录
    ViewFactory --> IViewResource : 登记与结束
    PrefabView --> PrefabResourceUsage : 当前请求
    IViewResource <|.. PrefabResourceUsage
    IRecycle <|.. PrefabResourceUsage
    IRecycle <|.. PrefabRecord
    PrefabResourceUsage --> ResourceManager : 借还实例
    FactoryBase ..> ExceptionService : 次级错误
    RecycleFactory ..> ExceptionService : 帧末错误
```

- [EntitySession](../../Assets/Game/Runtime/Features/Entities/EntitySession.cs) 为每个会话创建两个工厂并传入同一份托管池。EntityFactory 先校验 ID，初始化成功后才登记。ViewFactory 先登记活动记录和空凭证列表，再 Begin，以便创建时登记凭证。
- 实体可以独立存在。`RequestView` 首次创建，`ReplaceView` 成功绑定后才切换，失败保留旧表现；`ReleaseView` 不退役实体。可选地址解析器按实体类型选择保底地址，不传时使用原地址。
- `EntityView` 是会话内的托管协调对象，维护 current 和 pending；Prefab 根节点绑定的是 `ViewComponent`，不持有逻辑实体。原 EntityView 组件的脚本 GUID 随组件迁移到 ViewComponent。

## 状态与时点

[IRecycle](../../Assets/LGameFramework/Runtime/Core/IRecycle.cs) 的 `IsInUse` 只有 getter。各实现只有一份自动属性，setter 私有；通过显式实现非公开的 `IRecycle.SetInUse` 接受 [RecycleFactory](../../Assets/LGameFramework/Runtime/Core/RecycleFactory.cs) 的状态切换。调用方不能直接赋值，也不能通过公开接口调用写入方法。

| 时点 | IsInUse | 能否从池中再次取得该对象 |
| --- | --- | --- |
| 直接构造，未借出 | false | 否，未入池 |
| Create 借出或复借 | true | 否 |
| ReleaseInFactory 执行中 | true | 否，结束业务不等于已提交 |
| Recycle 校验通过并提交 | false | 否，进入待回收队列 |
| OnRecycle 成功后进入对应类型的空闲池 | false | 是 |
| OnRecycle 失败 | false | 否，报告错误并丢弃 |

`IsEnded` 表示实体或 View 的业务生命周期是否已结束。若自身 OnRelease 抛错，IsEnded 已为 true，但没有提交 Recycle，IsInUse 不会伪造一次归还；对象不再使用。未借出或已提交的对象再次 Recycle 会抛错。

## 释放链

```mermaid
sequenceDiagram
    participant S as EntitySession
    participant F as EntityFactory
    participant E as Entity
    participant C as EntityView
    participant V as ViewFactory
    participant O as ViewObject
    participant P as RecycleFactory
    S->>F: Retire(entity, EndMainView)
    F->>F: 保存原 ID，先摘索引
    F->>E: ReleaseInFactory()
    E->>E: IsEnded = true，OnRelease，finally 清 ID 和位置
    F->>S: EndMainView(原 ID)，自身清理失败也继续
    opt 有表现记录
        S->>C: 移除记录后 Close()
        loop 先 pending 后 current，跳过空项
            C->>V: Release(view)
            V->>V: 摘记录，保留凭证列表
            V->>O: ReleaseInFactory()
            O->>O: IsEnded = true，OnRelease，finally 清 Owner
            V->>V: 逆序移除并逐个 Release 凭证
            opt View 自身清理成功
                V->>P: Recycle(view)
            end
        end
    end
    opt Entity 自身清理成功
        F->>P: Recycle(entity)
    end
    Note over S,F: 处理完后重抛首错，次级错误只报告
    Note over P: 帧末处理本轮队列
    P->>P: 逐个 OnRecycle，成功后按具体类型入池
```

[FactoryBase](../../Assets/LGameFramework/Runtime/Core/FactoryBase.cs) 只调用显式接口 ReleaseInFactory。Entity 的 OnRelease 为抽象方法，ViewObject 的 OnRelease 为虚方法；基类在 finally 清理自己的字段，不要求子类记住调用 base。自身清理成功与否独立决定能否提交。关联清理失败不连带丢弃本对象。

[PrefabView](../../Assets/Game/Runtime/Features/Views/PrefabView.cs) 通过原 ViewFactory 的内部 BorrowResource 和 RecycleResource 借还凭证，不向业务开放通用池。凭证取消请求并归还已交付实例，成功且加载入口和回调全部退出后才提交回收。工厂关闭后拒绝新借出，仍允许已借凭证归还原池。托管的 PrefabRecord 和凭证参与 IRecycle 回收，不是 IFactoryObject；Prefab 实例及其 Mono 组件由 ResourceManager 管理。

## 错误边界

- 同步工厂尝试完成所有清理后保留堆栈重抛首错；创建失败保留原异常，回滚错误只报告。会话关闭时按实体捕获并报告，不中断后续退出。
- 表现失败不退役实体。异步通知或替换成功后的旧表现清理错误由 ReleaseAndReport 报告，不撤销新绑定。
- AppMain 最先启动 ExceptionService，最后关闭，默认写入 Unity 日志。帧末由 UnityAppEntry.LateUpdate 驱动 ProcessPendingRecycles；回收期间新提交的对象留到下一轮。服务关闭也会处理本轮队列并清空库存。
