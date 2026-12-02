#!/usr/bin/env python3
"""拉取统一规范并安装到用户级 Agent 入口（Mac / Windows，Python 3）。

用途：更新全局 C#、Unity 和工具脚本规范；不修改游戏代码或项目规范。
远程仓库：https://github.com/BoyLei/agent-standards（私有，需 Git 访问权限）
Git 地址：git@github.com:BoyLei/agent-standards.git
本地仓库：默认 ~/agent-standards；当前 Mac 为 /Users/dl/agent-standards。
运行：python3 Tools/sync_agent_standards.py
Windows：py -3 Tools/sync_agent_standards.py
预览：python3 Tools/sync_agent_standards.py --dry-run
检查已安装内容（不联网）：python3 Tools/sync_agent_standards.py --check
自定义：--repo-dir <目录> --agents codex copilot workbuddy [claude]
依赖：Python 3、Git，已配置 GitHub SSH 认证；HTTPS 可用 --remote 切换。
副作用：首次 clone 或快进 main，运行规范仓库 tools/install.py 写入用户配置。
个人指令由安装器保留并备份；仓库有未提交改动、分支错误或分叉时停止，
不 stash、不 reset。安装阶段失败会返回非零状态；已写入入口可用备份恢复。
更新后新建 Agent 会话验证；安装检查不等于客户端加载或模型行为验收。
完整说明：Tools/AgentStandards.md。维护此工具时同步更新说明。
"""

import argparse
from pathlib import Path
import shutil
import subprocess
import sys


REMOTE = "git@github.com:BoyLei/agent-standards.git"
ALLOWED_REMOTES = {REMOTE, "https://github.com/BoyLei/agent-standards.git",
                   "https://github.com/BoyLei/agent-standards"}


def run(args, cwd=None):
    return subprocess.run(args, cwd=cwd, check=True, text=True,
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE).stdout.strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--repo-dir", type=Path, default=Path.home() / "agent-standards")
    parser.add_argument("--remote", choices=sorted(ALLOWED_REMOTES), default=REMOTE)
    parser.add_argument("--agents", nargs="+", choices=("codex", "copilot", "workbuddy", "claude"),
                        default=["codex", "copilot", "workbuddy"])
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--dry-run", action="store_true")
    mode.add_argument("--check", action="store_true")
    args = parser.parse_args()
    repo = args.repo_dir.expanduser().absolute()
    print("用途：同步全局规范到 Agent 用户级入口", flush=True)
    print("远程仓库：https://github.com/BoyLei/agent-standards", flush=True)
    print("本地仓库：" + str(repo), flush=True)
    print("目标 Agent：" + ", ".join(args.agents), flush=True)
    if args.dry_run:
        print("计划：检查本地仓库 → clone 或快进 origin/main → 运行 tools/install.py → 检查入口。")
        print("未联网、未写入。使用 --help 查看依赖、用途和维护信息。")
        return 0
    if not args.check:
        if not shutil.which("git"):
            raise RuntimeError("未找到 Git，请安装后重试。")
        if not repo.exists():
            run(["git", "clone", "--branch", "main", args.remote, str(repo)])
        else:
            if run(["git", "rev-parse", "--show-toplevel"], repo) != str(repo.resolve()):
                raise RuntimeError("目标目录不是规范仓库根目录。")
            if run(["git", "remote", "get-url", "origin"], repo) not in ALLOWED_REMOTES:
                raise RuntimeError("origin 不是预期规范仓库，未拉取或安装。")
            if run(["git", "status", "--porcelain"], repo):
                raise RuntimeError("规范仓库有未提交修改，请先审阅并提交或自行处理，再运行同步。")
            if run(["git", "branch", "--show-current"], repo) != "main":
                raise RuntimeError("规范仓库不在 main 分支，请自行确认后切换。")
            run(["git", "fetch", "origin", "main"], repo)
            # Pull 的前置检查：拒绝本地领先或分叉，确保安装的是远程 main。
            run(["git", "merge-base", "--is-ancestor", "HEAD", "origin/main"], repo)
            run(["git", "merge", "--ff-only", "origin/main"], repo)
    installer = repo / "tools" / "install.py"
    if not installer.is_file():
        raise RuntimeError("未找到规范安装脚本：" + str(installer))
    command = [sys.executable, str(installer), "--agent"] + args.agents
    if args.check:
        command.append("--check")
    subprocess.run(command, check=True)
    if not args.check:
        subprocess.run(command + ["--check"], check=True)
    print("完成。请新建会话确认客户端实际加载。", flush=True)
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (RuntimeError, OSError, subprocess.CalledProcessError) as error:
        print("同步失败：" + str(error), file=sys.stderr)
        if isinstance(error, subprocess.CalledProcessError) and error.stderr:
            print(error.stderr.strip(), file=sys.stderr)
        sys.exit(1)
