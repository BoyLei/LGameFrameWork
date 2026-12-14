# 实体表现地址与换装交接

## 1. 本轮目标与已确认决策

1. 地址清单先生成 C# 静态集合，后续统一改为 JSON → 二进制；地址校验必须支持开关。
2. 保底地址按实体具体类型配置，后续由配置表填充。主地址和保底均不可用时，在发起加载前同步抛异常，归还已借出的 View 并保留逻辑实体。
3. `PrefabView.LoadBound` 负责主模型加载和组件绑定，`PrefabView.Load` 负责普通 Prefab。`ViewMonoComponent` 是通用组件。
4. 换装优先实现；换装编排不放在 `EntitySession`，Session 只管理实体级关系，具体新旧 View 由实体表现集合处理。
5. 无缝换装：旧 View 继续显示，新 View 绑定成功后再释放旧 View；新 View 失败保留旧 View。
6. 武器/骨骼挂接、View 根节点、全局调度器暂未实现；Stars 的 `ModelOffLineData`/挂点结论已记录在 [Stars 设计参考](../Stars/README.md#模型挂点与动态跟随)。

## 3. 关键契约

2026-12-14 更新：当前只实现进出视野的创建与释放。实体与可选 `EntityView` 共用同一 ID；字典在 Session，协调对象由 EntityFactory 借还。在视野内的持续换装为后续设计。

### 3.1 RequestView(id)

1. 创建实体不请求表现。进入视野时会话确认实体活动，拒绝已加载或正在加载的重复请求。
2. 没有关联则通过 `EntityFactory.Create(entity, ...)` 借出并登记 `EntityView`。
3. `EntityView.RequestModel(position)` 通过解析器按 ID 同步查询最新外观，必要时校验地址或取保底，随后借出 `PrefabView`，在 `LoadBound` 前登记 `pending`。
4. 同步失败时会话移除并归还空的协调对象。异步装配失败后释放失败的模型，逻辑实体仍活动，可再次请求。

### 3.2 退出和再次进入视野

- `ReleaseView` 仅结束表现；`TryRelease` 和 `Close` 同时退役逻辑实体。迟到结果不得绑定到新实体或新表现。
- 重进重新读取当前模型地址。既有 `pending` 绑定成功才接管 `current`，加载失败不覆盖当前实例。会话不对外提供换模入口；在视野内连续变身与实体消息驱动留到后续。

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

- `LoadBound` 的 `onBound` 在 `ViewMonoComponent.Bind` 成功后回调，由 `EntityView` 切换 pending → current。`onFailed` 交给 `EntityView` 释放失败的 View。
- `Load` 支持无需实体和组件的普通 Prefab。调用方负责在表现结束时释放 View，可在就绪回调内立即释放。
- 回调与绑定位置存在本次资源凭证中。迟到结果直接归还。重载与会话退出在归还实例前解绑。

## 5. 已知风险与限制

2. **地址清单当前为空**：没有 Addressables 设置；生成器输出空数组。校验默认关闭。
3. **AppMain 未接开关**：没有配置读取；resolver 只能由调用方构造并传入 `SessionManager`/`EntitySession`。
4. **保底只按具体类型**：派生类型不会自动落到基类保底；配置表落地时需明确是否回溯。
5. **无 View 根节点**：资源服务激活实例时 `SetParent(null)`，View 仍是根对象；换装替换不会改变层级。
6. **无武器/骨骼挂接**：当前仅处理完整主模型；旧模型上的武器必须先解绑、新模型绑定后按 key 重挂，这部分未实现。
7. **无调度器逻辑**：`EntityViewScheduler` 仍是空骨架，没有优先级、依赖、预算、取消策略。
8. **公开 API 仍有限**：`RequestView` 返回 void，`TryGetView` 只查已绑定 current，没有 `ViewBound`/`ViewReleased` 事件。

## 8. 需要用户确认的开放问题

1. 地址校验开关放在 `AppMain` 启动配置、资源配置还是独立 GameSettings？默认关闭还是按开发/发布档位。
2. 保底地址是否允许从具体类型回溯到基类；配置表 key 用类型名还是显式 ID。
3. C# 静态清单的生成时机（编辑器菜单/构建前）以及是否限定只收集实体表现地址。
4. `EntityView` 是否保持 internal，还是对 Presenter/调度器公开。
