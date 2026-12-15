# FxPlayer 设计评审草案

## Project3D：职责与播放流程

```mermaid
flowchart TD
    A["场景或技能请求播放"] --> P["SessionManager 共享一个 FxPlayer"]
    P --> H["返回本次播放句柄"]
    H --> O["场景调用方保留需要随场景结束的句柄"]
    O -->|退场| S["取消待加载请求或停止并归还实例"]
    P --> Q{"是否持续跟随实体？"}
    Q -->|否| W["世界 FX：按世界坐标播放，不随施法者退场"]
    Q -->|是| F["跟随 FX：绑定本次 EntityPresentation"]
    F --> N["外层挂点承接独立跟随；FX 根保留 Prefab 局部姿态"]
    N -->|可显示| T["挂上并显示后开始计算播放时长"]
    W -->|自然结束或显式停止| S
    T -->|自然结束或显式停止| S
    V["EntityView：current / standby"] -->|新模型就绪| E["EntityPresentation 同步迁武器；FxPlayer 同步迁跟随 FX"]
    E --> B{"依赖槽点的挂件：新模型有对应槽点？"}
    B -->|有| K["直接挂载迁挂；主动更新换引用；保持续播"]
    B -->|没有| R["按宿主根回退并告警，保持续播"]
    K --> X["切换显隐；保留旧模型以支持 A → B → A"]
    R --> X
    E -->|宿主出视野或退役| C["先归还武器，停止本次表现的跟随 FX，再归还主模型"]
```

### Project3D：当前确认的节点树（设计，未实现）

```text
角色平移根（一次显形期间保持稳定，只平移，不随模型转向或缩放）
├─ 当前模型 PrefabView（应用模型朝向）
│  └─ 真实槽点（只读）
│     └─ 外层挂点：位置和朝向都跟
│        └─ FX Prefab 根（保留美术 local TRS）
├─ 备用模型 PrefabView（隐藏，供切回复用）
└─ 外层挂点：只跟位置
   └─ FX Prefab 根（保留美术 local TRS）

世界 FX 根（角色树之外）
├─ 外层挂点：只跟朝向
│  └─ FX Prefab 根（保留美术 local TRS）
└─ 外层挂点：位置和朝向都不跟
   └─ FX Prefab 根（保留美术 local TRS）
```

- 每次播放按四种模式择一，只用一个外层挂点。外层承接挂载姿态和偏移；不修改真实槽点，不归零 FX Prefab 根的局部位置、旋转和缩放。
- 只跟位置：初始取配置槽点的位置，之后只随角色根平移，不追动画槽点，也不继承槽点朝向。只跟朝向：保持生成时的世界锚点，只更新所选来源的朝向；不做针对该开关组合的 lint 或运行时告警。
- 例：玩家在 A 点布置炮台，走到 B 点后，预警扇形仍留在 A，只随玩家瞄准方向转；这是一个朝向来源示例，不代表所有 FX 都跟角色整体朝向。
- 换模保持角色平移根不变；直接挂真实槽点的外层挂点才迁挂，主动更新的实例只换槽点引用，均保持续播；只跟位置或固定世界锚点的挂点不跳到新槽点。明确指定槽点却找不到时仍按 FX-002 回退到宿主根并告警；未指定槽点正常走根，不告警。

### Project3D：挂点更新的两条路径（已确认，未实现）

```text
模型就绪／换模 → 按绑定数据和槽位 ID 解析并缓存真实 Transform
├─ 普通挂载 → 按节点树继承，不逐帧查找或主动同步
└─ 需独立更新 → 动画写入姿态后，只更新列表里的活动 FX
       ├─ 位置源：按配置读缓存里的槽点／角色根，或使用固定世界点
       └─ 朝向源：按配置取槽点朝向，或用目标位置计算瞄准
                → 写一次外层挂点世界姿态；FX 根保留美术 local TRS
```

- 普通武器和位置／朝向都跟真实槽点的普通 FX 继续走父子层级。FX-003 仅跟位置仍采样一次槽点、随后跟角色根平移；不会因为新路径而变成实时追骨骼。
- 只有需主动解耦的实例进入 FxPlayer 更新列表，例如实时跟自身手部槽点的位置、同时瞄准另一个实体的手。读取目标手部位置，不复制其旋转；外层挂点挂在稳定角色根或世界 FX 根上，按各自位置和朝向源更新，不写真实槽点或 Prefab 根。纯朝向模式照样合法，可以固定世界位置。
- 换模时，直接挂模型槽点的附件按槽位 ID 迁挂；主动更新实例改绑缓存引用，不需要迁其外层父节点。缺槽按 FX-002 回退及告警。停止／归还时从主动更新列表移除，不再读取旧模型。
- 首版不全场扫骨骼，不每帧按名查槽，不默认建全场采样表。目标设备用同一拥挤战斗场景记录活跃主动更新实例数、唯一槽点数和采样／写入耗时；实测需要时再共享同帧的槽点采样。该方案未做 Unity 性能实测。
- 朝向配置互斥规则单列在 [配置 Lint TODO](fx-config-lint-todo.md)。

## Project3D：建议类图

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

## Stars：原版播放架构

```mermaid
flowchart TD
    A["技能 / 表现事件"] --> V["ViewAOI.BasePlayEfx"]
    V --> M["选择骨骼、角色根或复制挂点"]
    M --> G{"LocalFxManager 限额放行？"}
    G -->|否| N["不播放，归还临时挂点"]
    G -->|是| R["同一个 FxGeParam"]
    R --> D["gameEffctDic：按 key 停播、显隐、缩放"]
    R --> L["fxGeParamRecords：优先级与淘汰"]
    R --> P["异步获取并播放 GameEffect"]
    D -->|按 key 停播| C["ViewAOI.CloseFx"]
    L -->|超限 Close 回调| C
    P -->|播放结束| C
    C --> O["摘除两处登记，Reset 归池"]
    A --> E["LocalFxManager.AddEnvEffectAsync"]
    E --> W["独立环境 GameEffect 挂 FxSceneRoot，按场景规则清理"]
    Q["角色换模：隐藏旧节点，按 tag 复用"] -.-> U["所查路径未见已有骨骼 FX 迁挂"]
    F["NPCEntityBase.fxList"] --> Z["FxUnit 子实体，独立逐帧更新"]
```

## Stars：原版类图

```mermaid
classDiagram
    class ViewAOI {
        gameEffctDic
        gamePointDic
        BasePlayEfx()
        CloseFx()
    }
    class LocalFxManager {
        fxGeParamRecords
        FxSceneRoot
        AddEnvEffectAsync()
        ReturnEffect()
    }
    class FxGeParam {
        ge
        OnClose
        Close()
        Reset()
    }
    class GameEffect
    class ModelOffLineData
    class NPCEntityBase
    class EntityRemoteStatic
    ViewAOI --> "0..*" FxGeParam : 按 key 登记
    LocalFxManager --> "0..*" FxGeParam : 引用同一记录
    FxGeParam --> "0..1" GameEffect : 交付后持有
    FxGeParam ..> ViewAOI : Close 回调
    FxGeParam ..> LocalFxManager : Reset 归池
    LocalFxManager ..> GameEffect : 独立环境播放与资源复用
    ViewAOI ..> ModelOffLineData : 查骨骼挂点
    NPCEntityBase --> "0..*" EntityRemoteStatic : FxUnit 独立更新链
```

## 状态和方案取舍

状态：**待评审，未确认实施**。图中的接口名称表达职责，不是已定接口。后续在同一份文档迭代；完整旧方案需要保留时按项目既有版本归档方式保存。相关现有文档：[实体工厂架构与流程](factory-diagrams/factory-diagrams.md)。

| 对比 | Stars 原版 | Project3D 建议 |
| --- | --- | --- |
| 所有权 | 同一 FX 实例在角色字典与全局限额表双登记；超限经角色回调再归池。 | 一个共享播放器、唯一播放记录；调用方只保留停止句柄。 |
| 跟随与宿主 | 直接骨骼、只跟位移不跟转向及复制挂点都可由角色侧登记；环境 FX 另走专用入口。 | 跟随匹配本次表现对象，不按裸实体 ID；世界 FX 不随施法者退场。 |
| 场景退场 | 已有环境根与按场景等条件的清理规则。 | 调用方在退场时停自己拥有的世界 FX，包括仍在加载的请求；不新建全局场景索引。 |
| 换模与计时 | 按 tag 缓存换模，已查路径未见已有骨骼 FX 迁挂。 | 双槽同步迁挂；续播不重置、可见后起算是拟议约束，不是已验证功能。 |
| 播放能力 | 已有优先级、角色显隐/缩放、延时、跳播、循环、倍速。 | 先按技能需求引入；不先增加 World 层、每实体播放表或额外跟随索引。 |

### 实现前要明确的三项风险

1. **场景归属**：目前资源借出会使用交付时的 active Unity Scene。旧场景请求晚交付可能串场。场景退场取消待加载以及跨场景保留应有显式语义。
2. **续播**：向隐藏模型迁挂可能引发 `OnDisable/OnEnable`；只复用同一对象不等于播放连续。方案确认后用真实 Prefab 验证。
3. **起算**：现在跟随 FX 可能在宿主可见前开始倒计时。播放时长应与技能可容忍的等待时间分开，不接受迟到的技能单独丢弃。

### 源码依据

- Project3D：`Assets/Game/Runtime/Features/Views/FxPlayer.cs:34–60,92–170`，`Assets/Game/Runtime/Features/Entities/EntityPresentation.cs:57–116`，`Assets/Game/Runtime/Features/Entities/EntityView.cs:75–200`，`Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs:33–65,95–134,169–186`，`Assets/LGameFramework/AddressableResources-Source/Runtime/ResourceManager.Operations.cs:582–594`。
- Stars 基线：`766727b6`。 `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs:731–845,1901–2040,2125–2216`，`Assets/Scripts/StarGame/Service/LocalFxManager/LocalFxManager.cs:307–351,992–1000,1049–1159`，`Assets/Scripts/StarGame/Game/Skill/Base/FxParam.cs:683–738`，`Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/NPCEntityBase.cs:662–670`。

本轮只做源码阅读、设计与文档整理，未改实现，未运行 Unity 或测试。


## Stars 所有权细化

基线：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。范围是角色 `ViewAOI` 显示 FX 和独立世界点位 `AddEnvEffectAsync`；不把其他 View 分支混为同一实现。

### 1. 架构图：索引、关闭与实例缓存

```mermaid
flowchart LR
    subgraph Role["角色层：按 key 关闭"]
        Entry["角色播放事件 → ViewAOI"]
        Dict["gameEffctDic：key → 记录"]
        Points["gamePointDic：key → 复制挂点"]
        Close["CloseFx / CloseAllFx<br/>摘登记、重置、还挂点"]
    end
    subgraph Global["全局层：容量与淘汰"]
        Budget["fxGeParamRecords：优先级链表"]
        Param["同一个 FxGeParam"]
        World["AddEnvEffectAsync<br/>无需角色登记"]
    end
    subgraph Pool["资源层：缓存、回收和销毁"]
        Cache["FxResouceCaches：path → FxResourceInfo 列表"]
        G["实例 GameEffect<br/>角色 FX 挂指定点；独立 FX 挂 FxSceneRoot"]
        Return["ReturnEffect：停用并移到 Fx 池根<br/>不进 NodePool 栈"]
        Nodes["NodePool 的 FxRoot 栈<br/>只借还复制挂点"]
    end
    Entry -->|创建并登记| Dict
    Dict --> Param
    Budget --> Param
    Budget -->|超限调用 Close| Param
    Param -->|回调里带 key| Close
    Param -->|交付后引用| G
    Entry --> Points
    Close -->|Reset| Return
    Close -->|复制挂点| Nodes
    Return --> G
    World -->|借用并播放| Cache
    Cache -->|持有并可销毁| G
```

### 2. 类图：实际引用与回调方向

```mermaid
classDiagram
    class ViewAOI {
        gameEffctDic
        gamePointDic
        CloseFx(key)
        CloseAllFx()
    }
    class LocalFxManager {
        fxGeParamRecords
        FxResouceCaches
        FxSceneRoot
        AddFxGeRecord(param)
        ReturnEffect(ge)
    }
    class FxGeParam {
        ge
        RootTransform
        IsClosed
        OnClose
        Reset()
        SetGameEffect(ge)
    }
    class FxResourceInfo {
        ge
        createTime
        CheckFxCanReUse(tag)
        Release()
    }
    class GameEffect {
        OnClose
        Playing
        playTime
        Update()
        OnReturnEffect()
    }
    class NodePool
    ViewAOI --> FxGeParam : 角色字典引用
    LocalFxManager --> FxGeParam : 全局链表引用同一个对象
    LocalFxManager *-- FxResourceInfo : 路径缓存
    FxResourceInfo --> GameEffect : 缓存持有；Release 销毁
    FxGeParam --> GameEffect : 本次播放的实例引用
    GameEffect ..> FxGeParam : OnClose 调记录的回调
    FxGeParam ..> ViewAOI : OnClose 按 key 回查关闭
    FxGeParam ..> LocalFxManager : Reset 交还实例
    ViewAOI ..> NodePool : 借还复制挂点
```

### 3. 生命周期：角色 FX 的几种收尾

```mermaid
sequenceDiagram
    participant E as 角色事件 / 宿主
    participant V as ViewAOI
    participant M as LocalFxManager
    participant P as FxGeParam
    participant G as GameEffect
    E->>V: PlayFx → SafePlayEffect，等待模型或立即执行
    V->>P: new，注册「CloseFx(key)」
    V->>M: CheckCanAdd
    alt 不放行
        V->>V: 归还该 key 的复制挂点
    else 放行
        V->>V: 字典写入 key → P
        V->>M: AddFxGeRecord(P)
        opt 已到限额
            M->>P: 调旧链表头的 Close
            P->>V: 回调旧 key，执行同一关闭链
        end
        V->>M: AddPlayerEffectAsync
        Note over M,G: 命中缓存可同步回调；未命中加载后实例化
        alt 正常交付后到期
            M->>V: cb(ge)
            V->>P: SetGameEffect(ge)，安装关闭回调
            M->>G: 初始化、挂接、播放
            G->>G: Update 超时 → Playing=false
            G->>P: OnClose
            P->>V: CloseFx(key)
        else 按 key 停 / 淘汰 / 角色退出
            Note over E,V: 淘汰由 P 回调；角色退出走 CloseAllFx 批量处理
            E->>V: Stop(key) 或 Reset
        else 回调失败
            M->>V: cb(null) → 按捕获的 key 关闭
        end
        V->>M: 摘全局登记
        V->>P: Reset：有 ge 则归还；清引用并置 IsClosed
        opt 已有实例
            P->>M: ReturnEffect(ge)
            M->>G: 先清 OnClose 再停用，移到 Fx 池根
        end
        V->>V: 摘角色登记并归还复制挂点
        opt 关闭时未交付，后续成功回调
            M->>V: cb(ge)
            V->>P: SetGameEffect 看到 IsClosed
            P->>G: OnReturnEffect
            P->>M: ReturnEffect（内部再调一次 OnReturnEffect）
            Note over M,G: 随后跳过初始化与播放
        end
    end
```

### 逐段核证

以下 A、M、G、P 是 Stars 下的相对源码路径：

- **A**：`Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs`
- **M**：`Assets/Scripts/StarGame/Service/LocalFxManager/LocalFxManager.cs`
- **G**：`Assets/Scripts/StarGame/Service/LocalFxManager/Base/GameEffect.cs`
- **P**：`Assets/Scripts/StarGame/Game/Skill/Base/FxParam.cs`

1. **入口、key 和交付。** 以主角技能为例，`Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/HeroEntityBase.cs:1077–1104` 发播放/停止事件，外层 key 传空；`Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/ViewVitalAnim.cs:101–102,405–411` 订阅并转发。技能段给 `FxParam` 写入运行 ID 与段 ID（`Assets/Scripts/StarGame/Game/Skill/StageHandle.cs:348,358`）；P:143–146,297–306,398–401 把配置序号、效果名与附加 key 组合。A:1897–1899 再拼外层 key，A:1956–1963 创建记录并注册关闭回调。A:2050–2069 先复制参数；A:1237–1267 有模型立即执行，否则排队。A:2020–2043 两次传入同一个记录引用；A:1989–1999 交付后记录持有实例。临时挂点由 A:1901–1951,2104–2122 借用和登记，真实骨骼挂点不入临时池。M:87–106,134–201,395–417,438–460 证实命中可同步交付，未命中加载后实例化；默认资源释放类型是 MapSceneAndServerID，主角及其召唤物走 Force（A:2002–2016），缓存命中只更新复用时间，不重写释放类型（`Assets/Scripts/ClientSceneManager/Resource/FxResourceInfo.cs:22–49`）。
2. **角色 FX 的自然结束。** G:125–145 用 `deltaTime` 累加，超过目标时长才置 `Playing=false`；不是查询粒子完成事件。G:188–242,282–292：主粒子存在时，`playTime=0` 用主系统 duration + delay，非零用传入时长 + delay，`-1` 跳过计时；无主粒子且非 `-1` 不写该时长字段，不能套同一规则。G:92–110 停用后调用 `OnClose`，P:714–718 转给记录回调，A:1957–1962 回到角色 key。
3. **各关闭入口与归池。** A:2176–2195 按 key 停；M:1047–1109,1118–1159 满额通过准入后调旧链表头 `Close`（P:732–739）；A:1127–1167,1275–1290 的 Reset/Release 与切模块清理走 `CloseAllFx`。单条先摘全局链表、再 `Reset`、再删角色字典、最后归还复制挂点（A:2125–2149，M:1194–1198）；批量逐条摘全局并 Reset、归还挂点，最后清两字典（A:2152–2173）。P:683–698、M:841–847、G:427–435 表明实例归还时先清回调再停用，阻断正常回收再次触发旧关闭链。实例移动到池根但不入 NodePool 栈；复制挂点才入栈（`Assets/Scripts/StarGame/Utlis/GameObjectPool.cs:83–96,125–145`）。
4. **迟到、重复与重入边界。** 关闭在途记录不取消资源加载。成功迟到走 P:700–712：看到 `IsClosed` 后回收，不挂接播放；这里显式 `OnReturnEffect` 一次，M:841–844 内又执行一次，但只调一次 `ReturnEffect`。失败迟到不查旧记录身份便 `CloseFx(key)`（A:1989–1999）；若同 key 已被新播放登记，按源码可误关新播放。A:2020 的字典赋值可覆盖同 key，没在此前关闭旧记录；若旧记录随后回调，仍按 key 回查。字典覆盖语义见 `Assets/Scripts/StarFramework/Extension/DictionaryExtension.cs:5–15`。此外，A:2125–2149 和 P:683–698 都是先去归还、后摘角色引用/置关闭标志；因此清回调能防正常递归，不能证明任意外部 Unity 回调重入安全。模型尚未好时按 key 停也不移除 `SafePlayEffect` 的排队闭包；完整 Reset 会清队列（A:1158,1237–1267,2050–2069,2176–2180）。以上是可达路径或静态风险，不是 Unity 复现报告。
5. **独立环境 FX。** `Assets/Scripts/StarGame/Game/Skill/EffectUtils.cs:1679–1722` 的技能点位例子使用 `ActorFx` 资源 tag，但通过 `AddEnvEffectAsync` 挂 `FxSceneRoot`，不写角色字典或全局限额链表，也不给调用方播放句柄（M:307–351,735–756）。该入口不装关闭回调；定时到期由 G:92–110,125–145 停用并留在原父节点，缓存凭 `!Playing` 和相同 tag 复用（`Assets/Scripts/ClientSceneManager/Resource/FxResourceInfo.cs:41–50`），不等同于 `ReturnEffect`。M:70–78,917–954,992–1003 的场景通知会物理清理缓存：`ResourceInfo.EqualScene` 实际固定返回 true，第一轮选非 Force，随后按路径压到一条且不检查播放状态或 Force；地图/切线通知直接 return。见 `Assets/Scripts/ClientSceneManager/Resource/ResourceInfo.cs:50–59,73–105` 与 `Assets/Scripts/ClientSceneManager/Resource/FxResourceInfo.cs:53–67`、G:437–445。这不是按所属 Unity Scene 精准收尾；也未核实所有场景通知与角色 Reset 的执行顺序。
6. **FxUnit 不是第三个实例索引。** `Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/HeroEntityBase.cs:1117–1124` 创建的是 `EntityRemoteStatic(FxUnit)`，由 `Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/NPCEntityBase.cs:662–670` 逐帧更新，与本节角色显示 FX 分开。

**结论：** 两处登记的是同一个播放记录。角色 View 控制这条记录的逻辑关闭；全局限额能发起关闭但通过回调回到 View；`LocalFxManager` 负责实例归还，`FxResourceInfo` 缓存负责实例存续和销毁。父节点决定跟随关系，不等于资源或实例归属。以上仅静态核证，未改实现、未运行测试。


### FxGeParam 与 GameEffect：详细类图

```mermaid
classDiagram
    class MonoBehaviour
    class I_FxParam {
        <<interface>>
        +string Key
        +string EffectPath
        +HangPoint HangPoint
    }
    class FxParam
    class FxGeParam {
        +GameEffect ge
        +Transform RootTransform
        +bool IsUnderViewBone
        +E_FxScale EFxScale
        +Vector3 CfgScale
        +Vector3 CreateScale
        +Vector3 CurScale
        +Vector3 CurPos
        +string Path
        +bool IsClosed
        +E_Render_PRI FxRenderType
        +int FxRenderTypeValue
        -Action OnClose
        +SetPosition(Vector3 v3)
        +SetFxType(E_Render_PRI type)
        +UpdateFxScale(Vector3 fxBoxScale, bool isInit) FxGeParam
        +SetGameEffect(GameEffect gameEffect)
        +SetCloseAction(Action closeAction)
        +Close()
        +Reset()
    }
    class GameEffect {
        +LocalEffectTags M_localEffectTags
        +ParticleSystem mainPs
        +ParticleSystem[] particleSystems
        +bool Playing
        +bool IsFollowBuilderHide
        +bool LookAtCamera
        -bool visible
        -float playTime
        -float M_setPlayerTime
        -Action OnClose
        +Play(float startTime)
        +SetLoop(bool isLoop, int liftTime)
        +SetScale(Vector3 scaleXYZ)
        +SetSpeed(float speed)
        +SetCloseAction(Action closeAction)
        +ShowHideParticleRender(bool isShow)
        +OnReturnEffect()
        ~DestroyRelease()
        -Update()
    }
    class ViewAOI {
        gameEffctDic
        gamePointDic
        CloseFx(string fxKey)
    }
    class LocalFxManager {
        fxGeParamRecords
        FxResouceCaches
        ReturnEffect(GameEffect ge)
    }
    class FxResourceInfo {
        +GameEffect ge
        +CheckFxCanReUse(LocalEffectTags tag) bool
    }
    I_FxParam <|.. FxParam
    MonoBehaviour <|-- GameEffect
    ViewAOI ..> I_FxParam : 播放输入
    ViewAOI --> "0..*" FxGeParam : 创建并按 key 登记
    LocalFxManager --> "0..*" FxGeParam : 限额链表引用同一记录
    FxGeParam --> "0..1" GameEffect : 本次播放交付后的引用
    GameEffect ..> FxGeParam : OnClose 间接调记录回调
    FxGeParam ..> ViewAOI : OnClose 捕获角色 key
    FxGeParam ..> LocalFxManager : Reset 归还实例
    LocalFxManager *-- "0..*" FxResourceInfo : 路径缓存
    FxResourceInfo --> "0..1" GameEffect : 同一实例，可跨多次播放复用
```

- **输入、本次播放、可复用实例。** `FxParam/I_FxParam` 提供时间轴或业务的播放参数；`FxGeParam` 是这次角色播放的普通 C# 对象，角色和全局在实例未到时已登记，`ge` 当时为 null；`GameEffect` 则是 Prefab 实例上的 `MonoBehaviour`，操作实际粒子、播放时钟及显示，并由 `FxResourceInfo` 缓存引用。交付后两个对象引用的是**同一个** GameEffect，不是多实例。自然到期由组件触发回调，经记录回到角色按 key 清理；全局也能在实例没到时调用记录的 `Close()`。成功迟到时 `SetGameEffect` 发现 `IsClosed` 就归还，管理器随后跳过初始化和播放；这条路径没有取消原加载。
- **挂点、限额和缩放。** `ViewAOI` 选挂点并登记复制挂点，`LocalFxManager` 对实例做实际 `SetParent`。`FxGeParam.RootTransform` 是计算缩放用的参照，不保证等于实际挂点；`CurPos` 供准入相机判定，不是每帧跟随位置。记录上的 `E_Render_PRI` 是全局预算排序；组件上的 `LocalEffectTags` 是实例用途及缓存复用匹配，两者不是同一个分类。缩放两边都处理，但记录根据角色体型和挂接关系算比例，组件把比例应用到 Prefab 原始缩放。
- **为什么拆开（从代码推断）。** 一次角色播放需要在 GameObject 创建前就能被登记、淘汰和关闭，而可复用的组件在本次播放结束后仍留在缓存，甚至能服务不需要角色记录的独立环境 FX。不能直接拿现有 `GameEffect` 替掉记录而保持这些语义；能重新组织接口，但仍要有某种独立的待交付状态和播放身份。两层确实都有关闭状态、回调和缩放动作：`IsClosed` 表示记录是否已收尾，`Playing` 实际读 `activeSelf`，不是它的反义；关闭的两段回调也是真正的耦合，不只是命名不同。

源码（Stars `766727b6`）：

- `Assets/Scripts/StarGame/Game/Skill/Base/FxParam.cs:13–18,141–154,610–681,683–759,773–853`：输入类型、记录字段、生命周期、缩放算法。
- `Assets/Scripts/StarGame/Service/LocalFxManager/Base/GameEffect.cs:19–51,64–110,115–145,188–249,251–304,326–339,411–445,475–486`：组件类型、播放和归还；`Init` 签名为 `Init(LocalEffectTags, bool, Vector3, float = 0, float = 0, bool = true, bool = false)`。
- `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs:1901–1979,1989–1999,2019–2043,2104–2149`：选点、创建记录、交付、登记、关闭。
- `Assets/Scripts/StarGame/Service/LocalFxManager/LocalFxManager.cs:147–168,307–351,403–417,438–458,841–847,1085–1109,1128–1134`；`Assets/Scripts/ClientSceneManager/Resource/FxResourceInfo.cs:15–26,41–64`：管理器、复用与销毁。仅源码核对，未运行测试。


### Stars 角色 FX：谁跟谁

```mermaid
flowchart TD
    Call["调用侧决定宿主<br/>角色技能 → 接收播放事件的角色<br/>TargetPlayEffect(id) → 指定目标"]
    Call --> View["宿主 ViewAOI：在当前模型上按 HangPoint 查表"]
    View --> Found{"找到挂点？"}
    Found -->|否| Root["直接挂宿主 View 根<br/>不再判断两个跟随开关"]
    Found -->|是| Opt{"位置 / 旋转配置"}
    Opt -->|"开 / 开"| Bone["直接挂真实骨骼点<br/>继承宿主和骨骼的位移、朝向"]
    Opt -->|"开 / 关"| Move["复制挂点世界姿态 → m_ModelNoRotationRoot<br/>随宿主根移动，不随模型转向或骨骼动画"]
    Opt -->|"关 / 关"| World["复制挂点世界姿态 → FxSceneRoot<br/>不随角色的位移或转向；角色仍登记"]
    Opt -->|"关 / 开"| Fallback["告警，仍挂真实骨骼点<br/>实际同时随位移和旋转"]
    Root --> Attach["GameEffect 挂到选定点<br/>写入局部位置偏移与局部朝向"]
    Bone --> Attach
    Move --> Attach
    World --> Attach
    Fallback --> Attach
    Attach --> Render["另算：体型缩放、宿主显隐、每帧面向相机<br/>这些不改变宿主或挂点"]
```

基线：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。以下 A = `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/ViewAOI.cs`，P = `Assets/Scripts/StarGame/Game/Skill/Base/FxParam.cs`，M = `Assets/Scripts/StarGame/Service/LocalFxManager/LocalFxManager.cs`，G = `Assets/Scripts/StarGame/Service/LocalFxManager/Base/GameEffect.cs`。

#### Stars 参考：角色模型、旋转与不旋转节点树

```text
角色 View 根（ViewAOI.transform；角色位移写这里）
├─ ModelOffset（字段 m_ModelOffset；模型转向写这里）
│  └─ 模型 Prefab 实例
│     └─ 真实槽点
│        └─ FX（位置和旋转都跟随时）
└─ m_ModelNoRotationRoot（运行时创建，与 ModelOffset 同级）
   └─ 复制槽点（只采样一次真实槽点的世界位置和旋转）
      └─ FX（仅跟随位置时）

LocalFxManager.FxSceneRoot（角色 View 树之外）
└─ 复制槽点
   └─ FX（找到真实槽点、但位置与旋转均不跟随时）
```

角色 View 根的位移传给两支；模型朝向只写 `ModelOffset.localEulerAngles`。复制槽点保留采样时的初始姿态，但不实时追踪骨骼动画，也不继承之后写给 `ModelOffset` 的转向。实际挂点缺失时，Stars 走角色 View 根回退，不走上述复制分支。

源码基线：`BoyLei/Stars@766727b6a6fa3bf7d4b0fd86695895fe16dc7963`。相对于 `Assets/Scripts/StarGame/Game/Entity/View/VitalEnity/Base/`，`ViewAOI.cs:472–482,628–638` 取 `ModelOffset` 并创建同级不旋转根；`ViewModel.cs:94,113` 挂模型 Prefab；`ViewAOI.cs:1323–1329,2462–2468` 分别写根位置和模型朝向；`ViewAOI.cs:1901–1945,2104–2122` 选真实槽点并决定复制点的父级。**以上仅作 Stars 参考，不是 Project3D 已确认的节点树或位置跟随实现。**

| 规则 | 代码实际行为 |
|---|---|
| 配置与默认 | `SpecEffect` 的默认挂点是 Root，位置、旋转、面向相机、面向施法者和随宿主隐藏的配置字段未设初值时为 false；配置默认缩放枚举是 Origin。导出直接赋 `FXJson.config`，运行时复制这些值；位置偏移除以 100、朝向偏移原值传入。无配置的逻辑入口不等于导出配置默认：`FxParam.Reset` 用 NoFollow 缩放，实例字段 `isFollowOwnerHide` 初始 true，Reset 不重置它，`InitWithLogic` 也不写它。见 `Assets/DevTools/SkillEditor/Scripts/Define/SpecEffect.cs:24–99`、同目录 `SkillEditorDefine.cs:107–113`、`Assets/DevTools/SkillEditor/Scripts/SkillEditorUtils.cs:318`；P:215–218,267–286,296–353,383–392。 |
| 宿主 ≠ 施法者 | `TargetPlayEffect(targetId)` 找到目标并调目标的 `PlaySpecialEffect`。目标仍用自己的 View/模型找挂点；`BuilderID` 不同可改用施法者 Avatar 的资源路径，或用于算初始朝向，不因此挂到施法者身上。见 `Assets/Scripts/StarGame/Game/Skill/EffectUtils.cs:1729–1737`、`Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/Base/AOIEntityObject.cs:1259–1275`、A:1884–1919。 |
| 位置和旋转 | 见流程四分支与根回退。模型挂点表按字符串精确找 Transform（`Assets/Scripts/StarGame/OfflineData/ModelOffLineData.cs:31–43`）。只随位置时，复制节点是宿主 View 根的子节点，模型转向写的是 `m_ModelOffset.localEulerAngles`，所以并非每帧重新从骨骼取位置。无挂点直接退回 View 根，源码没有这条分支的缺点告警。A:628–637,1329,1901–1954,2104–2122,2462–2466；M:438–440。 |
| 不跟随的初始姿态与归属 | 找到挂点且两个开关都关时，在发起加载前复制骨骼点的**世界位置和世界旋转**，保持世界姿态转挂到 `FxSceneRoot`；交付时 FX 的偏移和朝向再按选定点的**局部坐标**写入。A 中 `point.position + moveOffset` 是准入位置，不能当作实际世界坐标公式。虽然不随角色移动，仍在该 View 的播放记录和复制挂点表，角色清理会归还，而非独立世界 FX。A:1925–1933,1969–1979,2020–2043,2104–2173；M:1085–1096,438–440。 |
| 初始面向施法者 / 持续面向相机 | 前者发请求时取 `builderPos - 宿主Pos` 的 Y 朝向，和配置偏移相加，交付时写局部 Euler；没有每帧追施法者，也不保证任何有旋转的父节点下都精准指向世界施法者。相机是另一条：组件 Update 每帧 `transform.LookAt(Camera.main.transform)`，可覆写挂点派生朝向，不改变位置父子关系。A:1884–1896,1985–1986；`Assets/Scripts/StarGame/Game/Skill/Utils/SkillUtils.cs:602–608`；M:438–440；G:125–145。 |
| 缩放 | A 在模型缩放更新时扫描角色 FX，`FxGeParam` 计算比例，`GameEffect.SetScale` 再乘实例默认缩放。Follow：每次按配置比例×角色碰撞盒÷参照根 localScale；Origin：以 1 代替碰撞盒；NoFollow：创建时用碰撞盒，之后非骨骼分支用已存的 CurScale，骨骼分支用 CreateScale 做补偿。不把枚举名当作世界尺度绝对保证。A:847–862,1703–1709；P:747–759,773–847；G:296–319。 |
| 显隐、换模 | 配置 `IsFollowOwnerHide` 经 `FxParam.IsFollowBuilderHide` 同名不一致的接口传给组件，角色实际遍历**自己的**登记，只切粒子 Renderer.enabled，不是查询施法者，也不等价于停播。模型换模隐藏旧节点并切换新模型，已查链路没有迁挂已有实例；直接骨骼 FX 仍属于旧层级并随其失活，挂 View 根/不旋转根/场景根的实例不因旧模型隐藏而直接失活。A:731–845,2202–2218,2325–2332；P:217–218,318；G:475–492。 |
| 其他链路边界 | 独立 `AddEnvEffectAsync` 直接挂 `FxSceneRoot`，设置调用方给的世界坐标与旋转；技能点位调用先加世界偏移，传跟随开关为 false，环境入口本身也未使用这两个入参，不进角色登记。投射物在 M:420–427 的分支只证明换渲染层；不能据此套用角色跟随矩阵，未展开子弹表现各入口。FxUnit 是 `EntityRemoteStatic` 子实体逐帧链，不是角色显示 FX 挂点分支。见 `Assets/Scripts/StarGame/Game/Skill/EffectUtils.cs:1679–1722`；M:307–351,420–427；`Assets/Scripts/StarGame/Game/Entity/RemoteDynamic/HeroEntityBase.cs:1117–1124`、同目录 `NPCEntityBase.cs:662–670`。 |

以上为源码核对，未运行游戏与测试，也未改产品源码。

## 变更记录

- [2026-12-15 FX 设计变更日志](fx-player-change-log.md)
