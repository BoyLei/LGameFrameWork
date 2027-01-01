# AI 协作入口

本文件适用于整个仓库。默认使用中文沟通和编写说明。按当前任务读取相关章节，已核实且未变化的内容可复用。

- 工程结构、程序集、启动流程或架构决策见[工程规范草案](Docs/Standards/ProjectConventions.md)。
- C# 编写、修改和评审见 [C# 代码规范](Docs/Standards/CSharpStyle.md) 和 `.editorconfig`。
- 资源目录、Addressables 和分包见[资源目录规范](Docs/Standards/ResourceStructure.md)。
- 模块导航、统一交付契约及增量门禁见 [模块索引](Docs/Engineering/MODULES.md) 与 [模块交付规范](Docs/Engineering/MODULE_DELIVERY.md)。按本次受影响模块读取，不重扫全项目。
- 涉及具体模块时查该模块现有文档。实体、View 与移动从[实体模块交接](Docs/Entities/README.md)定位，资源系统从[资源交接](Docs/ResourceSystem/next-round.md)定位。

## 项目目标与当前范围

- 目标：多人协作开发的中重度 MMO 手游；当前先完成单机玩法与工程基础。
- 战斗使用 C#。未来网络方向为 TCP 状态同步；网络、服务器接入、HybridCLR 热更新及美术细则均为 TODO，未经任务要求不实现。
- 当前资源管理使用 Addressables。它与是否启用热更新是两回事，不因暂缓热更新而替换资源系统。
- CSharpStyle.md 与 ResourceStructure.md 已落地 v0.1；工程总览中的其他建议仍待讨论。本文操作边界用于 AI 协作，不将 TODO 或未确认提案描述为已批准决策。

## 先核实事实

- 版本以 `ProjectSettings/ProjectVersion.txt`、`Packages/manifest.json` 和包锁为准，禁止为满足旧文档而自动改版本。
- 当前编辑器记录为 `2022.3.62f3c1`。旧文档另有 `2022.3.62f1` 目标描述，尚待统一。
- 不假定 HybridCLR、网络、场景管理、对象池或完整启动流程已经接入。
- 资源模块从 `README.md`、`Docs/ResourceSystem/` 和实际实现了解；历史验证记录不等于本次运行结果。
- 查 Stars 参考实现时，先读本机 checkout 的源码和 `Docs/Stars`；新发现的细节按主题补进 `Docs/Stars/README.md`，不先依赖 `FrameWork/Stars` 下的生成分析产物。

## 修改位置与依赖

- `Assets/LGameFramework/Runtime`：与游戏业务无关的通用能力。
- `Assets/Game/Runtime/Features/<Feature>`：具体玩法与业务；启动装配在 `Bootstrap`。
- 新资源遵循 `Docs/Standards/ResourceStructure.md`：Content/Common 为跨模块共享，Content/Modules/<Module> 为模块专属，Content/Worlds 为地图内容；场景文件统一放 Assets/Scenes。旧的 Content 根级类型目录已调整为三个入口，示例 Prefab 位于框架 Samples/ResourceDemo/Prefabs。
- 模块默认按共同生命周期分包；Common 不等于常驻。场景内特效/动画/Prefab 等细则仍为 TODO，不擅自补齐。
- Editor 工具、示例、测试分别放入相应目录与程序集；Runtime 不依赖 UnityEditor。
- 依赖方向：Game / Samples → Framework.Runtime → Addressables；Framework.Runtime 不依赖 Game。
- 不批量搬迁目录、重命名序列化类型、拆分程序集或引入新依赖来顺便“规范化”。先说明迁移影响，按当前任务范围执行。

## Unity 与资源安全

- 移动和重命名 Unity 资产必须同时保留对应 `.meta` 和 GUID；不手改场景、Prefab 或资源中的 GUID 来绕过引用问题。
- 新增 `Assets` 下的文件和文件夹需有对应 `.meta`；不要提交 Library、Temp、Logs、UserSettings 或 IDE 生成产物。
- 保留 Visible Meta Files 与 Force Text 设置。不要覆盖已有的、与本任务无关的工作区修改。
- 业务通过 `AppMain.Instance.Resources` 访问 ResourceManager。Addressables 的底层调用归资源后端和专用编辑器工具。
- 资源 API 与释放在 Unity 主线程执行。每次成功交付都需明确业务所有者及归还时机。普通资源通过 `Release` 归还，Prefab 实例通过 `Recycle` 归还。
- 业务退出时取消尚未交付的请求，并归还已交付资源。请求的 owner 只保护未交付请求。Prefab 句柄由资源服务在确认所有克隆销毁后按缓存规则释放。
- 旧框架示例和测试仍使用 `IResourceService`。其中异步加载结果交给 `scope.Own`，`InstantiateAsync` 的实例通过句柄释放。手动克隆时加载句柄必须覆盖全部克隆的存活期。

## 工作与交付

1. 检查工作区状态，阅读实际文件后说明修改范围；不依据推测声称代码存在或功能通过。
2. 新代码与实质修改区域遵循 CSharpStyle.md 和 .editorconfig；不顺带格式化旧代码或第三方代码。
   新增或修改的工具脚本与 Markdown 文档（含 AGENTS.md）统一使用 UTF-8（无 BOM）、LF 换行，并保留文件末尾换行。交付前检查实际文件字节，不仅依赖编辑器显示。
3. 可运行 `python3 Tools/validate_framework.py` 检查现有静态契约；此脚本不是 Unity 编译或通用架构分析器。架构批准变更后同步更新检查。
4. 资源生命周期可在 Unity EditMode 运行 `ResourceServiceTests`；`Tools/test_resource_lifecycle.py` 使用替身验证，不能替代 Unity、Bundle 或 Player 验收。
5. 交付说明修改文件、验证结果、未验证内容和遗留 TODO；涉及约定变化时同步文档，避免出现多个相互冲突的规则来源。
6. 涉及纯 C# `IRecycle` 时先运行回收检查。只读检查和代码评审用 `python3 Tools/recycle_lint.py --check`。已授权的新增或修改用 `python3 Tools/recycle_lint.py` 补齐安全漏项并重查，核对差异。提交沿用暂存区检查，未通过不得提交。Prefab 实例与 Mono 组件仍由 ResourceManager 管理。详见[回收对象提交检查](Docs/Entities/recycle-lint.md)。

## 沟通约定

- 阿飞和协作助手在语音与文字中都不要说「你等我就好」「等我一下」「不用担心」「不要担心」「很快就好」「马上就好」或类似的安抚、催等套话。直接回答问题；任务未完成时，只说实际进度、已验证的结果或具体阻塞。没有依据时不承诺时间，不重复填充。

## 跨模型交接

- 用户要求换模型或交接持续迭代的模块时，优先更新 `Docs/` 下已有的模块交接，并在交付中给出入口。模块首次需要长期交接时，在对应主题下建立一份入口，从项目 README 链接。
- 交接记录实际源码和基线、已确认契约、当前进度、验证证据与未验证项，以及下一步和待决定的问题。更新同一份文档，普通短任务仍按当次交付说明处理。

用户当前明确指令优先于仓库规范。发现规范冲突时指出具体条款与影响，不擅自扩大任务。
