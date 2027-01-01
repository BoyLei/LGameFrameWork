#!/usr/bin/env python3
'''Stdlib unittest coverage for the module contract CLI using temporary Git repos.'''
import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import module_contract as mc

SCRIPT = HERE / 'module_contract.py'
NL = chr(10)


def module_entry(mid, source=None, docs=None, tests=None, status='pilot', deps=None):
    entry = {
        'id': mid,
        'title': 'Module ' + mid,
        'sourcePaths': source if source is not None else ['Assets/' + mid + '/**'],
        'docsPaths': docs if docs is not None else ['Docs/' + mid + '.md'],
        'testPaths': tests if tests is not None else ['Assets/Tests/' + mid + '/**'],
        'status': status,
    }
    if deps is not None:
        entry['dependencies'] = deps
    return entry


def index_text(modules, ignored=None):
    data = {'schemaVersion': 1, 'modules': modules}
    if ignored is not None:
        data['ignoredPaths'] = ignored
    return json.dumps(data, indent=2) + NL


def reasons_text(reasons):
    return json.dumps({'schemaVersion': 1, 'reasons': reasons}, indent=2) + NL


def codes(manifest, key):
    return {item['code'] for item in manifest[key]}


class GitFixture:
    def __init__(self):
        if shutil.which('git') is None:
            raise unittest.SkipTest('git executable is required')
        self.temp = tempfile.TemporaryDirectory()
        self.root = pathlib.Path(self.temp.name)
        self.repo = self.root / 'repo'
        self.repo.mkdir()
        self.out = self.root / 'out' / 'manifest.json'
        self.out.parent.mkdir()
        self.git('init', '-q')
        self.git('config', 'user.email', 'ci@example.invalid')
        self.git('config', 'user.name', 'CI Fixture')
        self.git('config', 'commit.gpgsign', 'false')
        self.git('config', 'core.autocrlf', 'false')

    def close(self):
        self.temp.cleanup()

    def git(self, *args):
        command = ['git', '-C', str(self.repo)] + list(args)
        env = os.environ.copy()
        env['GIT_TERMINAL_PROMPT'] = '0'
        result = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=env)
        if result.returncode != 0:
            raise AssertionError(
                'git command failed: ' + ' '.join(args) + NL + result.stderr.decode('utf-8', 'replace')
            )
        return result

    def write(self, rel_path, content):
        path = self.repo / rel_path
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open('w', encoding='utf-8', newline=NL) as handle:
            handle.write(content)

    def write_index(self, modules, ignored=None):
        self.write(mc.INDEX_PATH, index_text(modules, ignored))

    def mkdir(self, rel_path):
        (self.repo / rel_path).mkdir(parents=True, exist_ok=True)

    def delete(self, rel_path):
        (self.repo / rel_path).unlink()

    def commit(self, message):
        self.git('add', '-A')
        self.git('commit', '-q', '--no-verify', '-m', message)
        return self.rev('HEAD')

    def rev(self, spec):
        return self.git('rev-parse', spec).stdout.decode('ascii').strip()

    def run(self, base, head=None, mode='push'):
        if self.out.exists():
            self.out.unlink()
        command = [
            sys.executable,
            str(SCRIPT),
            '--repo', str(self.repo),
            '--mode', mode,
            '--base', str(base),
            '--head', str(head if head is not None else 'HEAD'),
            '--output', str(self.out),
        ]
        result = subprocess.run(
            command,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            encoding='utf-8',
            errors='replace',
        )
        manifest = None
        if self.out.exists():
            manifest = json.loads(self.out.read_text(encoding='utf-8'))
        return result, manifest

    def manifest_text(self):
        if not self.out.exists():
            return ''
        return self.out.read_text(encoding='utf-8')


class ModuleContractTests(unittest.TestCase):
    def fixture(self):
        repo = GitFixture()
        self.addCleanup(repo.close)
        return repo

    def test_behavior_change_without_docs_fails(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value; }' + NL)
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value = 1; }' + NL)
        head = fx.commit('behavior change')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIsNotNone(manifest)
        self.assertEqual(manifest['deterministicStatus'], 'fail')
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest, 'violations'))
        module = manifest['impactedModules'][0]
        self.assertEqual(module['sourceChanges'][0]['changeKind'], 'behavioral')
        self.assertEqual(manifest['reviewStatus'], 'pending')
        self.assertNotIn('value = 1', fx.manifest_text())

    def test_format_change_requires_reason_and_remains_manual(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value; }' + NL)
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo {    int value; }' + NL)
        head = fx.commit('format only')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('format_candidate_requires_docs_or_reason', codes(manifest, 'violations'))
        self.assertEqual(manifest['impactedModules'][0]['sourceChangeKind'], 'format-candidate')

        fx.write(mc.REASONS_PATH, reasons_text({'m': 'Whitespace-only cleanup; literals were checked manually.'}))
        head_with_reason = fx.commit('format with rationale')
        result2, manifest2 = fx.run(base, head_with_reason)
        self.assertEqual(result2.returncode, 0, result2.stderr)
        self.assertEqual(manifest2['deterministicStatus'], 'pass')
        self.assertEqual(manifest2['violations'], [])
        self.assertIn('format_candidate_unverified', codes(manifest2, 'warnings'))
        module = manifest2['impactedModules'][0]
        self.assertTrue(module['reasonSupplied'])
        self.assertFalse(module['docsSatisfied'])
        self.assertEqual(module['sourceChangeKind'], 'format-candidate')
        self.assertEqual(manifest2['reviewStatus'], 'pending')

    def test_yaml_whitespace_is_never_a_format_candidate(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Config/*.yaml'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        fx.write('Assets/Config/settings.yaml', 'key:   value' + NL)
        base = fx.commit('base')
        fx.write('Assets/Config/settings.yaml', 'key: value' + NL)
        head = fx.commit('yaml whitespace')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest, 'violations'))
        self.assertEqual(manifest['impactedModules'][0]['sourceChanges'][0]['changeKind'], 'behavioral')

    def test_source_with_matching_docs_passes_but_pending(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value; }' + NL)
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value = 1; }' + NL)
        fx.write('Docs/Modules/M.md', '# Module M' + NL + 'Updated documentation.' + NL)
        head = fx.commit('source and docs')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['deterministicStatus'], 'pass')
        module = manifest['impactedModules'][0]
        self.assertTrue(module['docsSatisfied'])
        self.assertEqual(module['validChangedDocs'], ['Docs/Modules/M.md'])
        self.assertEqual(manifest['reviewStatus'], 'pending')
        self.assertEqual(manifest['semanticReview'], 'not_performed')

    def test_unmapped_source_fails(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        base = fx.commit('base')
        fx.write('Assets/Other/Unknown.cs', 'public class Unknown {}' + NL)
        head = fx.commit('unknown source')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('unmapped_source', codes(manifest, 'violations'))
        self.assertEqual(manifest['unmappedSource'], ['Assets/Other/Unknown.cs'])
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_cross_module_rename_and_deletion_flag_both(self):
        fx = self.fixture()
        modules = [
            module_entry('a', source=['Assets/A/**'], docs=['Docs/A.md'], tests=['Assets/Tests/A/**']),
            module_entry('b', source=['Assets/B/**'], docs=['Docs/B.md'], tests=['Assets/Tests/B/**']),
        ]
        fx.write_index(modules)
        fx.write('Docs/A.md', '# A' + NL)
        fx.write('Docs/B.md', '# B' + NL)
        fx.write('Assets/A/a.cs', 'public class Alpha { int unique = 100; }' + NL)
        fx.write('Assets/A/gone.cs', 'public class Gone { int value = 7; }' + NL)
        fx.write('Assets/B/keep.cs', 'public class Keep {}' + NL)
        base = fx.commit('base')
        fx.mkdir('Assets/B')
        fx.git('mv', 'Assets/A/a.cs', 'Assets/B/a.cs')
        fx.delete('Assets/A/gone.cs')
        head = fx.commit('cross module rename and deletion')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        impacted = {item['id']: item for item in manifest['impactedModules']}
        self.assertIn('a', impacted)
        self.assertIn('b', impacted)
        self.assertTrue(any(item['status'] == 'R' for item in impacted['a']['sourceChanges']))
        self.assertTrue(any(item['status'] == 'D' for item in impacted['a']['sourceChanges']))
        self.assertTrue(any(item['status'] == 'R' for item in impacted['b']['sourceChanges']))
        self.assertIn('a', {item.get('module') for item in manifest['violations']})
        self.assertIn('b', {item.get('module') for item in manifest['violations']})

    def test_legacy_change_warns_not_blocks(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'], status='legacy')])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value; }' + NL)
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value = 1; }' + NL)
        head = fx.commit('legacy change')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['violations'], [])
        self.assertIn('legacy_module_alert', codes(manifest, 'warnings'))
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_pilot_downgrade_is_violation(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'], status='pilot')])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        base = fx.commit('base')
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'], status='legacy')])
        head = fx.commit('downgrade')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('pilot_downgrade', codes(manifest, 'violations'))
        self.assertEqual(manifest['indexChanges']['pilotDowngrades'], ['m'])
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_new_legacy_module_rejected(self):
        fx = self.fixture()
        existing = module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])
        fx.write_index([existing])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        base = fx.commit('base')
        fx.write_index([existing, module_entry('n', source=['Assets/N/**'], docs=['Docs/N.md'], status='legacy')])
        head = fx.commit('new legacy')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('new_legacy_module', codes(manifest, 'violations'))
        self.assertEqual(manifest['indexChanges']['newLegacyModules'], ['n'])

    def test_no_diff_and_unrelated_do_not_request_review(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        base = fx.commit('base')
        result, manifest = fx.run(base, base)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['changedPaths'], [])
        self.assertEqual(manifest['reviewStatus'], 'not_required')
        self.assertFalse(manifest['reviewRequired'])

        fx.write('Docs/Unrelated.md', '# Unrelated' + NL)
        head = fx.commit('unrelated')
        result2, manifest2 = fx.run(base, head)
        self.assertEqual(result2.returncode, 0, result2.stderr)
        self.assertEqual(manifest2['reviewStatus'], 'not_required')
        self.assertEqual(manifest2['impactedModules'], [])
        self.assertIn('Docs/Unrelated.md', manifest2['unrelatedPaths'])

    def test_digest_is_stable_and_stale_reason_is_rejected(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value; }' + NL)
        fx.write(mc.REASONS_PATH, reasons_text({'m': 'Old rationale already committed before this change.'}))
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value = 1; }' + NL)
        head = fx.commit('source only')
        result1, manifest1 = fx.run(base, head)
        result2, manifest2 = fx.run(base, head)
        self.assertEqual(result1.returncode, 1, result1.stderr)
        self.assertEqual(result2.returncode, 1, result2.stderr)
        self.assertEqual(manifest1['digest'], manifest2['digest'])
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest1, 'violations'))
        self.assertIn('review_reasons_not_in_current_diff', codes(manifest1, 'warnings'))
        self.assertFalse(manifest1['impactedModules'][0]['reasonSupplied'])

    def test_dependency_docs_are_direct_only(self):
        fx = self.fixture()
        modules = [
            module_entry('a', source=['Assets/A/**'], docs=['Docs/A.md'], tests=['Assets/Tests/A/**'], deps=['b']),
            module_entry('b', source=['Assets/B/**'], docs=['Docs/B.md'], tests=['Assets/Tests/B/**'], deps=['c']),
            module_entry('c', source=['Assets/C/**'], docs=['Docs/C.md'], tests=['Assets/Tests/C/**']),
        ]
        fx.write_index(modules)
        fx.write('Docs/A.md', '# A' + NL)
        fx.write('Docs/B.md', '# B' + NL)
        fx.write('Docs/C.md', '# C' + NL)
        fx.write('Assets/A/x.cs', 'public class AX {}' + NL)
        base = fx.commit('base')
        fx.write('Assets/A/x.cs', 'public class AX { int changed = 1; }' + NL)
        fx.write('Docs/A.md', '# A' + NL + 'Updated.' + NL)
        head = fx.commit('a change')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(len(manifest['impactedModules']), 1)
        self.assertEqual(manifest['impactedModules'][0]['id'], 'a')
        self.assertEqual(
            manifest['impactedModules'][0]['dependencyDocs'],
            [{'module': 'b', 'paths': ['Docs/B.md']}],
        )
        self.assertNotIn('Docs/C.md', json.dumps(manifest['impactedModules'][0]['dependencyDocs']))

    def test_new_ignored_path_cannot_suppress_changed_source(self):
        fx = self.fixture()
        base_module = module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])
        fx.write_index([base_module])
        fx.write('Docs/Modules/M.md', '# Module M' + NL)
        base = fx.commit('base')
        fx.write_index([base_module], ignored=['Assets/Vendor/**'])
        fx.write('Assets/Vendor/Plugin.cs', 'public class Plugin {}' + NL)
        head = fx.commit('new ignore and vendor code')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('new_ignored_path_suppresses_change', codes(manifest, 'violations'))
        self.assertEqual(manifest['indexChanges']['ignoredPathsAdded'], ['Assets/Vendor/**'])
        self.assertIn({'path': 'Assets/Vendor/Plugin.cs', 'reason': 'head-index-new-ignore'}, manifest['ignoredChanges'])
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_missing_index_and_all_zero_base_are_hard_errors(self):
        fx = self.fixture()
        fx.write('README.md', 'fixture' + NL)
        base = fx.commit('base')
        result_zero, manifest_zero = fx.run('0' * 40, base)
        self.assertEqual(result_zero.returncode, 2)
        self.assertIsNone(manifest_zero)
        self.assertIn('all zeros', result_zero.stderr.lower())

        result_missing, manifest_missing = fx.run(base, 'HEAD')
        self.assertEqual(result_missing.returncode, 2)
        self.assertIsNone(manifest_missing)
        self.assertIn('missing index', result_missing.stderr.lower())

    def test_changed_reasons_file_does_not_revive_inherited_rationale(self):
        fx = self.fixture()
        modules = [
            module_entry('a', source=['Assets/A/**'], docs=['Docs/A.md']),
            module_entry('b', source=['Assets/B/**'], docs=['Docs/B.md']),
        ]
        fx.write_index(modules)
        fx.write('Docs/A.md', '# A' + NL)
        fx.write('Docs/B.md', '# B' + NL)
        fx.write('Assets/A/x.cs', 'public class AX {}' + NL)
        fx.write('Assets/B/y.cs', 'public class BY {}' + NL)
        fx.write(mc.REASONS_PATH, reasons_text({'a': 'Inherited rationale.'}))
        base = fx.commit('base')
        fx.write('Assets/A/x.cs', 'public class AX { int value = 1; }' + NL)
        fx.write(mc.REASONS_PATH, reasons_text({'a': 'Inherited rationale.', 'b': 'New stale rationale.'}))
        head = fx.commit('source plus unrelated rationale')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        impacted = {item['id']: item for item in manifest['impactedModules']}
        self.assertIn('a', impacted)
        self.assertFalse(impacted['a']['reasonSupplied'])
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest, 'violations'))
        self.assertIn('stale_review_reason', codes(manifest, 'violations'))
        self.assertIsNotNone(manifest['reasonsBlob'])
        self.assertTrue(manifest['reviewRequired'])

    def test_changed_reason_value_is_current_and_exposed(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'])])
        fx.write('Docs/M.md', '# M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo {}' + NL)
        fx.write(mc.REASONS_PATH, reasons_text({'m': 'Old rationale.'}))
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value = 1; }' + NL)
        fx.write(mc.REASONS_PATH, reasons_text({'m': 'New current rationale.'}))
        head = fx.commit('changed reason')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['deterministicStatus'], 'pass')
        self.assertTrue(manifest['impactedModules'][0]['reasonSupplied'])
        self.assertEqual(manifest['reviewStatus'], 'pending')
        self.assertEqual(manifest['reasonsBlob'], fx.rev(head + ':' + mc.REASONS_PATH))

    def test_docs_target_deletion_fails_pilot_and_warns_legacy(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'])])
        fx.write('Docs/M.md', '# M' + NL)
        base = fx.commit('base')
        fx.delete('Docs/M.md')
        head = fx.commit('delete pilot docs')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('missing_doc_target', codes(manifest, 'violations'))
        self.assertEqual(manifest['impactedModules'][0]['id'], 'm')
        self.assertEqual(manifest['reviewStatus'], 'pending')

        legacy = self.fixture()
        legacy.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'], status='legacy')])
        legacy.write('Docs/M.md', '# M' + NL)
        legacy_base = legacy.commit('base')
        legacy.delete('Docs/M.md')
        legacy_head = legacy.commit('delete legacy docs')
        legacy_result, legacy_manifest = legacy.run(legacy_base, legacy_head)
        self.assertEqual(legacy_result.returncode, 0, legacy_result.stderr)
        self.assertEqual(legacy_manifest['violations'], [])
        self.assertIn('missing_doc_target', codes(legacy_manifest, 'warnings'))
        self.assertEqual(legacy_manifest['reviewStatus'], 'pending')

    def test_unknown_project_code_blocks_while_art_and_meta_do_not(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'])])
        fx.write('Docs/M.md', '# M' + NL)
        base = fx.commit('base')
        fx.write('Assets/Other/custom.foo', 'unknown code' + NL)
        fx.write('Assets/Art/tex.png', 'asset-bytes' + NL)
        fx.write('Assets/Art/tex.png.meta', 'guid: 1' + NL)
        head = fx.commit('unknown code and art')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertEqual(manifest['unmappedSource'], ['Assets/Other/custom.foo'])
        self.assertIn('Assets/Art/tex.png', manifest['unrelatedPaths'])
        self.assertIn('Assets/Art/tex.png.meta', manifest['unrelatedPaths'])
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_cg_glsl_metal_are_behavioral_source(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Shaders/**'], docs=['Docs/M.md'])])
        fx.write('Docs/M.md', '# M' + NL)
        names = ['a.cg', 'b.glsl', 'c.metal']
        for name in names:
            fx.write('Assets/Shaders/' + name, 'shader base' + NL)
        base = fx.commit('base')
        for name in names:
            fx.write('Assets/Shaders/' + name, 'shader changed' + NL)
        head = fx.commit('shader change')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest, 'violations'))
        entries = manifest['impactedModules'][0]['sourceChanges']
        self.assertEqual(len(entries), 3)
        self.assertTrue(all(item['changeKind'] == 'behavioral' for item in entries))

    def test_rename_uses_base_owner_and_removed_pilot_cannot_bypass(self):
        fx = self.fixture()
        modules = [
            module_entry('a', source=['Assets/A/**'], docs=['Docs/A.md']),
            module_entry('b', source=['Assets/B/**'], docs=['Docs/B.md'], status='legacy'),
        ]
        fx.write_index(modules)
        fx.write('Docs/A.md', '# A' + NL)
        fx.write('Docs/B.md', '# B' + NL)
        fx.write('Assets/A/x.cs', 'public class X {}' + NL)
        fx.write('Assets/B/y.cs', 'public class Y {}' + NL)
        base = fx.commit('base')
        fx.write_index([module_entry('b', source=['Assets/B/**'], docs=['Docs/B.md'], status='legacy')])
        fx.git('mv', 'Assets/A/x.cs', 'Assets/B/x.cs')
        head = fx.commit('move pilot source into legacy')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        impacted = {item['id']: item for item in manifest['impactedModules']}
        self.assertIn('a', impacted)
        self.assertIn('b', impacted)
        self.assertTrue(any(item['status'] == 'R' and item.get('side') == 'old' for item in impacted['a']['sourceChanges']))
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest, 'violations'))
        self.assertIn('pilot_module_removed', codes(manifest, 'violations'))
        self.assertIn('legacy_module_alert', codes(manifest, 'warnings'))

    def test_bootstrap_and_invalid_index_are_reported(self):
        fx = self.fixture()
        fx.write('README.md', 'base' + NL)
        base = fx.commit('base')
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'])])
        fx.write('Docs/M.md', '# M' + NL)
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo {}' + NL)
        head = fx.commit('bootstrap')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertTrue(manifest['base']['bootstrap'])
        self.assertTrue(manifest['indexChanges']['bootstrap'])
        self.assertIn('index_bootstrap', codes(manifest, 'warnings'))
        self.assertNotIn('new_legacy_module', codes(manifest, 'violations'))
        self.assertEqual(manifest['reviewStatus'], 'pending')

        bad = self.fixture()
        bad.write('README.md', 'base' + NL)
        bad_base = bad.commit('base')
        bad.write(mc.INDEX_PATH, json.dumps({'schemaVersion': 2, 'modules': []}) + NL)
        bad_head = bad.commit('invalid schema')
        bad_result, bad_manifest = bad.run(bad_base, bad_head)
        self.assertEqual(bad_result.returncode, 2)
        self.assertIsNone(bad_manifest)
        self.assertIn('schemaversion', bad_result.stderr.lower())

    def test_stale_reasons_only_edit_requires_review_and_is_blocked(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'])])
        fx.write('Docs/M.md', '# M' + NL)
        base = fx.commit('base')
        fx.write(mc.REASONS_PATH, reasons_text({'m': 'Stale metadata only.'}))
        head = fx.commit('reasons only')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn('stale_review_reason', codes(manifest, 'violations'))
        self.assertTrue(manifest['reviewRequired'])
        self.assertEqual(manifest['reviewStatus'], 'pending')
        self.assertEqual(manifest['reasonsBlob'], fx.rev(head + ':' + mc.REASONS_PATH))

    def test_docs_only_and_test_only_changes_request_review(self):
        fx = self.fixture()
        fx.write_index([
            module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/M.md'], tests=['Assets/Tests/M/**']),
        ])
        fx.write('Docs/M.md', '# M' + NL)
        fx.write('Assets/Tests/M/T.cs', 'public class T {}' + NL)
        base = fx.commit('base')
        fx.write('Assets/Tests/M/T.cs', 'public class T { int value = 1; }' + NL)
        test_head = fx.commit('test only')
        result, manifest = fx.run(base, test_head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['reviewStatus'], 'pending')
        self.assertEqual(manifest['impactedModules'][0]['reviewState'], 'tests_only')
        self.assertEqual(manifest['impactedModules'][0]['changedTests'], ['Assets/Tests/M/T.cs'])
        fx.write('Docs/M.md', '# M' + NL + 'Updated.' + NL)
        docs_head = fx.commit('docs only')
        result2, manifest2 = fx.run(test_head, docs_head)
        self.assertEqual(result2.returncode, 0, result2.stderr)
        self.assertEqual(manifest2['reviewStatus'], 'pending')
        self.assertEqual(manifest2['impactedModules'][0]['reviewState'], 'docs_only')
        self.assertEqual(manifest2['impactedModules'][0]['changedDocs'], ['Docs/M.md'])

    def test_unity_asset_and_meta_move_and_external_shared_config(self):
        fx = self.fixture()
        fx.write_index([
            module_entry('a', source=['Assets/A/**', 'Assets/Shared/Quality.json']),
            module_entry('b', source=['Assets/B/**']),
        ])
        fx.write('Docs/a.md', '# A' + NL)
        fx.write('Docs/b.md', '# B' + NL)
        fx.write('Assets/A/One.prefab', '--- !u!1 &1' + NL + 'GameObject: {}' + NL)
        fx.write('Assets/A/One.prefab.meta', 'fileFormatVersion: 2' + NL + 'guid: 1234567890abcdef1234567890abcdef' + NL)
        fx.write('Assets/Shared/Quality.json', '{"quality":1}' + NL)
        base = fx.commit('base')
        fx.mkdir('Assets/B')
        fx.git('mv', 'Assets/A/One.prefab', 'Assets/B/One.prefab')
        fx.git('mv', 'Assets/A/One.prefab.meta', 'Assets/B/One.prefab.meta')
        moved = fx.commit('asset and meta move')
        self.assertEqual(fx.rev(base + ':Assets/A/One.prefab.meta'),
                         fx.rev(moved + ':Assets/B/One.prefab.meta'))
        result, manifest = fx.run(base, moved)
        self.assertEqual(result.returncode, 1, result.stderr)
        impacted = {item['id']: item for item in manifest['impactedModules']}
        self.assertEqual(set(impacted), {'a', 'b'})
        for mid, prefix in [('a', 'Assets/A/'), ('b', 'Assets/B/')]:
            self.assertEqual({item['path'] for item in impacted[mid]['sourceChanges']},
                             {prefix + 'One.prefab', prefix + 'One.prefab.meta'})
            self.assertTrue(all(item['status'] == 'R' for item in impacted[mid]['sourceChanges']))
        fx.write('Docs/a.md', '# A: asset moved' + NL)
        fx.write('Docs/b.md', '# B: asset moved' + NL)
        documented = fx.commit('document move')
        result, manifest = fx.run(base, documented)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['reviewStatus'], 'pending')

        fx.write('Assets/Shared/Quality.json', '{"quality":2}' + NL)
        config = fx.commit('shared config change')
        result, manifest = fx.run(documented, config)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertEqual([item['id'] for item in manifest['impactedModules']], ['a'])
        self.assertIn('behavior_change_requires_docs_or_reason', codes(manifest, 'violations'))
        fx.write('Docs/a.md', '# A: shared quality changed' + NL)
        head = fx.commit('document shared config')
        result, manifest = fx.run(documented, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_legacy_empty_paths_allowed(self):
        fx = self.fixture()
        fx.write_index([
            module_entry('m', source=['Assets/Scripts/**'], docs=[], tests=[], status='legacy'),
        ])
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo {}' + NL)
        base = fx.commit('base')
        fx.write('Assets/Scripts/Foo.cs', 'public class Foo { int value = 1; }' + NL)
        head = fx.commit('legacy change')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['violations'], [])
        self.assertIn('legacy_module_alert', codes(manifest, 'warnings'))
        self.assertEqual(manifest['reviewStatus'], 'pending')

    def test_ci_self_changes_require_manual_review(self):
        fx = self.fixture()
        fx.write_index([module_entry('m', source=['Assets/Scripts/**'], docs=['Docs/Modules/M.md'])])
        fx.write('Docs/Modules/M.md', '# M' + NL)
        base = fx.commit('base')
        fx.write('Tools/ModuleCI/README.md', '# changed' + NL)
        head = fx.commit('ci self change')
        result, manifest = fx.run(base, head)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(manifest['deterministicStatus'], 'pass')
        self.assertIn('ci_self_change_review_required', codes(manifest, 'warnings'))
        self.assertTrue(manifest['reviewRequired'])
        self.assertEqual(manifest['reviewStatus'], 'pending')
        self.assertIn({'path': 'Tools/ModuleCI/README.md', 'reason': 'default-ci'}, manifest['ignoredChanges'])


class GlobMatcherTests(unittest.TestCase):
    def test_double_star_zero_or_nested(self):
        match = mc.glob_matches
        self.assertTrue(match('Assets/**/*.cs', 'Assets/Foo.cs'))
        self.assertTrue(match('Assets/**/*.cs', 'Assets/Sub/Foo.cs'))
        self.assertTrue(match('Assets/**/*.cs', 'Assets/A/B/Foo.cs'))
        self.assertFalse(match('Assets/**/*.cs', 'Other/Foo.cs'))
        self.assertFalse(match('Assets/*.cs', 'Assets/Sub/Foo.cs'))
        self.assertTrue(match('Assets/*.cs', 'Assets/Foo.cs'))


if __name__ == '__main__':
    unittest.main()
