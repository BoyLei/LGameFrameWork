# 全局规范同步工具

入口：[sync_agent_standards.py](sync_agent_standards.py)。用于日常拉取统一规范并同步 Codex、VS Code Copilot、WorkBuddy 的用户级规则，不需要 Unity Editor。

脚本与本说明统一使用 UTF-8（无 BOM）、LF 换行，文件末尾保留一个换行；编辑器配置见工程根目录 `.editorconfig`。

## 仓库与位置

- 远程规范仓库：https://github.com/BoyLei/agent-standards（私有）。
- 默认 Git 地址：`git@github.com:BoyLei/agent-standards.git`。
- 本地规范仓库：`~/agent-standards`；当前 Mac 为 `/Users/dl/agent-standards`。
- 本工具源码属于当前游戏工程；规范正文与安装器属于独立规范仓库。
- 工程的 `Docs/Standards/CSharpStyle.md` 是项目约定，项目明确规则优先。本工具不自动重写该文件。

## 使用

安装 Python 3 与 Git，配置私有仓库 SSH 访问后，在工程根目录运行：

```sh
python3 Tools/sync_agent_standards.py --dry-run
python3 Tools/sync_agent_standards.py
python3 Tools/sync_agent_standards.py --check
```

Windows 将 `python3` 替换为 `py -3`。任意工作目录也可以使用脚本的绝对路径。首次运行缺少规范仓库时会 clone；后续仅允许 main 快进更新。

```sh
python3 Tools/sync_agent_standards.py --repo-dir /path/to/agent-standards --agents codex copilot workbuddy
python3 Tools/sync_agent_standards.py --remote https://github.com/BoyLei/agent-standards.git
python3 Tools/sync_agent_standards.py --agents claude
```

HTTPS 模式需要事先配置 Git 认证；脚本不保存或打印凭据。`--dry-run` 只打印计划，不联网或写入；`--check` 不拉取，只比较本地正文与已安装入口。

## 安装目标

| Agent | 用户级入口 |
| --- | --- |
| Codex（含 VS Code 的 Codex） | `~/.codex/AGENTS.md`；设置 CODEX_HOME 时使用该目录 |
| VS Code Copilot harness | `~/.copilot/copilot-instructions.md` |
| WorkBuddy 的 CodeBuddy 兼容配置 | `~/.codebuddy/CODEBUDDY.md` |
| Claude Code（需显式选择） | `~/.claude/CLAUDE.md` |

不同客户端版本、VS Code Local harness、远程开发与云端环境可能使用其他配置位置。WorkBuddy 官方文档声明兼容用户级 `.codebuddy` 配置；若本机版本未加载，检查其规则设置，不把文件写入成功当成加载成功。

规范只在独立仓库维护。同步脚本默认生成短入口，包含协作约定和实际规范仓库路径。C#、Unity 和工具细节由客户端按任务读取，需保留可读的本地规范仓库。摘要覆盖全部规范正文。安装器保留受管理区块外的内容，变更前备份原文件，不手改生成区块。

无法读取该仓库的客户端，在规范仓库根目录直接运行 `python3 tools/install.py --agent codex --full`，以相同参数加 `--check` 检查。Windows 可用 `py -3`。独立导出用 `python3 tools/install.py --output ./export/AGENTS.md`。本项目同步脚本会切回短入口，持续使用完整模式时请直接调用安装器。

## 失败处理与恢复

- 仓库存在未提交修改、分支不是 main、origin 不匹配或本地领先／分叉时停止。先自行审阅解决，不会自动丢弃或暂存修改。
- 网络／认证错误时不继续安装；安装器错误时返回非零状态。多文件写入不是整体事务，极端 I/O 失败时可能已有部分目标更新；修复后可重复运行。
- 备份在目标文件旁，名称为 `<文件名>.backup-<时间戳>`；需要回退时先保留当前文件，再将选定备份恢复到原路径。
- 规范 Git 回退属于单独维护操作；工具不执行 reset 或强制推送。

## 维护与验收

修改全局规范仓库正文、审阅并提交推送后，运行本工具。工具脚本规范位于规范仓库 `standards/ToolScripts.md`。入口中记录远程来源、本地来源与正文摘要，便于检查版本。

生成后在各客户端新建会话，检查加载来源，并请求包含私有字段、异步方法和条件分支的 C# 示例。检查脚本通过仅代表文件一致；不代表所有模型行为、行内补全或云端任务均已验收。

参考：[Copilot 用户指令](https://code.visualstudio.com/docs/agents/reference/custom-instructions-reference)、[WorkBuddy 配置兼容](https://www.codebuddy.cn/docs/workbuddy/From-Beginner-to-Expert-Guide/Function-Description/Project)、[CodeBuddy 用户记忆](https://www.codebuddy.cn/docs/cli/memory)。
