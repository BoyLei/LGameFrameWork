# 会话分层设计与交接

> 状态：基础骨架已落地，`AppMain` 已接入 `SessionManager`；`SceneManager` 和 `AoiRouter` 尚未实现。本文是会话模块的持续交接入口，后续模型维护同一份文档，不按模型或轮次另建副本。最近更新：2026-12-12。
>
> 2026-12-12 类型调整：单实体表现集合 `EntityViewSet` → `EntityView`；`ViewInstance` 与 `PrefabResourceView` 合并为 `PrefabView`。

本文回答“实体、View 和服务器/场景生命周期如何划分”，具体源码契约仍以代码和 [实体模块交接](README.md) 为准。

## 1. 核心原则

**Session 的作用域跟“生命周期权威”走，不跟 Unity 场景走。**

| 实体来源 | 生命周期由谁决定 | 使用的 Session |
| --- | --- | --- |
| 主角 | 客户端登录/服务器玩家生命周期 | `PlayerSession` |
| 怪物、其他玩家、服务器 NPC | 服务器 AOI enter/leave | `AoiSession` |
| 客户端交互物、环境 NPC、场景道具 | 客户端场景/内容加载 | `SceneContentSession` |
| 子弹、技能特效 | 技能或服务器消息 | 跟随所属玩法/AOI 会话 |

因此：

- 服务器 AOI 实体不随 Unity 场景切换而退役；
- 同一张地图从普通区域进入秘境时，可能只切换 AOI/实例作用域，场景内容会话不变；
- 场景内容实体可以随场景卸载关闭，主角和 AOI 实体不能。

## 2. 类型与职责

源码入口：[Sessions](../../Assets/Game/Runtime/Features/Entities/Sessions/) 目录。

| 类型 | 作用域 | 生命周期 | 说明 |
| --- | --- | --- | --- |
| `EntitySession` | 一批实体 | 由持有者关闭 | 公共基类，提供 `Create`、`TryGet`、`RequestView`、`TryGetView`、`ReleaseView`、`TryRelease`、`Close`；内部持有本会话的 `EntityFactory` 和 `ViewFactory` |
| `PlayerSession` | 无 scope key | 登录到退出 | 常驻主角实体和主 View；不随场景或 AOI 作用域关闭 |
| `AoiSession` | `InstanceId` | 进入服务器实例到离开 | 服务器 AOI 下发的动态实体；AOI enter/leave 创建和退役 |
| `SceneContentSession` | `SceneKey` | 场景/区块内容加载到卸载 | 客户端创建的交互物、环境 NPC、场景道具 |
| `SessionManager` | 全局 | 应用启动到关闭 | 持有 `PlayerSession`，按 scope key 管理 `AoiSession` 和 `SceneContentSession`，提供跨会话查询 |

`Entity` 与 `EntityView` 共用实体 ID，关系为 1 → 0..1。`EntityFactory` 只在第一次请求表现时借出 `EntityView`，按同一个 ID 登记在 `viewsById`。`RequestView(id)` 不接收模型地址。视野外仅有逻辑实体；进入视野才由表现按实例 ID 读取此刻的模型地址。实体到表现的持续驱动与变身另行设计；`ReleaseView` 归还该表现、保留实体，之后可重新请求。需同时结束实体时用 [`TryRelease(id)`](factory-lifecycle.md#释放链)：工厂先摘下两张表中的旧记录，释放实体，再按旧引用关闭表现。找不到实体返回 false，清理失败抛出首错。

## 3. 所有权

### 3.1 全局服务

由 `AppMain` 初始化并关闭，不属于任何 Session：

- `ResourceManager`：资源加载、Prefab 实例交付；
- `RecycleFactory`：实体和 View 的共享托管对象池；
- `SessionManager`：会话注册表和 scope 管理；持有唯一共享 `FxPlayer`，业务会话关闭后再关播放器。

### 3.2 会话内部

每个 `EntitySession` 自己持有：

- `EntityFactory`：私有 `entitiesById` 登记活动实体，私有 `viewsById` 仅登记可选表现。两张表由同一个工厂维护；
- `ViewFactory`：本会话的 View 生命周期和资源凭证；
- `EntitySession` 不再持有第二份表现索引。每个 `EntityView` 维护当前和备用两个主模型，可按槽点 ID 持有独立挂件；切换不经过 Session。

这些工厂是**按会话隔离**的，不全局化；否则 `Close` 需要按 Session 过滤实体和 View，作用域会泄漏到全局工厂。

### 3.3 关闭顺序

`AppMain.Release` 的顺序：

```text
SessionManager.Close()
  → 关闭所有 SceneContentSession
  → 关闭所有 AoiSession
  → 关闭 PlayerSession
ResourceManager.Release()
PoolManager.Release()
RecycleFactory.Release()
```

`SessionManager.Close` 只关闭会话，不关闭 `ResourceManager` 或 `RecycleFactory`。

## 4. 对外接口

### 4.1 SessionManager

源码：[SessionManager.cs](../../Assets/Game/Runtime/Features/Entities/Sessions/SessionManager.cs)

```csharp
SessionManager manager = AppMain.Instance.Sessions;

PlayerSession player = manager.Player;

AoiSession aoi = manager.CreateAoiSession(instanceId);
SceneContentSession scene = manager.CreateSceneContentSession(sceneKey);

manager.TryGetAoiSession(instanceId, out aoi);
manager.TryGetSceneContentSession(sceneKey, out scene);
manager.TryGetEntity(entityId, out Entity entity);

manager.CloseAoiSession(instanceId);
manager.CloseSceneContentSession(sceneKey);
manager.Close();
```

契约：

- 实体 ID 由调用方保证全局唯一；管理器不生成、不改写 ID。
- `CreateAoiSession(0)` 拒绝；重复 `InstanceId` 拒绝。
- `CreateSceneContentSession` 的 key 不能为空；重复 key 拒绝。
- `TryGetEntity` 依次查玩家、AOI、场景内容会话。当前是线性查找，依赖“ID 全局唯一”的契约，不维护额外全局索引。
- `Close` 幂等；关闭后拒绝创建新会话。
- 管理器只引用共享服务，不关闭它们。

### 4.2 三类会话

```csharp
// 玩家：登录时创建实体和 View，切场景不关闭
player.Create<PlayerEntity>(playerId, position);
player.RequestView(playerId);

// AOI：服务器实例/AOI 作用域
aoi.Create<MonsterEntity>(entityId, position);
aoi.RequestView(entityId);
aoi.TryRelease(entityId); // AOI leave

// 场景内容：客户端生成
scene.Create<InteractableEntity>(entityId, position);
scene.RequestView(entityId);
```

## 5. 场景切换与 AOI 的典型流程

### 5.1 卸载地图，但 AOI 实体仍存活

Unity 场景卸载会销毁 View 的 GameObject，但服务器可能仍认为实体活着。正确做法：

```text
场景卸载前：
  aoi.ReleaseView(entityId)       // 只结束表现，保留实体
  保留 aoi 中的 Entity

新场景加载后：
  aoi.RequestView(entityId)  // 用实体当前状态重新绑定
```

不要调用 `aoi.TryRelease(entityId)`，否则逻辑实体也被结束。

### 5.2 同一张地图进入秘境

- **只切换玩法规则**：不关闭任何 Session，只切换玩法层。
- **服务器切换 AOI/实例作用域**：关闭旧 `AoiSession`，创建新 `AoiSession`；`SceneContentSession` 不动，因为地图内容没变。
- **场景内容也切换**：关闭对应 `SceneContentSession`。

判断依据是服务器消息和内容加载状态，不是 Unity 是否加载了场景。

### 5.3 主角

主角始终在 `PlayerSession`：

- 切场景不 `TryRelease`；
- View 如果跟场景走，切场景前 `ReleaseView`，新场景 `RequestView`；
- View 如果常驻，挂到 `DontDestroyOnLoad` 或常驻根节点，当前框架不自动管理这部分。

## 6. 接入点

### 6.1 AppMain（已接入）

[AppMain.cs](../../Assets/Game/Runtime/Bootstrap/AppMain.cs)：

- 初始化顺序：`RecycleFactory.Init` → `PoolManager.Init` → `ResourceManager.Init` → `new SessionManager`；
- 暴露 `public SessionManager Sessions { get; private set; }`；
- 释放顺序：`Sessions.Close` → `Resources.Release` → `Pools.Release` → `RecycleFactory.Release`；
- 初始化失败时也会按依赖顺序清理已创建的服务。

### 6.2 SceneManager（未实现）

建议职责：

- 全局唯一，负责 Unity 场景/区块的加载、卸载和内容生成；
- 加载场景内容时调用 `Sessions.CreateSceneContentSession(sceneKey)`；
- 生成交互物、环境 NPC、道具时使用该 Session 的 `Create` / `RequestView`；
- 内容卸载时调用 `Sessions.CloseSceneContentSession(sceneKey)`；
- 不直接创建/关闭 `AoiSession` 或 `PlayerSession`。

### 6.3 AoiRouter / 网络入口（未实现）

建议职责：

- 维护 `InstanceId` 到 `AoiSession` 的映射；
- 收到 AOI enter 时创建实体，AOI leave 时 `TryRelease`；
- 不按 Unity 场景加载/卸载创建或关闭 AOI 实体；
- 服务器实例变化时关闭旧 `AoiSession`、创建新 `AoiSession`；
- 需要跨场景查找时使用 `SessionManager.TryGetEntity` 或 `TryGetAoiSession`。

### 6.4 Presenter / 玩法层

- 通过 `EntitySession.RequestView(id)` / `ReleaseView(id)` 管理表现存在与否；`TryGetView` 可查询当前已绑定的 `PrefabView`；
- `RequestView` 仍返回 `void`，没有 `ViewBound`、`ViewReleased` 通知；设计文档 §5.2 的 Presenter 方案尚未落地；
- 不要因为 Read View 暂不可用就把玩法事件塞进 `EntitySession`。

## 7. 当前实现状态与验证

已实现：

- `EntitySession` 取消 `sealed`，作为角色会话公共基类；
- `PlayerSession`、`AoiSession`、`SceneContentSession`、`SessionManager` 基础骨架；
- `AppMain.Sessions` 初始化和释放；
- `SessionManagerTests` 4 项：scope 重复拒绝、跨 Session ID 查找、关闭场景会话不影响玩家/AOI、`Close` 幂等；
- `QualityResourceConfigTests` 增加 AppMain 会话初始化断言。

验证记录（2026-12-09）：

- 隔离托管测试 **46/46 通过**（42 + `SessionManagerTests` 4）。证据：`/Users/dl/.cache/agent-standards/codebuddy/entity-session-scopes-20261209/`。
- Unity EditMode 定向 **47/47 通过**（`SessionManagerTests` 4、`QualityResourceConfigTests` 9、`EntityFactoryTests` 15、`EntitySessionLifecycleTests` 7、`ViewFactoryTests` 12），0 失败、0 跳过；证据：`/Users/dl/.cache/agent-standards/codebuddy/entity-session-appmain-20261209/` 下 `unity-*.json`。
- PlayMode、真实 Prefab/Addressables 集成未验证。

## 8. 已知限制

### 8.1 2026-12-10 已确认方向（未实现）

- AOI 实体的创建/销毁由服务器 AOI enter/leave 控制，不随 Unity 场景切换退役；场景卸载只结束表现并保留实体。
- `SceneManager` 负责场景/区块生命周期；卸载场景时关闭对应 `SceneContentSession`，不关闭 `AoiSession` 或 `PlayerSession`。
- Player 和 AOI 的 View 应挂在常驻根节点下（对标 Stars 的 `DotRemoveRoot` / `RemoveRoot`），SceneContent 的 View 使用场景根；根节点需要 `DontDestroyOnLoad`。
- 当前资源服务激活实例时仍执行 `SetParent(null)`，Session 没有 root 参数；以上方向尚未落地。


1. `RequestView` 返回 `void`。Presenter 通过 `TryGetView` 查询已绑定的 `PrefabView`，绑定和释放通知尚未提供。
2. `SessionManager.TryGetEntity` 是线性跨会话查找；实体量或会话数增大后需要全局 ID→Session 索引。
3. 没有 Session 间实体转移 API；跨区块/跨场景实体需要“旧会话退役、新会话重建”，或放进持久会话。
4. 没有统一处理 View 的 `DontDestroyOnLoad`、场景根节点和父节点切换。
5. `SceneManager`、`AoiRouter` 尚未实现；`AppMain` 目前只创建管理器。
6. 全局 ID 唯一性依赖调用方契约；`EntitySession` 只检查本会话内重复。

## 9. 待决定

1. `SceneManager` 是一个全局实例，还是每场景一个；建议全局。
2. `AoiSession` 的 `InstanceId` 由服务器哪个字段提供；一个客户端是否可能同时存在多个 AOI 实例。
3. 全局 ID 索引的 key 是否永远是单个 `long`，还是需要 `(instanceId, entityId)`。
4. 跨区块实体的策略：退役重建、持久会话，还是以后增加转移 API。
5. 主角 View 是常驻还是随场景重建；常驻时的场景根节点和 `DontDestroyOnLoad` 归属。
6. View 挂载的父节点由谁决定：资源服务、SceneManager 还是 ViewFactory。

## 10. 接手顺序（给其他 agent）

1. 先读 [实体模块交接](README.md) 和本文，核对当前工作区、源码和测试；不要只信文档。
2. 先确认 Unity 已编译通过；`Assets/Game/Runtime/Features/Entities/Motion/PathFollower.cs` 不属于会话模块，不要为了让测试通过而修改或回退它。
3. 先跑以下定向 EditMode 测试：

   ```bash
   ./Tools/run_unity_tests.sh LGame.Game.Tests.SessionManagerTests 600
   ./Tools/run_unity_tests.sh LGame.Game.Tests.EntityFactoryTests 600
   ./Tools/run_unity_tests.sh LGame.Game.Tests.EntitySessionLifecycleTests 600
   ./Tools/run_unity_tests.sh LGame.Game.Tests.ViewFactoryTests 600
   ```

4. 再检查 `QualityResourceConfigTests` 中 AppMain 初始化/释放断言。
5. 接入 `SceneManager` / `AoiRouter` 时，先定 scope key 和关闭顺序，再动代码；不要直接把 AOI 实体塞进 `SceneContentSession`。
6. 保持“一个实体只属于一个 Session”；不要在多个 Session 里复制同一个 Entity，也不要绕过 `SessionManager` 重新创建同名 scope。

## 11. 关联文档

- [实体模块交接](README.md)
- [实体与表现驱动设计](entity-view-driving-design.md)
- [移动同步设计与实现交接](movement-sync.md)
- [资源模块设计](../../Assets/LGameFramework/AddressableResources-Source/DESIGN.md)
