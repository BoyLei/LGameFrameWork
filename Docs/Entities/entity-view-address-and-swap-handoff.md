# 实体表现地址与换装交接

> 交接对象：Codex / 后续接手模型。本文记录 2026-12-10 工作区的实际状态、已确认决策、验证证据和下一步。
> 工作区有大量未提交改动；不要把本文当成 HEAD 状态，也不要 reset/clean。详细实体模块历史见 [实体模块交接](README.md)。
>
> 2026-12-11 类型改名：`EntityViewInstance` → 纯 C# `EntityView`；MonoBehaviour `EntityView` → 通用 `ViewComponent`。
> 2026-12-12：`EntityViewSet` → `EntityView`；曾改名为 `ViewInstance` 的纯 C# 实例控制器与 `PrefabResourceView` 合并为 `PrefabView`。
> 2026-12-13：通用 Prefab 根组件现名 `ViewMonoComponent`，脚本 GUID 不变。

## 0. 接手前先确认

- 工程：`/Users/dl/unity/Project3D`，当前 Editor 已打开；`Temp/UnityLockfile` 存在。不要启动第二个 Unity 实例，不要关闭用户的 Editor。
- 当前分支：`main`；文档提交 `c5c90ec` 已推送，之后的代码和文档改动均未提交。
- `git status` 有大量与本轮无关的未跟踪/已修改文件（Motion、Bullets、Sessions、Editor 工具、旧 Compare 备份说明等）。保留现状，不要 reset、clean、checkout 或批量提交。
- 测试已派发给 `hyf`（tmux 会话 `hyf`），任务文件：
  - 任务说明：`Temp/hyf-entity-view-test-report-task.md`
  - 期望报告：`Temp/hyf-entity-view-test-report.md`
  - 接手时先看报告是否存在；不存在则看 hyf pane 是否仍在运行，不要重复派发。
- 本文涉及源码以工作区实际文件为准；文档中的“已实现”不等于 PlayMode/真实 Addressables 已验收。

## 1. 本轮目标与已确认决策

1. 地址清单先生成 C# 静态集合，后续统一改为 JSON → 二进制；地址校验必须支持开关。
2. 保底地址按实体具体类型配置，后续由配置表填充。主地址和保底均不可用时，在发起加载前同步抛异常，归还已借出的 View 并保留逻辑实体。
3. `PrefabView.LoadBound` 负责主模型加载和组件绑定，`PrefabView.Load` 负责普通 Prefab。`ViewMonoComponent` 是通用组件。
4. 换装优先实现；换装编排不放在 `EntitySession`，Session 只管理实体级关系，具体新旧 View 由实体表现集合处理。
5. 无缝换装：旧 View 继续显示，新 View 绑定成功后再释放旧 View；新 View 失败保留旧 View。
6. 武器/骨骼挂接、View 根节点、全局调度器暂未实现；Stars 的 `ModelOffLineData`/挂点结论已记录在 [Stars 设计参考](../Stars/README.md#模型挂点与动态跟随)。

## 2. 代码地图

| 文件 | 职责 | 状态 |
| --- | --- | --- |
| `Assets/Game/Runtime/Features/Entities/EntitySession.cs` | 实体创建/查询/退役/关闭；活动关联在 `EntityFactory` 的 `entitiesById` 和 `viewsById`；提供 `RequestView(id)`、`TryGetView`、`ReleaseView` | 已改，未提交 |
| `Assets/Game/Runtime/Features/Entities/EntityView.cs` | 单实体表现集合；current/standby 双槽；按地址匹配、迁挂件、失败保留当前、退出归还 | 新增，internal |
| `Assets/Game/Runtime/Features/Views/PrefabView.cs` | 加载、绑定和归还 Prefab；凭证接管回调、取消和迟到结果 | 合并两级 Prefab View |
| `Assets/Game/Runtime/Features/Views/ViewMonoComponent.cs` | 原 MonoBehaviour `EntityView`；通用 Prefab 组件，只处理位置和本地绑定状态 | 移动+改名 |
| `Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressCatalog.cs` | 同步地址查询；`IsEnabled=false` 时跳过校验 | 新增 |
| `Assets/Game/Runtime/Features/Entities/Addressing/EntityViewFallbackTable.cs` | 按实体 `Type` 登记保底地址；重复登记覆盖 | 新增 |
| `Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddressResolver.cs` | 主地址/保底解析；两者缺失抛 `InvalidOperationException` | 新增 |
| `Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddresses.Generated.cs` | 生成器输出的 C# 静态地址数组；当前为空 | 新增，生成物 |
| `Assets/Game/Editor/Addressing/EntityViewAddressCatalogBuilder.cs` | 菜单 `Tools/Entities/Rebuild View Address Catalog`。展开 Addressables 文件夹条目，收录参与构建且地址进入目录的 Prefab；不要求源 Prefab 预挂组件 | 新增 |
| `Assets/Game/Editor/LGame.Game.Editor.asmdef` | 增加 `Unity.Addressables`、`Unity.Addressables.Editor` 引用 | 修改 |
| `Assets/Game/Runtime/Features/Entities/Sessions/*.cs` | `SessionManager` 接收可选 resolver 并透传三类会话 | 修改 |
| `Assets/Game/Tests/EditMode/EntityViewAddressTests.cs` | 地址清单/保底/开关 4 个用例 | 新增，已跑 |
| `Assets/Game/Tests/EditMode/EntitySessionLifecycleTests.cs` | 新增“地址缺失抛异常且实体保留”用例；当前 8 个用例 | 修改，已跑 |
| `Assets/Game/Tests/PlayMode/EntitySessionTests.cs` | 新增 3 个换装用例 | 新增，未跑 |
| `Docs/Entities/README.md` | 2026-12-10 变更记录、新关系图/流程、测试记录 | 已更新 |
| `Docs/Entities/session-architecture.md` | 统一活动登记、`TryGetView`、Presenter 限制 | 已更新 |
| `Docs/Entities/entity-view-driving-design.md` | 统一活动登记、`TryGetView` 现状 | 已更新 |

## 3. 关键契约

2026-12-14 更新：当前只实现进出视野的创建与释放。实体与可选 `EntityView` 共用同一 ID；两者由同一个 `EntityFactory` 分别登记、借还。下方历史验证不代表本轮行为。

### 3.1 RequestView(id)

1. 创建实体不请求表现。进入视野时会话确认实体活动，拒绝已加载或正在加载的重复请求。
2. 确认实体活动且 `viewsById` 无记录时由工厂借出并登记 `EntityView`。
3. `EntityView.RequestModel(position)` 通过解析器按 ID 同步查询最新外观，必要时校验地址或取保底，随后借出 `PrefabView`，在绑定加载前登记 `standby`。
4. 同步失败时仅当工厂当前仍登记本次借出的空协调对象，才摘下并归还。异步装配失败后释放失败的模型，逻辑实体仍活动，可再次请求。

### 3.2 退出和再次进入视野

- `ReleaseView` 仅结束表现；`TryRelease` 和 `Close` 同时退役逻辑实体。迟到结果不得绑定到新实体或新表现。
- 重进重新读取当前模型地址。只有命中最新目标的已绑定 `standby` 才接管 `current`；旧模型隐藏但不归还。A → B → A 复用两个模型；第三路径命中失败时优先在备用 `PrefabView` 原地重载，不重新借对象。会话不对外提供换模入口；变身技能和实体消息驱动另行接入。

### 3.3 TryGetView

当前 View 绑定完成后才返回 `true`。初次加载期间返回 `false`，换模期间继续返回已绑定的旧 View，直到新 View 绑定成功。

### 3.4 地址与保底

- `EntityViewAddressCatalog(isEnabled, addresses)`：
  - `isEnabled=false`：`Contains` 始终 true，校验整体关闭；
  - `isEnabled=true`：精确匹配（区分大小写）；空地址不会命中。
- `EntityViewAddressResolver(getCurrentAddress, catalog, fallbacks)`：先执行按 ID 的同步只读查询；来源不得回调会话或做异步加载。
  - catalog 未设置或关闭 → 直接返回当前地址；
  - 主地址命中 → 返回主地址；
  - 否则按 `entity.GetType()` 查询 `EntityViewFallbackTable`，保底命中则返回保底；
  - 否则抛 `InvalidOperationException`，消息包含实体类型和请求地址。
- `EntityViewFallbackTable` 目前只做**具体类型精确匹配**，不自动向基类回溯。是否要基类回退需要后续确认。
- `EntitySession` 不传 resolver 时只能使用纯逻辑能力，调用 `RequestView` 会明确失败；`SessionManager` 和三类会话已支持透传，但 `AppMain` 尚未接配置开关。
- 生成器当前输出空数组，因为工程没有 `Assets/AddressableAssetsData`；在有 Addressables 条目后运行菜单即可。不要在没有清单时把校验打开，否则所有请求都会失败。

### 3.5 PrefabView 回调

- `LoadBound` 的 `onBound` 在 `ViewMonoComponent.Bind` 成功后回调，备用已绑定且命中最新目标时由 `EntityView` 迁挂件并交换两槽。`onFailed` 交给 `EntityView` 释放失败的 View。
- `Load` 支持无需实体和组件的普通 Prefab。调用方负责在表现结束时释放 View，可在就绪回调内立即释放。
- 回调与绑定位置存在本次资源凭证中。迟到结果直接归还。重载与会话退出在归还实例前解绑。

## 4. 验证状态

### 已执行（EditMode，已打开 Editor）

- `EntityViewAddressTests`：4/4 通过。
- `SessionManagerTests`：4/4 通过。
- `EntitySessionLifecycleTests`：8/8 通过（含新增地址缺失用例）。
- `ViewFactoryTests`：12/12 通过。
- Unity 已编译：`LGame.Game.dll`、`LGame.Game.Editor.dll` 更新；`Tundra build success`，无 `error CS`。
- `python3 Tools/validate_framework.py` 退出码 0；仅报既有的 `UnityEditor.TestRunner`/`UnityEngine.TestRunner` 未知引用提示。

复跑命令（EditMode）：

```bash
cd /Users/dl/unity/Project3D
./Tools/run_unity_tests.sh LGame.Game.Tests.EntityViewAddressTests 300
./Tools/run_unity_tests.sh LGame.Game.Tests.SessionManagerTests 300
./Tools/run_unity_tests.sh LGame.Game.Tests.EntitySessionLifecycleTests 300
./Tools/run_unity_tests.sh LGame.Game.Tests.ViewFactoryTests 300
```

### 未执行 / 待回传

- PlayMode 三个换装用例：
  - `LGame.Game.Tests.EntitySessionTests.ReplaceKeepsOldViewUntilNewViewBinds`
  - `LGame.Game.Tests.EntitySessionTests.ReplaceFailureKeepsOldView`
  - `LGame.Game.Tests.EntitySessionTests.RetireDuringReplaceReleasesBothViews`
- 现有 `Tools/run_unity_tests.sh` 监听器硬编码 EditMode；曾尝试扩展 PlayMode，进入 PlayMode 后回调随 domain reload 丢失、300s 超时，改动已还原。不要再次直接改监听器凑测试。
- 2026-12-10 20:22 已修正 `Assets/Game/Tests/PlayMode/LGame.Game.Tests.PlayMode.asmdef`：`includePlatforms` 从 `["Editor"]` 改为 `[]`，Unity 已编译通过。hyf 正在新隔离工程重跑 `LGame.Game.Tests.EntitySessionTests` PlayMode 整类；结果以更新后的报告为准。
- hyf 任务已派发；接手时先读 `Temp/hyf-entity-view-test-report.md`。如果不存在，检查 hyf pane/报告任务文件，不要重复派发。
- 未验证：真实 Addressables/Prefab 集成、Bundle/Player、性能/GC、多实体并发换装、武器/骨骼挂接。

## 5. 已知风险与限制

1. **PlayMode 换装待验收**：`EntityView` 的 current/pending 状态机只经过编译和静态核对；`PlayMode.asmdef` 已修正，hyf 正在重跑；在报告出现 pass 结果前不要把换装视为已验收。
2. **地址清单当前为空**：没有 Addressables 设置；生成器输出空数组。校验默认关闭。
3. **AppMain 未接开关**：没有配置读取；resolver 只能由调用方构造并传入 `SessionManager`/`EntitySession`。
4. **保底只按具体类型**：派生类型不会自动落到基类保底；配置表落地时需明确是否回溯。
5. **无 View 根节点**：资源服务激活实例时 `SetParent(null)`，View 仍是根对象；换装替换不会改变层级。
6. **挂件装配**：`EntityView` 只管理主模型双槽，换模前同步传新根。`EntityPresentation` 接收已加载武器的独占借用；共享 `FxPlayer` 负责跟随 FX。`ViewSocketMap` 负责映射，缺槽点挂根并告警。
7. **无调度器逻辑**：`EntityViewScheduler` 仍是空骨架，没有优先级、依赖、预算、取消策略。
8. **公开 API 仍有限**：`RequestView` 返回 void，`TryGetView` 只查已绑定 current，没有 `ViewBound`/`ViewReleased` 事件。
9. **工作区不干净**：大量未提交改动；不要用 `git add .`，不要把无关 Motion/Bullets/备份文件带进提交。

## 6. 建议接手顺序

1. **等 hyf 报告**：先处理 PlayMode 三个换装用例的失败；如果失败可归因于本轮改动，按最小修复处理并定向复跑；环境/基线问题按阻塞报告。
2. **地址开关与配置**：在 `AppMain`/配置层构造 `EntityViewAddressCatalog`、`EntityViewFallbackTable`、`EntityViewAddressResolver`，通过 `SessionManager` 注入；明确开关字段和默认值。不要把空清单默认开启。
3. **配置表与清单格式**：保底按实体类型从配置表加载；地址清单从 C# 静态改为 JSON → 二进制；保留生成器和运行时查询接口。
4. **View 根节点与句柄**：Session/会话作用域接收常驻 root；明确实体表现对外的实例查询契约及绑定、释放通知。AOI 实体用持久根，SceneContent 用场景根，SceneManager 关闭 SceneContentSession。
5. **武器/骨骼挂接**：按 Stars `ModelOffLineData.BindDummyPos` 的方式烘焙挂点；`EntityView` 换装时先解绑旧挂件、绑定新模型后按 key 重挂；缺失挂点要有降级/报告。
6. **调度器**：在 2–5 完成后实现 `EntityViewScheduler` 的 desired state、优先级/依赖、每帧预算、取消和保底失败策略；调度器不持有资源凭证。
7. **文档与测试**：更新 `Docs/Entities/README.md`、`session-architecture.md`、`Docs/Stars/README.md`；补 PlayMode/真实 Addressables 验收记录。

## 7. 常用命令与证据

```bash
cd /Users/dl/unity/Project3D
git status --short                 # 先看工作区，不要 clean/reset
git log --oneline -3               # HEAD 含文档提交 c5c90ec
python3 Tools/validate_framework.py
./Tools/run_unity_tests.sh LGame.Game.Tests.EntitySessionLifecycleTests 300
```

- Unity 日志：`~/Library/Logs/Unity/Editor.log`
- EditMode 结果：`Temp/unity-test-result.json`
- hyf 任务/报告：`Temp/hyf-entity-view-test-report-task.md`、`Temp/hyf-entity-view-test-report.md`
- 之前生成的 WorkBuddy 文档分享链接不是 git 交付；以仓库提交/工作区为准。

## 8. 需要用户确认的开放问题

1. 地址校验开关放在 `AppMain` 启动配置、资源配置还是独立 GameSettings？默认关闭还是按开发/发布档位。
2. 保底地址是否允许从具体类型回溯到基类；配置表 key 用类型名还是显式 ID。
3. C# 静态清单的生成时机（编辑器菜单/构建前）以及是否限定只收集实体表现地址。
4. `EntityView` 是否保持 internal，还是对 Presenter/调度器公开。
5. PlayMode 验收使用当前 Editor、独立验证工程，还是 CI/批处理。
