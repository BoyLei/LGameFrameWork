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
    public interface IRecycle
    {
        bool IsInUse { get; }
        void OnRecycle();
    }
    public abstract class Recyclable : IRecycle
    {
        public bool IsInUse { get; internal set; }
        void IRecycle.OnRecycle() => OnRecycle();
        protected abstract void OnRecycle();
    }
    public interface IFactoryObject : IRecycle
    {
        bool IsEnded { get; }
    }
    public abstract class FactoryObject : Recyclable, IFactoryObject
    {
        public bool IsEnded { get; internal set; }
        protected internal abstract void ReleaseInFactory();
        protected sealed override void OnRecycle() {}
    }
    public abstract class FactoryBase<TObject> where TObject : FactoryObject
    {
        protected T Borrow<T>() where T : TObject, new() { var item = new T(); item.IsEnded = false; return item; }
        protected void ReleaseObject(TObject item) { item.IsEnded = true; item.ReleaseInFactory(); new RecycleFactory().Recycle(item); }
    }
    public sealed class RecycleFactory
    {
        private readonly System.Collections.Generic.Queue<IRecycle> pending = new();
        internal T Borrow<T>() where T : Recyclable, new() { var item = new T(); item.IsInUse = true; return item; }
        public void Recycle(Recyclable item) { Submit(item); }
        internal void Recycle(FactoryObject item) { Submit(item); }
        private void Submit(Recyclable item) { item.IsInUse = false; pending.Enqueue(item); }
    }
}
"""
IMAGE = """using LGameFramework.Core;
namespace Fixture
{
    public class Lease : Recyclable
    {
        FIELDS
        protected override void OnRecycle() {}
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
        (tests / SOURCE).write_text(fixture("value = 0;", extra="""
public sealed class WrongFactory : FactoryBase<FactoryObject>
{
    public void Wrong(RecycleFactory pool, FactoryObject obj) => pool.Recycle(obj);
    public void AlsoWrong(RecycleFactory pool, FactoryObject obj) => pool?.Recycle(obj);
    public System.Action<FactoryObject> Escape(RecycleFactory pool) => pool.Recycle;
    public void Ordinary(RecycleFactory pool, Recyclable obj) => pool.Recycle(obj);
}
"""), encoding="utf-8")
        violations = run(tests, *scanner, expect=1)
        assert violations.count("error P3D004:") == 3, violations
        good = [
            fixture("value = default;"),
            fixture("if (IsInUse) { value = 0; return; } else { value = 0; }"),
            fixture("try { if (IsInUse) { return; } } finally { value = 0; }"),
            fixture("Reset();", extra="private void Reset() { value = 0; }"),
            fixture("buffer.Clear();", "private readonly System.Collections.Generic.List<int> buffer = new();"),
            fixture("value = 0;", extra="public class Child : Lease { protected override void OnRelease() { base.OnRelease(); } }"),
            fixture("value = 0;", extra="public class Child : Lease { protected override void OnRelease() {} }"),
        ]
        bad = [
            fixture("if (IsInUse) { return; } value = 0;"),
            fixture("if (IsInUse) { value = 0; }"),
            fixture("value = 0; value = 2;"),
            fixture("System.Action callback = () => { value = 0; };"),
            fixture("other.value = 0;", extra="private static Lease other;"),
            fixture("", "private System.IDisposable handle;"),
            fixture("", "private event System.Action Changed;"),
            fixture("").replace("protected override void OnRecycle() {}", "protected override void OnRecycle() { value = 0; }"),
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
        own_members = (
            ("value = 0;", "", "Fixture.Lease.Child.childState", "Fixture.Lease.value"),
            ("", "childState = 0;", "Fixture.Lease.value", "Fixture.Lease.Child.childState"),
        )
        for parent_cleanup, child_cleanup, reported, excluded in own_members:
            snippet = (
                "public class Child : Lease { private int childState; protected override void OnRelease() { "
                + child_cleanup + " } }"
            )
            sample = fixture(parent_cleanup, extra=snippet)
            (tests / SOURCE).write_text(sample, encoding="utf-8")
            diagnostic = run(tests, *scanner, expect=1)
            assert reported in diagnostic and excluded not in diagnostic, diagnostic
            members = json.loads(run(tests, *scanner, "--list-members"))["members"]
            assert [(item["type"], item["declaredBy"]) for item in members if item["name"] == "value"] == [
                ("Fixture.Lease", "Fixture.Lease")
            ]
            assert [(item["type"], item["declaredBy"]) for item in members if item["name"] == "childState"] == [
                ("Fixture.Lease.Child", "Fixture.Lease.Child")
            ]
        print("Declaring-type ownership: parent and child omissions diagnosed separately, including the inventory.", flush=True)
        # Use real framework paths: the writer can be a subclass, an unrelated helper or even
        # another type named RecycleFactory. Ref/out and ++ are also rejected by the C# compiler.
        writer = tests / "Assets/LGameFramework/Runtime/Other.cs"
        valid = """using LGameFramework.Core;
namespace Other
{
    public sealed class RecycleFactory
    {
        public bool IsInUse { get; set; }
        public void Apply(Recyclable item) { IsInUse = item.IsInUse; }
    }
    public class Probe : Recyclable
    {
        protected override void OnRecycle() {}
        public bool Read() => IsInUse;
    }
}
"""
        (tests / SOURCE).write_text(good[0], encoding="utf-8")
        writer.write_text(valid, encoding="utf-8")
        run(tests, *scanner)
        attempts = [
            "IsInUse = false;", "this.IsInUse ^= true;", "base.IsInUse |= true;",
            "var other = this; other.IsInUse &= false;", "(this.IsInUse, _) = (false, true);",
            "var copy = new Probe { IsInUse = true };", "void Change() { IsInUse = true; }",
            "System.Action change = () => this.IsInUse = true;", "this.IsInUse++;", "--IsInUse;",
            "void Change(ref bool flag) {} Change(ref IsInUse);",
            "void Change(out bool flag) { flag = false; } Change(out this.IsInUse);",
            "ref bool alias = ref IsInUse;",
        ]
        invalid = [valid.replace("override void OnRecycle() {}", "override void OnRecycle() { " + body + " }")
                   for body in attempts]
        outsider = valid.replace("IsInUse = item.IsInUse;", "item.IsInUse = true;")
        invalid.extend([outsider, outsider.replace("class RecycleFactory", "class OtherWriter")])
        for attempt in invalid:
            writer.write_text(attempt, encoding="utf-8")
            denied = run(tests, *scanner, "--fix", expect=1)
            assert "P3D002" in denied and "Other.cs" in denied, (attempt, denied)
            assert writer.read_text(encoding="utf-8") == attempt
        writer.unlink()
        states = json.loads(run(tests, *scanner, "--list-members"))["members"]
        assert [x["declaredBy"] for x in states if x["name"] == "IsInUse"] == ["LGameFramework.Core.Recyclable"]
        assert [x["declaredBy"] for x in states if x["name"] == "IsEnded"] == ["LGameFramework.Core.FactoryObject"]
        print(f"Borrow-state writes: {len(invalid)} attempts rejected, reads and unrelated symbols accepted.", flush=True)
        business = """using LGameFramework.Core;
namespace Other
{
    public class FactoryBase<T>
    {
        public bool IsEnded { get; set; }
        public void Apply(FactoryObject item) { IsEnded = item.IsEnded; }
    }
    public class Probe : FactoryObject
    {
        protected internal override void ReleaseInFactory() {}
        public bool Read() => IsEnded;
    }
}
"""
        writer.write_text(business, encoding="utf-8")
        run(tests, *scanner)
        forbidden = [business.replace("ReleaseInFactory() {}", "ReleaseInFactory() { "
                     + body.replace("IsInUse", "IsEnded") + " }") for body in attempts]
        forbidden.append(business.replace("IsEnded = item.IsEnded;", "item.IsEnded = true;"))
        for attempt in forbidden:
            writer.write_text(attempt, encoding="utf-8")
            output = run(tests, *scanner, "--fix", expect=1)
            assert "P3D002" in output and "IsEnded" in output and "Other.cs" in output, (attempt, output)
            assert writer.read_text(encoding="utf-8") == attempt
        writer.unlink()
        print(f"Business state: {len(forbidden)} writes rejected, unrelated symbols accepted.", flush=True)
        missing = fixture("")
        (tests / SOURCE).write_text(missing, encoding="utf-8")
        run(tests, *scanner, "--fix")
        assert "this.value = default;" in (tests / SOURCE).read_text(encoding="utf-8")
        run(tests, *scanner)
        print("Roslyn fixtures: 7 passing, 10 rejected, safe repair passes recheck.", flush=True)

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

        # A friend assembly is checked for writes even when no pooled type is staged.
        friend = Path("Assets/LGameFramework/Tests/EditMode/Friend.cs")
        (tests / friend).parent.mkdir(parents=True)
        (tests / friend).write_text(outsider, encoding="utf-8")
        run(tests, "git", "add", str(friend))
        (tests / friend).write_text(valid, encoding="utf-8")
        denied = run(tests, "git", "commit", "-qm", "deny staged friend write", expect=1)
        assert "P3D002" in denied and "Friend.cs" in denied, denied
        assert run(tests, "git", "show", ":" + friend.as_posix()) == outsider
        assert (tests / friend).read_text(encoding="utf-8") == valid
        run(tests, "git", "add", str(friend))
        run(tests, "git", "commit", "-qm", "allow harmless friend read")
        for mode in ("EditMode", "PlayMode"):
            friend = Path(f"Assets/Game/Tests/{mode}/GameFriend.cs")
            (tests / friend).parent.mkdir(parents=True)
            violation = "#if UNITY_EDITOR\n" + forbidden[-1] + "#endif\n"
            (tests / friend).write_text(violation, encoding="utf-8")
            run(tests, "git", "add", str(friend))
            denied = run(tests, "git", "commit", "-qm", "deny game friend write", expect=1)
            assert "P3D002" in denied and "GameFriend.cs" in denied and "IsEnded" in denied, denied
            run(tests, "git", "restore", "--staged", str(friend))
            (tests / friend).unlink()
        print("Three friend assemblies: staged violations blocked; harmless reads accepted.", flush=True)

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
        # 在真实运行时代码旁构造 Entity 子类，保持 UnityEngine.Vector3 无引用的真实分析环境。
        probe = production / "Assets/Game/Runtime/HookProbe.cs"
        hook_source = """using LGame.Game.Entities;
using LGameFramework.Core;
using UnityEngine;
namespace Fixture
{
    public class Config
    {
        public T Create<T>(long id, Vector3 position) where T : new() => new T();
    }
    public class HookProbe : Entity
    {
        private static EntityFactory factory;
        private static EntitySession session;
        private static Config config;
        private static IFactory<Entity> contract;
        protected override void OnCreate() { START }
        protected override void OnRelease() { END }
        private void First() { Second(); }
        private void Second() { if (IsEnded) First(); factory.Create<HookProbe>(EntityId, Position); }
        private void Deferred() { session.Create<HookProbe>(42, Vector3.zero); }
    }
    public class Unrelated
    {
        public void OnRelease(EntitySession session) { session.Create<HookProbe>(5, Vector3.zero); }
    }
}
"""
        safe = hook_source.replace("START", "config.Create<Config>(EntityId, Position);").replace(
            "END", "session.TryGet(EntityId, out _);")
        probe.write_text(safe, encoding="utf-8")
        run(production, *actual, "--fix")
        assert probe.read_text(encoding="utf-8") == safe
        entity_source = production / "Assets/Game/Runtime/Features/Entities/Entity.cs"
        original_entity = entity_source.read_text(encoding="utf-8")
        hook = "protected virtual void OnCreate()\n        {"
        assert original_entity.count(hook) == 1
        entity_source.write_text(original_entity.replace(hook, hook +
            " new EntityFactory(RecycleFactory.Instance).Create<Fixture.HookProbe>(42, Position);"), encoding="utf-8")
        denied = run(production, *actual, expect=1)
        assert "P3D003" in denied and "Entity.cs" in denied, denied
        entity_source.write_text(original_entity, encoding="utf-8")
        calls = [
            ("factory.Create<HookProbe>(EntityId, Position);", ""),
            ("", "session.Create<HookProbe>(2, Vector3.zero);"),
            ("", "factory.Create<HookProbe>(entityId: EntityId, position: Position);"),
            ("contract.Create<HookProbe>();", ""),
            ("", "First();"),
            ("void Spawn() => session.Create<HookProbe>(5, Position); Spawn();", ""),
            ("", "session?.Create<HookProbe>(10, default);"),
        ]
        selection = temp / "hook-selected"
        selection.write_bytes(b"Assets/Game/Runtime/HookProbe.cs\0")
        for start, end in calls:
            attempt = hook_source.replace("START", start).replace("END", end)
            probe.write_text(attempt, encoding="utf-8")
            denied = run(production, *actual, str(selection), "--fix", expect=1)
            assert denied.count("P3D003") == 1 and "HookProbe.cs" in denied, (start, end, denied)
            assert probe.read_text(encoding="utf-8") == attempt
        settings = json.loads((ROOT / RULES).read_text(encoding="utf-8"))
        settings["rules"]["onRelease"]["enabled"] = False
        config.write_text(json.dumps(settings), encoding="utf-8")
        assert "P3D003" in run(production, *actual[:-1], str(config), expect=1)
        settings["rules"]["entityHookCreation"]["enabled"] = False
        settings["rules"]["onRelease"]["enabled"] = True
        config.write_text(json.dumps(settings), encoding="utf-8")
        run(production, *actual[:-1], str(config))
        # 真实 hook 必须分析 Git 暂存快照，工作区已修复不能掩盖仍然违规的提交。
        shutil.copytree(ROOT / "Tools/RecycleLint", production / "Tools/RecycleLint")
        shutil.copytree(ROOT / "Tools/git-hooks", production / "Tools/git-hooks")
        shutil.copy2(ROOT / "Tools/recycle_lint.py", production / "Tools/recycle_lint.py")
        run(production, "git", "init", "-q")
        run(production, "git", "config", "user.name", "Lint Test")
        run(production, "git", "config", "user.email", "lint@example.invalid")
        run(production, "git", "config", "core.hooksPath", "Tools/git-hooks")
        run(production, "git", "add", "Assets", str(RULES))
        probe.write_text(safe, encoding="utf-8")
        denied = run(production, "git", "commit", "-qm", "reject hook creation", expect=1)
        assert "P3D003" in denied and "HookProbe.cs" in denied, denied
        assert probe.read_text(encoding="utf-8") == safe
        probe.unlink()
        print(f"Entity hooks: {len(calls) + 1} creation paths rejected; queries, unrelated helpers and switches verified.",
              flush=True)

        mutations = [
            ("Assets/Game/Runtime/Features/Entities/Entity.cs", "EntityId = 0;", "Entity.EntityId"),
            ("Assets/Game/Runtime/Features/Entities/Entity.cs", "Position = default;", "Entity.Position"),
            ("Assets/LGameFramework/Runtime/Core/FactoryBase.cs", "item.IsEnded = true;", "FactoryObject.IsEnded"),
            ("Assets/LGameFramework/Runtime/Core/FactoryBase.cs", "item.IsEnded = true;", "FactoryObject.IsEnded",
                "item.IsEnded = false;"),
            ("Assets/LGameFramework/Runtime/Core/FactoryBase.cs", "item.IsEnded = true;", "FactoryObject.IsEnded",
                "if (item.IsInUse) item.IsEnded = true;"),
            ("Assets/LGameFramework/Runtime/Core/FactoryBase.cs", "item.IsEnded = true;", "FactoryObject.IsEnded",
                "TObject other = null; other.IsEnded = true;"),
            ("Assets/LGameFramework/Runtime/Core/FactoryBase.cs", "item.IsEnded = false;", "IsEnded"),
            ("Assets/LGameFramework/Runtime/Core/FactoryBase.cs", "item.IsEnded = false;", "IsEnded",
                "T other = new T(); other.IsEnded = false;"),
            ("Assets/LGameFramework/Runtime/Core/IFactoryObject.cs", "bool IsEnded { get; }", "IsEnded",
                "bool IsEnded { get; set; }"),
            ("Assets/LGameFramework/Runtime/Core/FactoryObject.cs", "IsEnded { get; internal set; }", "IsEnded",
                "IsEnded { get; set; }"),
            ("Assets/Game/Runtime/Features/Views/ViewObject.cs", "Owner = null;", "ViewObject.Owner"),
            ("Assets/Game/Runtime/Features/Views/ViewObject.cs", "lifecycleVersion++;", "IsEnded",
                "lifecycleVersion++; IsEnded = false;"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = false;", "IsInUse"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = false;", "IsInUse",
                "item.IsInUse = true;"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = false;", "IsInUse",
                "if (item.IsInUse) item.IsInUse = false;"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = false;", "IsInUse",
                "Recyclable other = null; other.IsInUse = false;"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = true;", "IsInUse"),
            ("Assets/LGameFramework/Runtime/Core/RecycleFactory.cs", "item.IsInUse = true;", "IsInUse",
                "var other = new T(); other.IsInUse = true;"),
            ("Assets/LGameFramework/Runtime/Core/IRecycle.cs", "bool IsInUse { get; }", "IsInUse",
                "bool IsInUse { get; set; }"),
            ("Assets/LGameFramework/Runtime/Core/Recyclable.cs", "IsInUse { get; internal set; }", "IsInUse",
                "IsInUse { get; set; }"),
            ("Assets/LGameFramework/Runtime/Core/Recyclable.cs", "IsInUse { get; internal set; }", "IsInUse",
                "IsInUse { get; internal set; } = true;"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "Presentation = null;", "EntityView.presentation"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "presentation = value;", "EntityView.presentation",
                "if (initialModelFailed) presentation = value;"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "presentation = value;", "EntityView.presentation",
                "presentation = value; initialModelFailed = false;"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "applyingModel = false;", "EntityView.applyingModel"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "desiredPosition = position;", "EntityView.applyingModel",
                "desiredPosition = position; applyingModel = true;"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "current = null;\n            standby = null;",
                "EntityView.standby", "current = null;"),
            ("Assets/Game/Runtime/Features/Entities/EntityView.cs", "applyingModel = false;", "EntityView.applyingModel",
                "new EntityView().applyingModel = false;"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "hideOnArrival = false;", "PrefabResourceUsage.hideOnArrival"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "onReady = null;", "PrefabResourceUsage.onReady"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "                view = null;", "PrefabResourceUsage.view"),
            ("Assets/Game/Runtime/Features/Views/PrefabView.cs", "                instance = default;", "PrefabResourceUsage.instance"),
            ("Assets/LGameFramework/AddressableResources-Source/Runtime/PrefabRecord.cs", "Address = null;", "PrefabRecord.Address"),
        ]
        for relative, reset, member, *replacement in mutations:
            path = production / relative
            original = path.read_text(encoding="utf-8")
            assert original.count(reset) == 1, (relative, reset)
            mutated = original.replace(reset, replacement[0] if replacement else "/* cleanup removed by test */")
            path.write_text(mutated, encoding="utf-8")
            selection = temp / "selected"
            selection.write_bytes(relative.encode() + b"\0")
            denied = run(production, *actual, str(selection), "--fix", expect=1)
            writer_check = member == "IsEnded" or (member == "IsInUse" and reset != "item.IsInUse = false;")
            diagnostic = "P3D002" if writer_check else "P3D001"
            assert diagnostic in denied and member in denied, denied
            assert path.read_text(encoding="utf-8") == mutated
            path.write_text(original, encoding="utf-8")
        print(f"Actual cleanup paths: {len(mutations)} targeted mutations caught without changing source.", flush=True)



if __name__ == "__main__":
    main()
