# Project3D 实体与表现工厂

源码基线：`b3accbd`；以下 Mermaid 类图的表现入口已按 2026-12-14 工作区修订，旧导出图片仅作历史参考。业务结束、归还借用权、允许复用是三个时点。**实体和 View 自身清理失败都进入隔离队列；凭证清理失败不连带丢弃已清理成功的 View。**

当前以本页 Mermaid 为准，旧 SVG/PNG 保留为历史快照。

## 实体类图

```mermaid
classDiagram
    class FactoryObject
    class Entity {
        +long EntityId
        +Vector3 Position
    }
    class EntityView {
        -long entityId
        -PrefabView current
        -PrefabView standby
    }
    class ViewObject
    class PrefabView
    class ViewSocketMap

    FactoryObject <|-- Entity
    FactoryObject <|-- EntityView
    FactoryObject <|-- ViewObject
    ViewObject <|-- PrefabView

    Entity "1" -- "0..1" EntityView : 以同一个 EntityId 关联
    EntityView --> "0..1" PrefabView : current 已绑定
    EntityView --> "0..1" PrefabView : standby 在途或隐藏
    EntityView --> "0..1" EntityPresentation : 同步通知挂接
```

Entity 和 EntityView 不直接互相引用。由实体工厂的两张私有表关联，同一活动 ID 最多一个已登记的表现；备用主模型在加载中或已就绪但隐藏。换地址复用备用 PrefabView，只重载其资源凭证。

## 工厂类图

```mermaid
classDiagram
    class EntitySession {
        +RequestView(entityId)
        +ReleaseView(entityId)
        +TryRelease(entityId)
    }
    class EntityFactory {
        -entitiesById
        -viewsById
    }
    class ViewFactory
    class FactoryBase
    class RecycleFactory
    class Entity
    class EntityView
    class PrefabView

    EntitySession *-- "1" EntityFactory : 每会话持有
    EntitySession *-- "1" ViewFactory : 每会话持有
    FactoryBase <|-- EntityFactory
    FactoryBase <|-- ViewFactory
    FactoryBase --> "1" RecycleFactory : 两个工厂共用同一个池
    EntityFactory --> "0..*" Entity : entitiesById 登记、归还
    EntityFactory --> "0..*" EntityView : viewsById 按需登记、归还
    EntityView ..> ViewFactory : 请求借出和归还模型
    ViewFactory ..> PrefabView : 创建和归还
```

`EntityFactory` 继承 `FactoryBase<FactoryObject>`；`ViewFactory` 继承 `FactoryBase<ViewObject>`。只有 ViewFactory 实现无参工厂接口，实体创建必须有业务 ID 和位置。Prefab 实例归 ResourceManager 管理，不直接进入托管回收池。

## 生命周期流程图

```mermaid
%%{init: {"theme":"base","themeVariables":{"background":"#ffffff","primaryColor":"#eff6ff","primaryBorderColor":"#377ac2","primaryTextColor":"#16324f","lineColor":"#377ac2","edgeLabelBackground":"#ffffff","clusterBkg":"#ffffff","clusterBorder":"#b6d1ed","fontFamily":"Arial, PingFang SC, Microsoft YaHei, sans-serif","fontSize":"16px"},"flowchart":{"curve":"stepAfter","nodeSpacing":24,"rankSpacing":38}}}%%
flowchart TB
    subgraph CreateGroup["01　创建与登记"]
        EC["EntityFactory.Create：校验非零、未占用 ID"] --> EB["Borrow：IsInUse = true，IsEnded = false"]
        EB --> EI["Initialize → OnCreate → 登记 entitiesById"]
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
        Find -->|是| Detach["核对实体引用，摘下 entitiesById 和 viewsById 的旧记录"]
        Detach --> EEnd["ReleaseObject：IsEnded = true<br/>OnRelease 后 finally 清 ID、位置"]
        ERB -->|未登记，不查旧表现| EEnd
        EEnd -->|自身成功| SubmitE["Submit：正常队列，IsInUse = false"]
        EEnd -->|自身抛错| QE["Quarantine：隔离实体，IsInUse = false"]
        SubmitE --> Old{"本次退役有摘下的旧表现？"}
        QE --> Old
        Old -->|无| Finish["保留首错，次级异常只报告"]
        Old -->|有| EClose["按旧 EntityView 引用释放：先关闭表现挂接，再归还 standby 与 current"]
        EOK -->|ReleaseView 仅从 viewsById 摘下表现| EClose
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
        Tick["RecycleFrameDriver.LateUpdate<br/>记录本轮正常项数量"] --> Next{"本批还有正常项？"}
        Next -->|有| Callback["IRecycle.OnRecycle"]
        Callback -->|成功| Put["按实际类型入空闲池，允许复借"]
        Callback -->|失败| Drop["上报并丢弃"]
        Put --> Next
        Drop --> Next
        Next -->|无| Clear["清空隔离记录；新提交的正常项留到下一轮"]
    end
    Finish -.->|由帧驱动另行推进| Tick
```

- **提交失败不同于对象清理失败。** 普通提交抛错不进隔离队列。实体提交失败仍关闭旧表现；View 凭证失败不阻止已清理成功的 View 提交。
- **回滚不按 ID 查旧表现。** 尚未登记的实体只回滚本次借用；若会话在创建中关闭，会话复核后释放已登记实体。
- **关停时**停用帧驱动，处理当前批次，再清除两条队列和空闲库存。

## 装备、跟随特效与换模流程

Project3D 目前只有一个运行上下文。应用持有一个 `SessionManager`，旗下 Player、AOI、场景内容会话共享同一个 `FxPlayer`；多个 Unity Scene 不创建多个播放器，不为此引入 World 类。以下是本轮实现边界，不代表技能或装备数据已接入。

```mermaid
flowchart TD
    Skill["玩法请求播放 FX"] --> Play["共享 FxPlayer 创建并登记 FX"]
    Play --> Mode{"是否持续跟随实体？"}
    Mode -->|否| World["世界坐标 FX：无跟随宿主"]
    Mode -->|是| Follow["记录当前表现寿命和稳定槽点 ID"]
    World --> End["到时、显式停止或随世界关闭"]
    End --> ReleaseFx["FxPlayer 归还实例"]
    Desired["备用主模型绑定完成且仍是目标"] --> Before["EntityView 同步交付新模型根"]
    Before --> Mount["EntityPresentation 迁自己的武器<br/>FxPlayer 只迁匹配该表现寿命的跟随 FX"]
    Mount --> Socket{"找到槽点？"}
    Socket -->|是| Point["绑定对应挂点"]
    Socket -->|否| Fallback["挂新模型根并记录告警"]
    Point --> Swap["隐藏旧模型，显示新模型，保留双槽"]
    Fallback --> Swap
    Exit["退出视野或实体退役"] --> Unmount["装备归还武器，FxPlayer 只清理该表现的跟随 FX"]
    Unmount --> ReturnModel["EntityView 归还两槽模型"]
    Caster["施法者退役但不是跟随宿主"] --> Keep["已落地或飞出的 FX 按自身寿命结束"]
```

## 装备与特效类图

```mermaid
classDiagram
    class SessionManager
    class EntityView {
        -PrefabView current
        -PrefabView standby
    }
    class EntityPresentation {
        +SetWeapon(preparedWeapon, socketId)
        +Rebind(newRoot)
        +Close()
    }
    class ViewSocketMap {
        +Find(socketId)
    }
    class FxPlayer {
        +PlayAt()
        +PlayFollowing()
        +Stop(instance)
    }
    class FxInstance {
        followTarget 可空
        socketId 可空
    }
    class PrefabView

    SessionManager *-- "1" FxPlayer : 共享播放器
    EntityView --> "0..1" PrefabView : current
    EntityView --> "0..1" PrefabView : standby
    EntityView --> "0..1" EntityPresentation : 同步切换和清理
    EntityPresentation ..> ViewSocketMap : 按稳定槽点查找
    EntityPresentation --> "0..1" PrefabView : 独占借还武器
    EntityPresentation ..> FxPlayer : 按本次表现重绑或停止
    FxPlayer *-- "0..*" FxInstance : 唯一 FX 实例表
```

最短调用链：`session.RequestView(id)` → `session.TryGetPresentation(id, out presentation)` → 装备交接已准备武器，跟随 FX 由 `Sessions.Fx.PlayFollowing` 播放。换模接入时 `EntityView` 在切换内同步交付新根，不通过全局事件；同 ID 重新显形得到新的表现对象，旧 FX 不迁到新生命。世界 FX 不登记跟随，由调用方持句柄停止（例如所属场景内容退出）或按配置时长结束。本轮不增加事件总线、场景索引和技能调度。

挂点参考：Stars 在美术模型上读取已有骨骼子节点，写成槽名→Transform，再导出整个模型 Prefab（`ExplorerWindow.cs:872–916、1336–1392`）；活体视图运行时按 key 取点（`ViewAOI.cs:1901–1918`）。本项目沿用 `ViewSocketMap` 手工映射，保留缺点挂根与告警；暂不引入导出器、自动生成槽点或额外序列化包。
