# 会话分层变更日志

> 日期：2026-12-09  
> 范围：实体会话分层骨架、AppMain 接入、会话测试与交接文档  
> 前置提交：`9644413 refactor(entities): 统一实体生命周期与回收命名`

## 1. 本次目标

按“生命周期权威”拆分实体会话，避免把服务器 AOI 实体、主角和客户端场景内容全部绑在 Unity 场景生命周期上：

- 主角：常驻 `PlayerSession`；
- 服务器 AOI 实体：按 `InstanceId` 管理 `AoiSession`；
- 客户端场景内容：按 `SceneKey` 管理 `SceneContentSession`；
- 全局注册与查找：`SessionManager`。

本次只落基础架构和 AppMain 接入，不实现 `SceneManager`、`AoiRouter` 或具体玩法。

## 2. 新增文件

### 2.1 会话代码

```text
Assets/Game/Runtime/Features/Entities/Sessions/
├─ SessionManager.cs
├─ PlayerSession.cs
├─ AoiSession.cs
└─ SceneContentSession.cs
```

| 文件 | 职责 |
| --- | --- |
| `SessionManager.cs` | 持有常驻 `PlayerSession`；按 `InstanceId` 创建/查询/关闭 `AoiSession`；按 `SceneKey` 创建/查询/关闭 `SceneContentSession`；`TryGetEntity` 跨会话按全局 ID 查找；`Close` 先场景、再 AOI、最后玩家，幂等 |
| `PlayerSession.cs` | 常驻主角实体和主 View 的生命周期作用域，不随场景/AOI 关闭 |
| `AoiSession.cs` | 服务器实例/AOI 作用域的实体和表现；带 `InstanceId` 校验 |
| `SceneContentSession.cs` | 客户端场景内容实体的生命周期作用域；带 `SceneKey` 校验 |

同时新增 Unity `.meta`：

- `Sessions.meta`
- 四个 `.cs.meta`
- `SessionManagerTests.cs.meta`

### 2.2 会话测试

```text
Assets/Game/Tests/EditMode/SessionManagerTests.cs
```

4 个用例：

1. `CreatesScopedSessionsAndRejectsDuplicateKeys`
2. `FindsEntitiesAcrossSessionsByGlobalId`
3. `ClosingSceneSessionKeepsPlayerAndAoiEntities`
4. `CloseEndsAllSessionsAndIsIdempotent`

### 2.3 会话文档

```text
Docs/Entities/session-architecture.md
Docs/Entities/session-change-log.md
```

`session-architecture.md` 包含：

- 生命周期权威与四类 Session 的职责；
- 全局服务/会话内部工厂的所有权；
- `SessionManager` 对外接口和调用示例；
- 场景卸载、AOI 实体存活、同一地图切玩法、主角跨场景流程；
- `AppMain` 接入点；
- `SceneManager`、`AoiRouter` 预留接入点；
- 已知限制、待决定问题和 agent 接手顺序。

## 3. 修改文件

### 3.1 AppMain

文件：`Assets/Game/Runtime/Bootstrap/AppMain.cs`

- 新增 `public SessionManager Sessions { get; private set; }`。
- 初始化顺序改为：
  `RecycleFactory.Init` → `PoolManager.Init` → `ResourceManager.Init` → `new SessionManager(Resources, recycleFactory)`。
- 释放顺序改为：
  `Sessions.Close` → `Resources.Release` → `Pools.Release` → `RecycleFactory.Release`。
- 初始化失败时按依赖顺序清理已创建的会话、资源服务、池服务和回收工厂。
- 仍然不把 `ResourceManager`/`RecycleFactory` 的所有权交给 Session 或 SessionManager。

### 3.2 EntitySession

文件：`Assets/Game/Runtime/Features/Entities/EntitySession.cs`

- `sealed class EntitySession` 改为 `class EntitySession`，作为 `PlayerSession`、`AoiSession`、`SceneContentSession` 的公共基类。
- 更新类摘要，说明它是角色会话的公共基类。
- 未改变 `Create`、`TryGet`、`RequestView`、`ReleaseView`、`Retire`、`Close` 的行为。

### 3.3 AppMain 断言

文件：`Assets/Game/Tests/EditMode/QualityResourceConfigTests.cs`

- 在 AppMain 初始化用例中增加：
  - `app.Sessions` 不为 null；
  - `app.Sessions.Player` 不为 null。
- 在释放后增加 `app.Sessions` 为 null 的断言。

## 4. 行为与所有权

- `SessionManager` 只引用宿主共享的 `ResourceManager` 和 `RecycleFactory`，不关闭它们。
- 每个 `EntitySession` 仍持有自己的 `EntityFactory`、`ViewFactory` 和 `viewSets`（`EntityViewSet`），保证 `Close` 只影响本会话。
- 实体 ID 由调用方保证全局唯一；`SessionManager.TryGetEntity` 当前按玩家 → AOI → 场景内容顺序线性查找，不维护额外全局索引。
- 一个实体只属于一个 Session；没有 Session 间转移 API。
- 场景卸载但 AOI 实体仍存活时，使用 `AoiSession.ReleaseView` / `RequestView`，不调用 `Retire`。
- 主角待机在 `PlayerSession`；场景切换不关闭 PlayerSession。

## 5. 验证

### 5.1 Unity EditMode（真实编译）

| 测试类 | 结果 |
| --- | --- |
| `SessionManagerTests` | 4/4 |
| `QualityResourceConfigTests` | 9/9 |
| `EntityFactoryTests` | 15/15 |
| `EntitySessionLifecycleTests` | 7/7 |
| `ViewFactoryTests` | 12/12 |
| **合计** | **47/47，0 失败，0 跳过** |

证据：

```text
/Users/dl/.cache/agent-standards/codebuddy/entity-session-appmain-20261209/
  unity-SessionManagerTests.json
  unity-QualityResourceConfigTests.json
  unity-EntityFactoryTests.json
  unity-EntitySessionLifecycleTests.json
  unity-ViewFactoryTests.json
```

### 5.2 隔离托管测试

47 项中的会话/实体/View 部分另有隔离托管结果：**46/46 通过**。

证据：

```text
/Users/dl/.cache/agent-standards/codebuddy/entity-session-scopes-20261209/
  test.log
  session-scopes.trx
```

### 5.3 未验证

- PlayMode 未运行；
- 真实 Prefab/Addressables 集成未在本次新增验证；
- `SceneManager`、`AoiRouter` 未实现；
- 全局 ID→Session 索引、跨区块实体转移、View 常驻/DontDestroyOnLoad 未实现。

## 6. 本次提交范围说明

本次提交只包含：

- 会话代码 `Sessions/`；
- `EntitySession` 取消 `sealed`；
- `AppMain` 接入；
- `SessionManagerTests` 与 `QualityResourceConfigTests` 断言；
- `Docs/Entities/session-architecture.md` 与本文。

工作区中的 `Docs/Entities/README.md`、根 `README.md` 也包含会话入口更新，但同一文件还混有 M4/Motion 相关的未提交文档；为避免把无关改动带入本次提交，这两个文件暂未纳入。M4 文档是否需要提交，由后续任务单独处理。

## 7. 预期提交信息

```text
feat(entities): 增加会话分层骨架并接入 AppMain

- 新增 SessionManager/PlayerSession/AoiSession/SceneContentSession
- EntitySession 取消 sealed，作为角色会话基类
- AppMain 初始化/释放 SessionManager，暴露 Sessions
- 新增 SessionManagerTests 和 AppMain 会话断言
- 新增会话分层设计与变更日志
```
