#!/usr/bin/env python3
"""Exercise the Roslyn check and real commits in a disposable repository."""
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
SOURCE = Path("Assets/Game/Runtime/Fixture.cs")
RULES = Path("Tools/RecycleLint/rules.json")
FRAMEWORK = Path("Assets/LGameFramework/Runtime/Core/IRecycle.cs")
INTERFACE = """namespace LGameFramework.Core
{
    public interface IRecycle { bool IsInUse { get; set; } void OnRecycle(); }
    public class RecycleFactory
    {
        public void Recycle(IRecycle item) { item.IsInUse = false; }
    }
}
"""
IMAGE = """using LGameFramework.Core;
namespace Fixture
{
    public class Lease : IRecycle
    {
        FIELDS
        public bool IsInUse { get; set; }
        public void OnRecycle() {}
        protected virtual void OnRelease()
        {
            BODY
        }
        EXTRA
    }
}
"""


def fixture(body, fields="private int value;", extra=""):
    return IMAGE.replace("FIELDS", fields).replace("BODY", body).replace("EXTRA", extra)


def run(root, *args, expect=0):
    result = subprocess.run(args, cwd=root, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    assert result.returncode == expect, (args, result.returncode, result.stdout)
    return result.stdout


def main():
    with tempfile.TemporaryDirectory(prefix="p3d-recycle-lint-test-") as directory:
        temp = Path(directory)
        tests = temp / "cases"
        for path in (SOURCE, FRAMEWORK):
            (tests / path).parent.mkdir(parents=True, exist_ok=True)
        (tests / FRAMEWORK).write_text(INTERFACE, encoding="utf-8")
        build = temp / "build"
        sdk = shutil.which("dotnet") or "/usr/local/share/dotnet/dotnet"
        run(ROOT, sdk, "build", "Tools/RecycleLint/RecycleLint.csproj", "--artifacts-path", str(build),
            "--verbosity", "quiet", "-p:UseSharedCompilation=false", "-p:NuGetAudit=false")
        dll = build / "bin/RecycleLint/debug/RecycleLint.dll"
        config = temp / "rules.json"
        shutil.copy2(ROOT / RULES, config)
        scanner = [sdk, str(dll), str(tests), str(config)]
        good = [
            fixture("value = default;"),
            fixture("if (IsInUse) { value = 0; return; } else { value = 0; }"),
            fixture("try { if (IsInUse) { return; } } finally { value = 0; }"),
            fixture("Reset();", extra="private void Reset() { value = 0; }"),
            fixture("buffer.Clear();", "private readonly System.Collections.Generic.List<int> buffer = new();"),
            fixture("value = 0;", extra="public class Child : Lease { protected override void OnRelease() { base.OnRelease(); } }"),
        ]
        bad = [
            fixture("if (IsInUse) { return; } value = 0;"),
            fixture("if (IsInUse) { value = 0; }"),
            fixture("value = 0; value = 2;"),
            fixture("System.Action callback = () => { value = 0; };"),
            fixture("other.value = 0;", extra="private static Lease other;"),
            fixture("value = 0;", extra="public class Child : Lease { protected override void OnRelease() {} }"),
            fixture("", "private System.IDisposable handle;"),
            fixture("", "private event System.Action Changed;"),
            fixture("").replace("public void OnRecycle() {}", "public void OnRecycle() { value = 0; }"),
            fixture("", "private int value;").replace("protected virtual void OnRelease()", "protected virtual void Release()"),
            fixture("await System.Threading.Tasks.Task.Yield(); value = 0;")
                .replace("protected virtual void OnRelease()", "protected virtual async void OnRelease()"),
        ]
        for case in good:
            (tests / SOURCE).write_text(case, encoding="utf-8")
            run(tests, *scanner)
        for case in bad:
            (tests / SOURCE).write_text(case, encoding="utf-8")
            output = run(tests, *scanner, expect=1)
            assert "P3D001" in output, output
        missing = fixture("")
        (tests / SOURCE).write_text(missing, encoding="utf-8")
        run(tests, *scanner, "--fix")
        assert "this.value = default;" in (tests / SOURCE).read_text(encoding="utf-8")
        run(tests, *scanner)
        print("Roslyn fixtures: 6 passing, 11 rejected, safe repair passes recheck.", flush=True)

        (tests / SOURCE).write_text(missing, encoding="utf-8")
        rules = json.loads(config.read_text(encoding="utf-8"))
        settings = rules["rules"]["onRelease"]
        settings["autoFix"] = False
        config.write_text(json.dumps(rules), encoding="utf-8")
        run(tests, *scanner, "--fix", expect=1)
        assert missing == (tests / SOURCE).read_text(encoding="utf-8")
        settings["enabled"] = False
        config.write_text(json.dumps(rules), encoding="utf-8")
        output = run(tests, *scanner, "--fix")
        assert "未执行" in output
        assert missing == (tests / SOURCE).read_text(encoding="utf-8")
        settings["enabled"] = True
        rules["enabled"] = False
        config.write_text(json.dumps(rules), encoding="utf-8")
        assert "总开关已关闭" in run(tests, *scanner, "--fix")
        assert missing == (tests / SOURCE).read_text(encoding="utf-8")

        rules["enabled"] = True
        settings["autoFix"] = True
        settings["exemptions"]["Fixture.Lease"] = {"reason": "test fixture", "skipMembers": ["keepAcrossLoans"]}
        discovered = fixture("", "private int newState; private int keepAcrossLoans; private static int globalCounter;")
        (tests / SOURCE).write_text(discovered, encoding="utf-8")
        config.write_text(json.dumps(rules), encoding="utf-8")
        listing = json.loads(run(tests, *scanner, "--list-members"))
        members = {item["name"]: item for item in listing["members"]}
        assert members["newState"]["skipReason"] is None
        assert members["keepAcrossLoans"]["skipReason"] == "test fixture"
        assert "globalCounter" not in members
        assert "newState" in run(tests, *scanner, expect=1)
        assert discovered == (tests / SOURCE).read_text(encoding="utf-8")
        print("Global switch and automatic inventory verified, including existing exemptions.", flush=True)

        rules["rules"]["onRecycel"] = {"enabled": True}
        config.write_text(json.dumps(rules), encoding="utf-8")
        assert "配置错误" in run(tests, *scanner, expect=2)
        print("Configuration: disable, check-only, and unknown-rule rejection verified.", flush=True)

        (tests / SOURCE).write_text(good[0], encoding="utf-8")
        shutil.copytree(ROOT / "Tools/RecycleLint", tests / "Tools/RecycleLint")
        shutil.copytree(ROOT / "Tools/git-hooks", tests / "Tools/git-hooks")
        shutil.copy2(ROOT / "Tools/recycle_lint.py", tests / "Tools/recycle_lint.py")
        run(tests, "git", "init", "-q")
        run(tests, "git", "config", "user.name", "Lint Test")
        run(tests, "git", "config", "user.email", "lint@example.invalid")
        run(tests, "git", "add", str(SOURCE), str(FRAMEWORK), str(RULES))
        run(tests, "git", "commit", "-qm", "fixture baseline")
        run(tests, "git", "config", "core.hooksPath", "Tools/git-hooks")

        (tests / SOURCE).write_text(missing, encoding="utf-8")
        run(tests, "git", "add", str(SOURCE))
        preview = run(tests, "python3", "Tools/recycle_lint.py", "--staged", "--check", expect=1)
        assert "P3D001" in preview
        assert missing == (tests / SOURCE).read_text(encoding="utf-8")
        assert missing == run(tests, "git", "show", ":" + SOURCE.as_posix())
        run(tests, "git", "commit", "-qm", "repair scalar")
        committed = run(tests, "git", "show", "HEAD:" + SOURCE.as_posix())
        assert "this.value = default;" in committed, committed

        # An unstaged configuration change cannot disable the staged gate.
        rules["rules"].pop("onRecycel")
        rules["enabled"] = False
        (tests / RULES).write_text(json.dumps(rules), encoding="utf-8")
        (tests / SOURCE).write_text(missing, encoding="utf-8")
        run(tests, "git", "add", str(SOURCE))
        assert "P3D001" in run(tests, "python3", "Tools/recycle_lint.py", "--staged", "--check", expect=1)
        shutil.copy2(ROOT / RULES, tests / RULES)
        print("Git gate reads the staged configuration, not unstaged switches.", flush=True)

        reference = bad[6]
        (tests / SOURCE).write_text(reference, encoding="utf-8")
        run(tests, "git", "add", str(SOURCE))
        output = run(tests, "git", "commit", "-qm", "must reject resource", expect=1)
        assert "P3D001" in output
        assert reference == (tests / SOURCE).read_text(encoding="utf-8")

        (tests / SOURCE).write_text(missing, encoding="utf-8")
        run(tests, "git", "add", str(SOURCE))
        partial = missing + "// not staged\n"
        (tests / SOURCE).write_text(partial, encoding="utf-8")
        output = run(tests, "git", "commit", "-qm", "must preserve unstaged", expect=1)
        assert "未暂存" in output
        assert partial == (tests / SOURCE).read_text(encoding="utf-8")
        assert missing == run(tests, "git", "show", ":" + SOURCE.as_posix())
        print("Real Git integration: read-only preview, fixed and committed, rejected resource, preserved partial staging.")
        (tests / SOURCE).write_text(missing, encoding="utf-8")
        run(tests, "python3", "Tools/recycle_lint.py")
        assert "this.value = default;" in (tests / SOURCE).read_text(encoding="utf-8")
        assert missing == run(tests, "git", "show", ":" + SOURCE.as_posix())
        print("Default manual command repairs the working file without staging it.")
        production = temp / "production"
        for scope in ("Assets/Game/Runtime", "Assets/LGameFramework/Runtime",
                      "Assets/LGameFramework/AddressableResources-Source/Runtime"):
            for original in (ROOT / scope).rglob("*.cs"):
                copy = production / original.relative_to(ROOT)
                copy.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(original, copy)
        actual = [sdk, str(dll), str(production), str(ROOT / RULES)]
        run(production, *actual)
        mutations = [
            ("Assets/Game/Runtime/Features/Entities/Entity.cs", "EntityId = 0;", "Entity.EntityId"),
            ("Assets/Game/Runtime/Features/Entities/Entity.cs", "Position = default;", "Entity.Position"),
            ("Assets/Game/Runtime/Features/Entities/Entity.cs", "IsEnded = true;", "Entity.IsEnded"),
            ("Assets/Game/Runtime/Features/Views/ViewObject.cs", "Owner = null;", "ViewObject.Owner"),
            ("Assets/Game/Runtime/Features/Views/ViewObject.cs", "IsEnded = true;", "ViewObject.IsEnded"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = false;", "IsInUse"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "onReady = null;", "PrefabResourceUsage.onReady"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "                view = null;", "PrefabResourceUsage.view"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "                instance = default;", "PrefabResourceUsage.instance"),
            ("Assets/LGameFramework/AddressableResources-Source/Runtime/PrefabRecord.cs", "Address = null;", "PrefabRecord.Address"),
        ]
        for relative, reset, member in mutations:
            path = production / relative
            original = path.read_text(encoding="utf-8")
            assert original.count(reset) == 1, (relative, reset)
            mutated = original.replace(reset, "/* cleanup removed by test */")
            path.write_text(mutated, encoding="utf-8")
            selection = temp / "selected"
            selection.write_bytes(relative.encode() + b"\0")
            denied = run(production, *actual, str(selection), "--fix", expect=1)
            assert "P3D001" in denied and member in denied, denied
            assert path.read_text(encoding="utf-8") == mutated
            path.write_text(original, encoding="utf-8")
        print(f"Actual cleanup paths: {len(mutations)} targeted omissions caught without changing source.", flush=True)



if __name__ == "__main__":
    main()
