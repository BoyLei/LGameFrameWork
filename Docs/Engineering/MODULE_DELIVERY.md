# Project3D 模块交付规范 V1

状态：项目级增量规则（2027-01-01）。沿用根 [AGENTS.md](../../AGENTS.md)、[工程规范](../Standards/ProjectConventions.md)、[C# 规范](../Standards/CSharpStyle.md)、[资源规范](../Standards/ResourceStructure.md)及全局 Documentation / Dispatch / ExecutionWorkflow 规范；不在此复制全文或覆盖已确认规则。当前项目版本/依赖以实际文件为准，不因文档升级 Unity、修改业务或批量迁移。

## 1. 总体入口与范围

```mermaid
flowchart TD
    A["AGENTS.md：项目规则"] --> B["MODULES.md：人工导航"]
    B --> C["MODULES.json：模块路径与契约索引"]
    C --> D["相关模块代码、现有文档及测试"]
    D --> E["局部修改与证据"]
    E --> F["增量 CI 及独立复审"]
    F -->|"合格"| G["同一版本交付"]
    F -->|"缺项或错误"| D
```

- 先确认本次任务范围、实际 Git 基线、工作区状态、目标模块及其必要直接依赖；禁止为了修改一处代码而逐次重读、重写全部模块文档。
- [MODULES.md](MODULES.md) 是人类入口；[MODULES.json](MODULES.json) 是 CI/工具映射的唯一事实入口。按真实自研目录归属，新增或移动模块同步更新两者；不把 Vendor、资源复制目录、生成缓存冒充自研运行模块。
- 新模块及重要改动须更新受影响文档/测试；纯格式、注释或不改变契约的修改可说明文档无需变化的理由，不为检查机械改字。
- 旧模块分批补齐：pilot 代表本轮纳入文档契约门禁的试点；legacy 代表已索引但有覆盖缺口，提示并按需求补齐。新自研模块不能以 legacy 逃避准入。不得把仍缺文档/实测/独审的模块描述为完整验收。
- Windows 本地 Starfall 与 Mac 共享提交存在差异；索引须明确双端实见文件和稳定历史证据，不把另一个设备未提交工作或旧快照当当前已验收实现。

## 2. 每个模块最低交付

使用 [MODULE_TEMPLATE.md](MODULE_TEMPLATE.md)；复用已有 Docs 入口、保留历史证据，缺少入口才新建，勿重复生成报告。

1. 导航：职责、边界、实际源码目录、入口、直接依赖、程序集、配置/资源位置；负责人未知写“待指定”。
2. 设计：先图后文。总架构图和关键调用/状态流程图；实际类关系用 Mermaid UML classDiagram（成员/方法签名、必要可见性、类型和真实关系）；复杂模块分层展开，不用模板图充数。架构/流程 flowchart，必要的时序用 sequenceDiagram。
3. 接口契约：实际公开入口、输入输出、调用时机、生命周期、所有权、失败和兼容路径；职责、依赖、扩展点与真实源码一一对应。
4. 扩展：一个可操作的新增/变更例子，涉及哪些文件/配置、依赖如何引入、验收怎么做；涉及 Unity 资源说明真实路径、GUID/Prefab/场景引用和所有权，不破坏原约定。
5. 测试：正常/边界/失败与负控、真实入口/命令、源版本、环境、断言与证据；历史数据标版本，未运行明示。静态检查不等于 Unity 运行、视觉或性能验收。
6. 已知限制、未验证项、下一步与工程决策。区分“当前真实实现”“已确认设计”“待验证推断”“建议”，严禁用不存在的类型、文件、数据补全图。

默认 Markdown 原生 Mermaid，可维护、无额外账号或图像副本；少文字，清晰结构。检查语法与链接，实际预览/放大未核验就明确标注；不伪造。版本/源码证据路径随影响更新；禁止大段复制原始日志、个人身份或本机绝对路径等私密内容。

## 3. 增量验收和协作

- 编码者按根规范与现有最小模块工作流做相关自测；非作者独立核验修改、图/接口是否与真实代码一致、验证证据与缺口。缺项返回原作者修正，保留有效成果。
- 固定检查每次提交/PR 变更运行：Git diff → 影响模块（只展开必要依赖）→ 检查索引、对应文档/测试路径及规则。语义质量和新增模块归属由独立审核把关；缓存相同输入可复用。CI 检查结果只证明自动可判定的条件；禁止宣称它能单独验证文档内容或强制部署已生效。
- 先试点并验证成功/失败/无语义变更三类样例；分支强制、外部 AI 调用与凭据配置另行明确授权。不自动启用 paid API、提交或推送。
- 单任务范围、接收人、允许修改、基线、完成判据、回报和剩余缺口写明；不越权、不并行抢写同一文件。大型任务按实质变更逐步交付，预算卡口提前停止并保存可恢复成果。

## 4. 机器映射契约

```json
{"schemaVersion":1,"modules":[{"id":"example","title":"示例（不是实际模块）","sourcePaths":["Assets/Sample/**"],"docsPaths":["Docs/Sample/README.md"],"testPaths":[],"status":"legacy","dependencies":[]}],"ignoredPaths":[]}
```

索引中的路径一律仓库相对、正斜杠，无绝对路径、无任意上跳；sourcePaths/testPaths 使用 glob 模式，docsPaths 为具体已有入口，dependencies 为模块 ID 列表（仅真实且必要的直接依赖，非完整调用图）。每个真实自研文件有单一所有者，重复归属需修正；未识别自研文件要报告，不静默放过。尚无模块专属测试或正文须标明缺口，不能编造路径。旧历史文档存在不代表当前语义与验收已经审核。

此处规则仅扩充模块交付契约；项目真实版控、发布、资源与代码规范仍以既有文件及用户当前授权为准。

## 5. 可选项目级 Skill 与公开参考

项目级 [project3d-module-documentation](../../.agents/skills/project3d-module-documentation/SKILL.md) 仅作符合上述契约的加载入口，不应另建一套规则。当前未验证各客户端自动发现行为；按根规范链接直接读取也可执行。

以下为 2027-01-01 原始公开仓库的限定范围阅读，借鉴方法而非安装或执行外部 Skill；不复制原文、不引入第三方依赖：

| 来源 | 借鉴 | 不采用 |
| --- | --- | --- |
| [Posit describe-design](https://github.com/posit-dev/skills/blob/main/posit-dev/describe-design/SKILL.md) | 先界定范围，从入口追踪真实调用并建立可复查代码引用；图文结合供人和 Agent 接手。 | 已核实范围的短任务不用再次询问，不全仓探索。 |
| [document-architecture](https://github.com/soderlind/skills/blob/main/skills/document-architecture/SKILL.md) | 检查边界、状态、失败与不变量；典型路径与测试作为证据，分隔现状和建议。 | 不引入全局重构，不为每个模式新增多份空文档。 |
| [DeerFlow code-documentation](https://github.com/bytedance/deer-flow/blob/main/skills/public/code-documentation/SKILL.md) | 依据实际项目规模选择 README、接口与接入指南；用源码、配置、现有文档作输入。 | 不追求通用模板中的徽章、语言示例或完整 API 文档生成量。 |

Unity 官方参考资料单独归档：[Unity 开放项目架构](../References/Official/Unity-OpenProject-Architecture.md)，与第三方 Skill 调研分开。

既有 Stars 参考：原项目 AGENTS.md 以框架/业务/Editor 与工具/资源分层，且将启动依赖清单与真实执行序列区分。Project3D 仅借鉴其层级导航及入口证据核对方式，具体路径、程序集和启动行为以本工程为准，不复制旧业务架构。
