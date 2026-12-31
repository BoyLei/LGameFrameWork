# 工程规范 v0.1（讨论草案）

本文供开发者与 AI 共同使用。现状基于 2026-11-28 的仓库检查；“已确定”来自当前需求，“建议”用于共同讨论，不代表已全部实施。AI 操作入口见 [AGENTS.md](../../AGENTS.md)。

## 1. 目标与范围

已确定：中重度 MMO 手游、多人协作、URP、Addressables、C# 战斗；第一阶段先做单机。当前重点为目录、代码、资源所有权与协作规范。

TODO：HybridCLR 热更新、TCP 状态同步网络、美术制作与导入细则。暂不创建空管理器、空接口或模拟实现来占位。具体首发平台、最低设备和性能预算待确定。

## 2. 当前工程基线

| 项目 | 实际情况 |
| --- | --- |
| Unity | ProjectVersion.txt 记录 2022.3.62f3c1；旧 README 提到的 2022.3.62f1 目标待统一 |
| 依赖版本 | 以 manifest 与 packages-lock 为准，升级作为独立任务说明原因和验证范围 |
| 框架 | LGameFramework.Runtime、Editor、Samples、Tests.EditMode 已拆分 |
| 游戏 | LGame.Game 引用框架 Runtime；启动场景的 UnityAppEntry 驱动 AppMain，当前由 AppMain 驱动 ResourceManager 并调度共享回收工厂的帧末清理 |
| 资源能力 | 游戏资源服务提供回调式加载、实例借还、预热与缓存。旧示例仍验证 Task、句柄和作用域 |
| 资源配置 | 本次目录检查未发现已提交的 AddressableAssetsData；示例工具可生成配置，仍需实际验证 |
| 协作设置 | Visible Meta Files、Force Text 已配置 |
| 验收 | 历史文档记录静态与替身测试；真实 Unity 集成验收仍标为待执行 |

参考仓库的来源已有 README 记录；本轮未重新评估这些仓库。目录划分不能视为完整框架已经实现。

## 3. 目录与程序集（建议沿用现有结构）

```text
Assets/
  LGameFramework/
    Runtime/Core/              通用基础；不作为杂项收纳目录
    Runtime/Resource/          现有资源模块
    Editor/                   框架编辑器工具
    Samples/                  可独立体验的框架示例
    Tests/EditMode/           框架测试
  Game/
    Runtime/Bootstrap/        应用入口、服务装配与退出
    Runtime/Features/         业务功能，随需求增加 Battle、角色等目录
    Editor/                   游戏编辑器工具
    Config/                   策划生成的 JSON 配置，按功能组织
    Content/
      Common/                 跨模块共享资源
      Modules/<Module>/       模块资源，内部按类型分类
      Worlds/<World>/         地图共享与区块内容
      # 具体模块/地图在有实际内容时创建
  ThirdParty/                 第三方资产、版本来源和许可证
  Scenes/                     当前场景位置
  Settings/                   URP 等工程配置
Docs/
  Standards/                  本规范及后续决策
  ResourceSystem/             现有模块设计与验证记录
Tools/                        仓库检查、构建辅助脚本
```

- 新目录在有实际内容时建立，不提前堆积模块骨架。
- 业务优先按功能组织，不在根层建立不断增长的 Managers、Utils、Common。确有复用再提取，注明职责和使用方。
- 同一功能内按需要区分逻辑与表现，不要求每个功能都复制相同的多层目录。
- 新模块的类设计和文件结构可参考 `Assets/Game/Runtime/Features/Entities/Motion`：按职责拆小类、目录清晰、命名体现所有权；不强制统一模板。
- 不把游戏角色、技能规则、关卡配置等业务塞进框架。
- 当前维持一个游戏 Runtime 程序集；依赖或编译隔离出现实际需要时再拆分，禁止循环引用。
- `Game/Editor` 的编译边界以当前 checkout 中的 asmdef 为准。存在 `LGame.Game.Editor.asmdef` 时，`LGame.Game.Editor` 限定为 Editor 平台，变更时核对引用。
- 保留模板场景及 TutorialInfo，清理应另列任务并先检查引用。

### Unity 入口与项目级唯一服务

- Unity 加载构建设置中的首个场景。对于启动时激活的场景对象，Unity 在同一对象上先调用 `Awake`，再调用启用组件的 `OnEnable`。不同对象之间的这些回调没有默认先后保证。Unity 在场景对象的启动回调 `Awake`、`OnEnable` 完成后发出 `SceneManager.sceneLoaded`，随后调用已启用组件的 `Start`。 [Unity 2022.3 执行顺序](https://docs.unity3d.com/2022.3/Documentation/Manual/ExecutionOrder.html#FirstSceneLoad)
- `UnityAppEntry` 是启动场景上的 Unity 生命周期适配器。它负责必须先于游戏启动的 Unity 或平台设置，在 `Awake` 启动 `AppMain`，在后续帧转发生命周期回调。当前没有额外的启动前设置。首场景 `SampleScene` 中的入口根对象跨场景保留，只有实际启动 `AppMain` 的入口负责关闭。
- `AppMain` 由 Unity 入口初始化。它先启动 `ExceptionService`，读取全局品质后依次启动 `RecycleFactory`、`PoolManager` 和 `ResourceManager`，最后创建 `SessionManager`。Unity 的 `Update` 推进池和资源服务，`LateUpdate` 调度回收工厂。业务停用后，`AppMain.Release()` 按相反顺序释放各服务的内部资源。
- 自有全局单例服务继承 Core 的 `ServiceModule<T>`。`ServiceModule<T>` 继承 `Module` 的释放入口，并提供 Stars 的 `CheckSingleton()` 供子类调用。基类在首次访问 `Instance` 时用 `new T()` 创建实例。宿主在使用服务前调用各自的 `Init`，每次重新初始化前先调用 `Release()`。`Release()` 由各服务实现，负责清理内部资源，保留实例供下次 `Init` 复用。
- 已纳入 `AppMain` 的全局服务不得另设自动启动器或独立帧驱动。静态访问入口用于访问服务，启动、帧更新和关闭的所有权属于项目启动入口。
- 框架的独立示例和测试由自身启动入口显式装配并驱动所需服务。
- 后续由 `AppMain` 先启用使用随包资源的 Loading，再调用更新模块检查和执行必要的更新。更新模块反馈进度，Loading 负责呈现。更新成功后由 `AppMain` 进入并驱动业务。该顺序由 `AppMain` 编排，Loading 从 `AppMain` 启动后才开始工作。这些步骤尚未实现。

## 4. C# 风格（已落地 v0.1）

完整规则以 [CSharpStyle.md](CSharpStyle.md) 为准，格式及部分命名建议配置在根目录 `.editorconfig`。以 .NET 通用风格为基础，补充 Unity 使用约定；私有字段保留现有 camelCase。适用于新代码与实质修改区域，不批量重写旧代码。规范来源、项目差异和自动化边界均在独立文档说明。

## 5. 战斗代码边界（建议方向，尚未实现）

- 将伤害计算、技能规则和状态变化尽量写为可独立测试的 C# 逻辑；MonoBehaviour 负责输入、生命周期与表现适配。
- 核心规则通过参数获得时间、随机源与必要配置，避免散落读取全局状态，便于测试与未来网络适配。
- 不在当前单机版本承诺确定性模拟、回滚、锁步或具体服务端架构；后续状态同步需另行明确权威端、快照和表现校正。
- 不提前建立空网络层；未来接入时根据实际业务输入、状态边界决定接口。

## 6. 资源约定（目录与分包方向已确定 v0.1）

资源目录和分包原则以 [ResourceStructure.md](ResourceStructure.md) 为准：模块专属、全局共享、地图共享分别归属；场景独立分包。场景内部资源细则后续补齐。

游戏动态资源通过 `AppMain.Instance.Resources` 交付。普通资源成功交付后配对一次 `Release`，Prefab 实例通过 `Recycle` 归还。服务由启动装配方管理。

- 调用方在退出时取消未交付请求，归还已交付资源。owner 只检查未交付请求对应的 Unity 对象是否仍存活。
- 资源服务运行时确认全部克隆实际销毁后按缓存规则释放 Prefab 引用。终止整个服务时，提交全部销毁后归还服务持有的句柄。旧示例和对应测试沿用其 `ResourceScope` 及实例句柄约定。
- 资源与池参数由 Game 层按全局品质选择。配置和生成用法见 [资源配置](../ResourceSystem/resource-config.md)。
- 策划生成的游戏配置统一存放在 `Assets/Game/Config`。启动期需要的全局配置可以从源 JSON 生成静态 C# 配置，供启动代码直接读取。
- 场景加载接口由后续场景模块设计。
- 建议地址使用稳定的小写语义路径，例如 `characters/hero`、`ui/login/panel`。地址不等于物理路径，不依赖随手拼接文件名。
- Label 表示批次或分类；Group 根据生命周期、共享依赖和构建需要划分，不强制一目录一 Group、一资产一包。
- 本地可启动所需资产优先使用本地内容；远端 Profile、CDN、catalog 更新留待热更新模块。
- 启动场景中的直接引用可以保留；是否纳入 Addressables 应有明确加载需求，不要求所有资产全部 Addressable。
- Group、Label 的最终命名、资源键管理及内容构建流程待有真实配置后确认。

## 7. 多人协作与交付（建议）

- 资产及 `.meta` 成对提交；移动时保留 GUID。场景和 Prefab 改动应明确负责人，冲突优先由相关作者协调并在 Unity 中验证。
- 不提交本机绝对路径、凭据、生成缓存和 IDE 工程文件；第三方内容记录来源、版本、许可证及本地修改。
- 一次变更聚焦一件事。提交信息建议 `feat(resource): ...`、`fix(battle): ...`、`docs(standards): ...`，描述实际结果。
- 合入说明包含目的、影响模块、验证方式、未验证项；不将静态检查或替身测试表述为 Player 验收通过。
- 代码涉及生命周期、异步竞争、失败清理、战斗规则时补充有意义的验证；纯文档修改无需新增运行时测试。
- 变更 Unity、包版本、公共 API、程序集边界或资源地址时说明兼容性与迁移步骤，并同步受影响文档。
- 分支策略、评审人数、CI 必须检查项和 Git LFS 策略待团队实际协作方式确定，不在本轮添加服务端强制规则。

## 8. TODO 与下一次讨论

| 事项 | 后续需要确定 |
| --- | --- |
| 美术规范 | 模型单位与轴向、命名、贴图压缩、材质/Shader、动画、特效、UI、LOD、导入预设及源文件存放 |
| 热更新 | HybridCLR 版本与接入、AOT 边界、代码/资源兼容、构建与回退 |
| 网络 | TCP 协议与分包、权威端、同步频率、断线恢复、安全与状态校正 |
| 性能 | 首发平台、最低设备、帧率、内存、包体和战斗规模预算 |
| 工具 | .editorconfig 已落地；分析器、CI 与 Unity 批量测试待确定 |

已落地 C# 规范、.editorconfig 和资源目录/分包规范 v0.1。资源根目录已调整，示例 Prefab 已归入框架 Samples。当前 checkout 未见实际 Addressables 分组资产；资源目录和分包约定不代表正式分组已配置。场景内部资源及其他模块细则随开发补齐。
