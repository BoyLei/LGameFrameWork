#!/usr/bin/env python3
"""Check Project3D pooled state with SDK Roslyn; see Docs/Entities/recycle-lint.md."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "Tools/RecycleLint/RecycleLint.csproj"
RULES = "Tools/RecycleLint/rules.json"
SCOPES = ("Assets/Game/Runtime/", "Assets/LGameFramework/Runtime/",
          "Assets/LGameFramework/AddressableResources-Source/Runtime/",
          "Assets/LGameFramework/Tests/EditMode/", "Assets/Game/Tests/EditMode/",
          "Assets/Game/Tests/PlayMode/")  # 友元程序集只检查状态写入。


def git(*args, stdin=None):
    return subprocess.check_output(["git", *args], cwd=ROOT, input=stdin)


def names(raw):
    return [os.fsdecode(name) for name in raw.split(b"\0") if name]


def relevant(path):
    return path.startswith(SCOPES) and path.endswith(".cs")


def build(temp, list_members=False):
    dotnet = shutil.which("dotnet")
    if not dotnet:
        for path in (Path.home() / ".dotnet/dotnet", Path("/usr/local/share/dotnet/dotnet"),
                     Path("/opt/homebrew/bin/dotnet")):
            if path.is_file():
                dotnet = str(path)
                break
    if not dotnet:
        raise SystemExit("RecycleLint 需要 .NET 10 SDK；未检查，拒绝通过。")
    out = temp / "build"
    subprocess.run([dotnet, "build", str(PROJECT), "--artifacts-path", str(out), "--nologo",
                    "--verbosity", "quiet", "-p:UseSharedCompilation=false", "-p:NuGetAudit=false"],
                   cwd=ROOT, check=True, stdout=sys.stderr if list_members else None)
    return [dotnet, str(out / "bin/RecycleLint/debug/RecycleLint.dll")]


def run(staged, fix, source_root=None, list_members=False):
    with tempfile.TemporaryDirectory(prefix="p3d-recycle-lint-") as directory:
        temp = Path(directory)
        snapshot = source_root or ROOT
        config = ROOT / RULES
        originals = {}
        full_snapshot = False
        if staged:
            if git("ls-files", "-u", "-z"):
                raise SystemExit("暂存区有未解决的冲突，无法检查。")
            staged_paths = names(git("diff", "--cached", "--name-only", "--no-renames",
                                      "-z", "--diff-filter=ACDMRT"))
            changed = [path for path in staged_paths if relevant(path)]
            rules_changed = RULES in staged_paths
            if not changed and not rules_changed:
                print("RecycleLint: 暂存区没有受检查的 C# 或规则配置变更。")
                return 0
            rules_in_index = bool(git("ls-files", "-z", "--", RULES))
            if rules_in_index:
                config = temp / "rules.json"
                config.write_bytes(git("show", ":" + RULES))
            elif rules_changed:
                raise SystemExit("规则配置在暂存区被删除；拒绝提交。")
            snapshot = temp / "index"
            snapshot.mkdir()
            paths = [path for path in names(git("ls-files", "-z", "--", *SCOPES)) if relevant(path)]
            if not paths:
                raise SystemExit("暂存区中无可用 C# 文件。")
            # checkout-index reads the real index (including an alternate GIT_INDEX_FILE).
            git("checkout-index", "-z", "--stdin", "--prefix=" + str(snapshot) + "/",
                stdin=b"".join(os.fsencode(path) + b"\0" for path in paths))
            for path in paths:
                if (snapshot / path).is_symlink():
                    raise SystemExit(f"拒绝分析链接文件：{path}")
            # Rule changes and deletions can affect other files; check the full snapshot without auto-fixing it.
            full_snapshot = rules_changed or any(not (snapshot / path).is_file() for path in changed)
            if not full_snapshot:
                selection = temp / "changed"
                selection.write_bytes(b"".join(os.fsencode(path) + b"\0" for path in changed))
            if fix:
                originals = {path: (snapshot / path).read_bytes() for path in changed if (snapshot / path).is_file()}

        command = build(temp, list_members) + [str(snapshot), str(config)]
        if list_members:
            return subprocess.run([*command, "--list-members"], cwd=ROOT).returncode
        if staged and not full_snapshot:
            command.append(str(selection))
        if fix and not full_snapshot:
            result = subprocess.run([*command, "--fix"], cwd=ROOT).returncode
            if result:
                return result

        result = subprocess.run(command, cwd=ROOT).returncode
        if result or not staged or not fix:
            return result

        updates = {path: (snapshot / path).read_bytes() for path, before in originals.items()
                   if (snapshot / path).read_bytes() != before}
        if not updates:
            return 0

        # Never mix an unstaged edit into a commit or overwrite partially staged files.
        for path in updates:
            work = ROOT / path
            if (work.is_symlink() or not work.is_file() or
                    work.read_bytes() != originals[path] or git("show", ":" + path) != originals[path]):
                raise SystemExit(f"{path} 有未暂存改动或暂存区已变化；未写任何修复。"
                                 "请先审阅修改，再运行 lint 修复并选择性暂存。")

        for path, after in updates.items():
            print(f"RecycleLint: 自动补齐并暂存 {path}")
            (ROOT / path).write_bytes(after)
        git("add", "--", *updates)
        for path, after in updates.items():
            if git("show", ":" + path) != after:
                raise SystemExit(f"{path} 暂存内容与校验版本不一致；暂未提交。")
        return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--staged", action="store_true", help="只校验 Git 暂存快照")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true", help="只检查，不写回；默认安全补齐后重查")
    mode.add_argument("--fix", action="store_true", help="显式选择自动补齐（默认）")
    mode.add_argument("--list-members", action="store_true", help="自动从源码生成成员清单 JSON，不修改文件")
    parser.add_argument("--source-root", type=Path, help=argparse.SUPPRESS)
    args = parser.parse_args()
    if args.list_members and args.staged:
        parser.error("--list-members 查看当前源码，不可与 --staged 并用")
    if args.source_root and args.staged:
        parser.error("--source-root 不可与 --staged 并用")
    if args.staged:
        # Git may provide a cwd-relative index to a hook.
        os.chdir(ROOT)
    return run(args.staged, not args.check, args.source_root, args.list_members)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (subprocess.CalledProcessError, OSError) as error:
        raise SystemExit(f"RecycleLint 未完成：{error}") from error
