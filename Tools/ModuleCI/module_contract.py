#!/usr/bin/env python3
'''Deterministic module documentation contract gate.

All repository inspection uses Git diffs and exact Git object lookups. The
tool never scans the working tree and never reads source-file contents except
as Git blobs for the index and review-reasons metadata.
'''
from __future__ import annotations

import argparse
import fnmatch
import hashlib
import json
import os
import posixpath
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Set, Tuple

SCHEMA_VERSION = 1
TOOL_VERSION = 1
INDEX_PATH = 'Docs/Engineering/MODULES.json'
REASONS_PATH = 'Tools/ModuleCI/review-reasons.json'
NL = chr(10)
NUL = bytes([0])
TAB = bytes([9])

DEFAULT_CI_FILES = frozenset({'.github/workflows/module-contract.yml'})
DEFAULT_CI_PREFIXES = ('Tools/ModuleCI/',)
BLOCKED_FORMAT_SUFFIXES = frozenset({'.yml', '.yaml'})
RELEVANT_SOURCE_SUFFIXES = frozenset({
    '.cs', '.csx', '.asmdef', '.asmref', '.shader', '.shadergraph',
    '.shadersubgraph', '.hlsl', '.hlsli', '.cginc', '.cg', '.glsl', '.metal',
    '.vert', '.frag', '.geom', '.tesc', '.tese', '.comp', '.compute', '.lua',
    '.js', '.ts', '.fs', '.fsx', '.py', '.java', '.kt', '.c', '.cc', '.cpp',
    '.h', '.hpp', '.go', '.rs', '.swift', '.m', '.mm', '.uxml', '.uss',
    '.yaml', '.yml', '.boo', '.dart', '.rb', '.php', '.pl', '.pm', '.sql',
    '.vb', '.scala', '.groovy', '.gradle', '.cmake', '.csproj', '.sln',
})
NON_SOURCE_ASSET_SUFFIXES = frozenset({
    '.meta', '.png', '.jpg', '.jpeg', '.gif', '.bmp', '.tga', '.tif', '.tiff',
    '.psd', '.exr', '.hdr', '.svg', '.webp', '.fbx', '.obj', '.blend', '.dae',
    '.3ds', '.max', '.ma', '.mb', '.wav', '.mp3', '.ogg', '.aif', '.aiff',
    '.flac', '.ttf', '.otf', '.mat', '.anim', '.controller', '.overridecontroller',
    '.prefab', '.unity', '.asset', '.mask', '.physicmaterial', '.physicsmaterial2d',
    '.lighting', '.rendertexture', '.spriteatlas', '.spriteatlasv2', '.cubemap',
    '.flare', '.brush', '.guiskin', '.fontsettings', '.mixer', '.playable',
    '.preset', '.sbsar', '.terrainlayer', '.inputactions', '.mp4', '.mov', '.webm',
})
MODULE_ID_RE = re.compile(r'[A-Za-z0-9][A-Za-z0-9_.-]*')
DIFF_STATUS_RE = re.compile(b'([AMDTCR])[0-9]*')
BACKSLASH = chr(92)
NUL_CHAR = chr(0)


class ContractError(Exception):
    '''Hard configuration, Git, or input error; no deterministic result exists.'''


@dataclass(frozen=True)
class Change:
    status: str
    path: str
    old_path: Optional[str] = None


@dataclass(frozen=True)
class Module:
    id: str
    source_patterns: Tuple[str, ...]
    docs_paths: Tuple[str, ...]
    test_patterns: Tuple[str, ...]
    status: str
    dependencies: Tuple[str, ...]


@dataclass
class ModuleIndex:
    modules: Dict[str, Module]
    docs_owners: Dict[str, str]
    ignored_patterns: Tuple[str, ...]

    def source_modules(self, path: str) -> List[str]:
        matched = []
        for module_id, module in self.modules.items():
            if any(glob_matches(pattern, path) for pattern in module.source_patterns):
                matched.append(module_id)
        return sorted(matched)

    def test_modules(self, path: str) -> List[str]:
        matched = []
        for module_id, module in self.modules.items():
            if any(glob_matches(pattern, path) for pattern in module.test_patterns):
                matched.append(module_id)
        return sorted(matched)

    def docs_owner(self, path: str) -> Optional[str]:
        return self.docs_owners.get(path)

    def ignored_matches(self, path: str) -> List[str]:
        return sorted(
            pattern for pattern in self.ignored_patterns
            if glob_matches(pattern, path)
        )


@dataclass(frozen=True)
class PathSide:
    path: str
    status: str
    other_path: Optional[str]
    side: Optional[str]


@dataclass
class SourceHit:
    path: str
    status: str
    other_path: Optional[str]
    side: Optional[str]
    change_kind: str = 'behavioral'


def glob_matches(pattern: str, path: str) -> bool:
    '''Match a repo-relative POSIX path. A ** segment consumes zero or more segments.'''
    pattern_parts = pattern.split('/')
    path_parts = path.split('/')
    previous = [False] * (len(path_parts) + 1)
    previous[0] = True
    for part in pattern_parts:
        current = [False] * (len(path_parts) + 1)
        if part == '**':
            running = False
            for index in range(len(path_parts) + 1):
                if previous[index]:
                    running = True
                current[index] = running
        else:
            for index in range(1, len(path_parts) + 1):
                if previous[index - 1] and fnmatch.fnmatchcase(path_parts[index - 1], part):
                    current[index] = True
        previous = current
    return previous[len(path_parts)]


def _finding(code: str, message: str, module: Optional[str] = None, path: Optional[str] = None) -> Dict[str, str]:
    item = {'code': code, 'message': message}
    if module is not None:
        item['module'] = module
    if path is not None:
        item['path'] = path
    return item


def _dedupe_findings(items: List[Dict[str, str]]) -> List[Dict[str, str]]:
    by_key = {}
    for item in items:
        key = json.dumps(item, sort_keys=True, ensure_ascii=True, separators=(',', ':'))
        by_key[key] = item
    return [by_key[key] for key in sorted(by_key)]


def _finding_identity(item: Dict[str, str]) -> Dict[str, str]:
    result = {}
    for key in ('code', 'module', 'path'):
        if key in item:
            result[key] = item[key]
    return result


def _sha256_json(value: object) -> str:
    raw = json.dumps(value, sort_keys=True, separators=(',', ':'), ensure_ascii=True).encode('utf-8')
    return hashlib.sha256(raw).hexdigest()


def _validate_repo_path(path: str, where: str, allow_glob: bool) -> str:
    if not isinstance(path, str) or not path:
        raise ContractError(where + ' must be a non-empty string')
    if NUL_CHAR in path:
        raise ContractError(where + ' contains a NUL character')
    if BACKSLASH in path:
        raise ContractError(where + ' must use POSIX slash separators')
    if path.startswith('/'):
        raise ContractError(where + ' must be repository-relative')
    if re.match(r'^[A-Za-z]:', path):
        raise ContractError(where + ' must not be a drive-absolute path')
    parts = path.split('/')
    if any(part in ('', '.', '..') for part in parts):
        raise ContractError(where + ' contains an empty, dot, or parent segment')
    if allow_glob:
        for part in parts:
            if '**' in part and part != '**':
                raise ContractError(where + ' allows ** only as a complete path segment')
    return path


def _check_object_keys(obj: Dict[str, object], required: Set[str], optional: Set[str], where: str) -> None:
    keys = set(obj.keys())
    missing = sorted(required - keys)
    extra = sorted(keys - required - optional)
    if missing:
        raise ContractError(where + ' is missing keys: ' + ', '.join(missing))
    if extra:
        raise ContractError(where + ' has unknown keys: ' + ', '.join(extra))


def _load_json(raw: bytes, label: str) -> object:
    def reject_constant(value: str) -> None:
        raise ValueError('non-standard JSON constant ' + value)

    try:
        return json.loads(raw.decode('utf-8'), parse_constant=reject_constant)
    except (UnicodeDecodeError, ValueError) as exc:
        raise ContractError('invalid JSON in ' + label + ': ' + str(exc))


def _read_path_list(container: Dict[str, object], key: str, where: str, *, require_glob: bool, optional: bool = False, non_empty: bool = False) -> Tuple[str, ...]:
    if key not in container:
        if optional:
            return ()
        raise ContractError(where + '.' + key + ' is required')
    value = container[key]
    if not isinstance(value, list):
        raise ContractError(where + '.' + key + ' must be a list')
    result = []
    for index, item in enumerate(value):
        item_where = where + '.' + key + '[' + str(index) + ']'
        if not isinstance(item, str):
            raise ContractError(item_where + ' must be a string')
        result.append(_validate_repo_path(item, item_where, allow_glob=require_glob))
    if non_empty and not result:
        raise ContractError(where + '.' + key + ' must not be empty')
    if len(set(result)) != len(result):
        raise ContractError(where + '.' + key + ' contains duplicates')
    return tuple(result)


def _parse_index(raw: bytes, label: str) -> ModuleIndex:
    data = _load_json(raw, label)
    if not isinstance(data, dict):
        raise ContractError(label + ' must be a JSON object')
    _check_object_keys(data, {'schemaVersion', 'modules'}, {'ignoredPaths'}, label)
    version = data['schemaVersion']
    if type(version) is not int or version != SCHEMA_VERSION:
        raise ContractError(label + '.schemaVersion must be 1')
    modules_raw = data['modules']
    if not isinstance(modules_raw, list):
        raise ContractError(label + '.modules must be a list')
    ignored = _read_path_list(data, 'ignoredPaths', label, require_glob=True, optional=True)
    modules: Dict[str, Module] = {}
    for index, item in enumerate(modules_raw):
        where = label + '.modules[' + str(index) + ']'
        if not isinstance(item, dict):
            raise ContractError(where + ' must be an object')
        _check_object_keys(
            item,
            {'id', 'title', 'sourcePaths', 'docsPaths', 'testPaths', 'status'},
            {'dependencies'},
            where,
        )
        module_id = item['id']
        if not isinstance(module_id, str) or MODULE_ID_RE.fullmatch(module_id) is None:
            raise ContractError(where + '.id must match [A-Za-z0-9][A-Za-z0-9_.-]*')
        if module_id in modules:
            raise ContractError(label + ' contains duplicate module id ' + module_id)
        title = item['title']
        if not isinstance(title, str) or not title.strip():
            raise ContractError(where + '.title must be a non-empty string')
        source_paths = _read_path_list(item, 'sourcePaths', where, require_glob=True, non_empty=True)
        docs_paths = _read_path_list(item, 'docsPaths', where, require_glob=False)
        test_paths = _read_path_list(item, 'testPaths', where, require_glob=True)
        status = item['status']
        if status not in ('pilot', 'legacy'):
            raise ContractError(where + '.status must be pilot or legacy')
        if status == 'pilot' and (not docs_paths or not test_paths):
            raise ContractError(where + ' pilot modules require non-empty docsPaths and testPaths')
        dependencies = []
        if 'dependencies' in item:
            raw_dependencies = item['dependencies']
            if not isinstance(raw_dependencies, list):
                raise ContractError(where + '.dependencies must be a list')
            for dep_index, dep in enumerate(raw_dependencies):
                dep_where = where + '.dependencies[' + str(dep_index) + ']'
                if not isinstance(dep, str) or MODULE_ID_RE.fullmatch(dep) is None:
                    raise ContractError(dep_where + ' must be a module id')
                if dep in dependencies:
                    raise ContractError(where + '.dependencies contains duplicates')
                dependencies.append(dep)
        modules[module_id] = Module(
            module_id,
            source_paths,
            docs_paths,
            test_paths,
            status,
            tuple(dependencies),
        )
    for module in modules.values():
        for dependency in module.dependencies:
            if dependency == module.id:
                raise ContractError('module ' + module.id + ' depends on itself')
            if dependency not in modules:
                raise ContractError('module ' + module.id + ' has unknown dependency ' + dependency)
    docs_owners: Dict[str, str] = {}
    for module in modules.values():
        for docs_path in module.docs_paths:
            owner = docs_owners.get(docs_path)
            if owner is not None and owner != module.id:
                raise ContractError('docs path ' + docs_path + ' is owned by both ' + owner + ' and ' + module.id)
            docs_owners[docs_path] = module.id
    return ModuleIndex(modules, docs_owners, ignored)


def _parse_reasons(raw: bytes) -> Dict[str, str]:
    label = 'review reasons'
    data = _load_json(raw, label)
    if not isinstance(data, dict):
        raise ContractError(label + ' must be a JSON object')
    _check_object_keys(data, {'schemaVersion', 'reasons'}, set(), label)
    version = data['schemaVersion']
    if type(version) is not int or version != SCHEMA_VERSION:
        raise ContractError(label + '.schemaVersion must be 1')
    reasons_raw = data['reasons']
    if not isinstance(reasons_raw, dict):
        raise ContractError(label + '.reasons must be an object')
    reasons: Dict[str, str] = {}
    for key, value in reasons_raw.items():
        if not isinstance(key, str) or not key.strip():
            raise ContractError(label + '.reasons keys must be module ids')
        if not isinstance(value, str) or not value.strip():
            raise ContractError(label + '.reasons[' + key + '] must be a non-empty string')
        reasons[key] = value
    return reasons


def _decode_path(raw: bytes) -> str:
    return raw.decode('utf-8', 'surrogateescape')


def _parse_name_status(raw: bytes) -> List[Change]:
    fields = raw.split(NUL)
    if fields and fields[-1] == b'':
        fields.pop()
    changes: List[Change] = []
    index = 0
    while index < len(fields):
        token = fields[index]
        index += 1
        if not token:
            raise ContractError('unexpected empty token from git diff --name-status -z')
        inline_path = None
        if TAB in token:
            token, inline_path = token.split(TAB, 1)
        status_match = DIFF_STATUS_RE.fullmatch(token)
        if status_match is None:
            raise ContractError('unsupported git diff status token: ' + token.decode('ascii', 'replace'))
        status = status_match.group(1).decode('ascii')
        if status in ('R', 'C'):
            if inline_path is not None:
                old_raw = inline_path
                if index >= len(fields):
                    raise ContractError('truncated rename/copy record from git diff')
                new_raw = fields[index]
                index += 1
            else:
                if index + 1 >= len(fields):
                    raise ContractError('truncated rename/copy record from git diff')
                old_raw = fields[index]
                new_raw = fields[index + 1]
                index += 2
            changes.append(Change(status, _decode_path(new_raw), _decode_path(old_raw)))
        else:
            if inline_path is not None:
                path_raw = inline_path
            else:
                if index >= len(fields):
                    raise ContractError('truncated path record from git diff')
                path_raw = fields[index]
                index += 1
            changes.append(Change(status, _decode_path(path_raw)))
    changes.sort(key=lambda item: (item.path, item.status, item.old_path or ''))
    return changes


def _iter_sides(change: Change) -> Tuple[PathSide, ...]:
    if change.status == 'R':
        old_path = change.old_path or ''
        return (
            PathSide(old_path, 'R', change.path, 'old'),
            PathSide(change.path, 'R', old_path, 'new'),
        )
    if change.status == 'C':
        return (PathSide(change.path, 'C', change.old_path, 'new'),)
    return (PathSide(change.path, change.status, None, None),)


def _change_touches(change: Change, target: str) -> bool:
    if change.path == target:
        return True
    if change.status == 'R' and change.old_path == target:
        return True
    return False


def _is_default_ci(path: str) -> bool:
    if path in DEFAULT_CI_FILES:
        return True
    return any(path.startswith(prefix) for prefix in DEFAULT_CI_PREFIXES)


def _is_non_source_asset(path: str) -> bool:
    name = path.rsplit('/', 1)[-1]
    suffix = posixpath.splitext(name)[1].lower()
    return suffix in NON_SOURCE_ASSET_SUFFIXES


def _is_unclassified_project_path(path: str) -> bool:
    if not (path.startswith('Assets/') or path.startswith('Packages/')):
        return False
    return not _is_non_source_asset(path)


class GitRepo:
    def __init__(self, repo_dir: str) -> None:
        root = Path(repo_dir)
        if not root.is_dir():
            raise ContractError('repository directory does not exist: ' + str(root))
        self.root = str(root.resolve())
        self._object_cache: Dict[Tuple[str, str], Optional[Tuple[str, str]]] = {}

    def run(self, args: Sequence[str], check: bool = True) -> subprocess.CompletedProcess:
        command = ['git', '--no-pager', '-C', self.root] + list(args)
        env = os.environ.copy()
        env['GIT_OPTIONAL_LOCKS'] = '0'
        env['GIT_TERMINAL_PROMPT'] = '0'
        env['LC_ALL'] = 'C'
        result = subprocess.run(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=env)
        if check and result.returncode != 0:
            detail = result.stderr.decode('utf-8', 'replace').strip()
            label = str(args[0]) if args else 'command'
            message = 'git ' + label + ' failed'
            if detail:
                message += ': ' + detail
            raise ContractError(message)
        return result

    def resolve_commit(self, rev: str, label: str) -> str:
        if not isinstance(rev, str) or not rev:
            raise ContractError(label + ' SHA is missing')
        if rev.startswith('-'):
            raise ContractError(label + ' must not start with a dash')
        if re.fullmatch(r'0+', rev):
            raise ContractError(
                label + ' SHA is all zeros (new branch or missing event field). No base tree exists; '
                'the workflow cannot infer one. Run locally with an explicit --base <known-commit> --mode push.'
            )
        if rev != 'HEAD' and re.fullmatch(r'[0-9a-fA-F]{7,64}', rev) is None:
            raise ContractError(label + ' must be a commit SHA or HEAD; use an explicit local --base override')
        result = self.run(['rev-parse', '--verify', '--quiet', rev + '^{commit}'], check=False)
        oid = result.stdout.strip().decode('ascii', 'replace')
        if result.returncode != 0 or re.fullmatch(r'[0-9a-f]{40,64}', oid) is None:
            raise ContractError(
                'unknown ' + label + ' commit ' + rev + '. Ensure full history (fetch-depth 0) or pass a valid local base override.'
            )
        return oid

    def resolve_tree(self, commit: str, label: str) -> str:
        result = self.run(['rev-parse', '--verify', '--quiet', commit + '^{tree}'], check=False)
        oid = result.stdout.strip().decode('ascii', 'replace')
        if result.returncode != 0 or re.fullmatch(r'[0-9a-f]{40,64}', oid) is None:
            raise ContractError('unknown tree for ' + label + ' commit ' + commit)
        return oid

    def merge_base(self, base: str, head: str) -> str:
        result = self.run(['merge-base', base, head], check=False)
        oid = result.stdout.strip().decode('ascii', 'replace')
        if result.returncode != 0 or re.fullmatch(r'[0-9a-f]{40,64}', oid) is None:
            raise ContractError(
                'no merge-base between base ' + base + ' and head ' + head + '. Ensure fetch-depth 0 and complete history.'
            )
        return oid

    def diff_changes(self, base: str, head: str) -> List[Change]:
        result = self.run([
            '--literal-pathspecs', 'diff', '--name-status', '-z', '-M', '--no-color',
            '--no-ext-diff', '--no-textconv', base, head, '--',
        ])
        return _parse_name_status(result.stdout)

    def format_candidate(self, base: str, head: str, path: str) -> bool:
        name = path.rsplit('/', 1)[-1]
        suffix = posixpath.splitext(name)[1].lower()
        if suffix in BLOCKED_FORMAT_SUFFIXES:
            return False
        result = self.run([
            '--literal-pathspecs', 'diff', '--quiet', '--ignore-all-space', '--no-color',
            '--no-ext-diff', '--no-textconv', base, head, '--', path,
        ], check=False)
        if result.returncode == 0:
            return True
        if result.returncode == 1:
            return False
        detail = result.stderr.decode('utf-8', 'replace').strip()
        raise ContractError('file-level whitespace diff failed for ' + path + ': ' + detail)

    def object_at(self, commit: str, path: str) -> Optional[Tuple[str, str]]:
        key = (commit, path)
        if key in self._object_cache:
            return self._object_cache[key]
        result = self.run(['rev-parse', '--verify', '--quiet', commit + ':' + path], check=False)
        if result.returncode != 0:
            self._object_cache[key] = None
            return None
        oid = result.stdout.strip().decode('ascii', 'replace')
        if not oid:
            self._object_cache[key] = None
            return None
        type_result = self.run(['cat-file', '-t', oid], check=False)
        if type_result.returncode != 0:
            raise ContractError('failed to read object type for ' + path + ' at ' + commit)
        object_type = type_result.stdout.strip().decode('ascii', 'replace')
        value = (oid, object_type)
        self._object_cache[key] = value
        return value

    def blob_oid(self, commit: str, path: str) -> Optional[str]:
        value = self.object_at(commit, path)
        if value is None or value[1] != 'blob':
            return None
        return value[0]

    def read_blob(self, commit: str, path: str) -> bytes:
        oid = self.blob_oid(commit, path)
        if oid is None:
            raise ContractError('missing blob ' + path + ' at ' + commit)
        return self.run(['cat-file', 'blob', oid]).stdout


def evaluate_repository(repo_dir: str, mode: str, base_ref: str, head_ref: str) -> Tuple[Dict[str, object], int]:
    git = GitRepo(repo_dir)
    head = git.resolve_commit(str(head_ref), 'head')
    base_input = git.resolve_commit(str(base_ref), 'base')
    base = git.merge_base(base_input, head) if mode == 'pr' else base_input
    base_tree = git.resolve_tree(base, 'base')
    head_tree = git.resolve_tree(head, 'head')
    changes = git.diff_changes(base, head)

    base_index_obj = git.object_at(base, INDEX_PATH)
    base_index: Optional[ModuleIndex] = None
    base_index_oid: Optional[str] = None
    if base_index_obj is not None:
        if base_index_obj[1] != 'blob':
            raise ContractError('base index path is not a blob: ' + INDEX_PATH)
        base_index_oid = base_index_obj[0]
        base_index = _parse_index(git.read_blob(base, INDEX_PATH), 'base index ' + base)

    head_index_obj = git.object_at(head, INDEX_PATH)
    if head_index_obj is None:
        raise ContractError('missing index at head ' + head + ': ' + INDEX_PATH)
    if head_index_obj[1] != 'blob':
        raise ContractError('index at head is not a blob: ' + INDEX_PATH)
    head_index_oid = head_index_obj[0]
    head_index = _parse_index(git.read_blob(head, INDEX_PATH), 'head index ' + head)

    reasons_obj = git.object_at(head, REASONS_PATH)
    reasons_oid: Optional[str] = None
    if reasons_obj is not None:
        if reasons_obj[1] != 'blob':
            raise ContractError('review reasons path is not a blob: ' + REASONS_PATH)
        reasons_oid = reasons_obj[0]
    reasons_changed = any(_change_touches(change, REASONS_PATH) for change in changes)
    index_changed = any(_change_touches(change, INDEX_PATH) for change in changes)
    base_reasons: Dict[str, str] = {}
    if reasons_changed:
        base_reasons_obj = git.object_at(base, REASONS_PATH)
        if base_reasons_obj is not None:
            if base_reasons_obj[1] != 'blob':
                raise ContractError('base review reasons path is not a blob: ' + REASONS_PATH)
            base_reasons = _parse_reasons(git.read_blob(base, REASONS_PATH))
    reasons: Dict[str, str] = {}
    if reasons_changed and reasons_oid is not None:
        head_reasons = _parse_reasons(git.read_blob(head, REASONS_PATH))
        reasons = {
            key: value for key, value in head_reasons.items()
            if base_reasons.get(key) != value
        }

    violations: List[Dict[str, str]] = []
    warnings: List[Dict[str, str]] = []

    def fail(code: str, message: str, module: Optional[str] = None, path: Optional[str] = None) -> None:
        violations.append(_finding(code, message, module, path))

    def warn(code: str, message: str, module: Optional[str] = None, path: Optional[str] = None) -> None:
        warnings.append(_finding(code, message, module, path))

    new_legacy: List[str] = []
    downgrades: List[str] = []
    removed_modules: List[str] = []
    removed_pilot_modules: List[str] = []
    ignored_added: List[str] = []
    ignored_removed: List[str] = []
    if base_index is not None:
        for module_id in sorted(base_index.modules):
            if module_id not in head_index.modules:
                removed_modules.append(module_id)
                if base_index.modules[module_id].status == 'pilot':
                    removed_pilot_modules.append(module_id)
        for module_id, module in sorted(head_index.modules.items()):
            old_module = base_index.modules.get(module_id)
            if old_module is None:
                if module.status == 'legacy':
                    new_legacy.append(module_id)
            elif old_module.status == 'pilot' and module.status == 'legacy':
                downgrades.append(module_id)
        ignored_added = sorted(set(head_index.ignored_patterns) - set(base_index.ignored_patterns))
        ignored_removed = sorted(set(base_index.ignored_patterns) - set(head_index.ignored_patterns))

    if base_index is None:
        warn('index_bootstrap', 'No base index exists; this is initial adoption/bootstrap and is reported separately.')
    if index_changed:
        warn('index_changed_review_required', 'The module index changed in this diff; policy changes require manual review.')
    if ignored_added or ignored_removed:
        warn('ignored_paths_changed', 'ignoredPaths changed; verify that no project source is being hidden.')
    for module_id in new_legacy:
        fail('new_legacy_module', 'A new module cannot be added with legacy status after bootstrap.', module=module_id)
    for module_id in downgrades:
        fail('pilot_downgrade', 'A pilot module cannot be downgraded to legacy by a pull request.', module=module_id)
    for module_id in removed_pilot_modules:
        fail('pilot_module_removed', 'A prior pilot module cannot be removed from the index to bypass its contract.', module=module_id)
    for module_id in removed_modules:
        warn('module_removed_from_index', 'A previously indexed module was removed.', module=module_id)
    if reasons_changed and reasons_oid is None:
        warn('review_reasons_deleted', 'review-reasons.json was removed or is absent at head; no rationale can be used.')

    index_changes = {
        'changed': index_changed,
        'bootstrap': base_index is None,
        'ignoredPathsAdded': ignored_added,
        'ignoredPathsRemoved': ignored_removed,
        'newLegacyModules': new_legacy,
        'pilotDowngrades': downgrades,
        'removedModules': removed_modules,
        'removedPilotModules': removed_pilot_modules,
        'reviewReasonsChanged': reasons_changed,
    }

    source_hits: Dict[str, List[SourceHit]] = {}
    test_changes: Dict[str, Set[str]] = {}
    doc_changes: Dict[str, Set[str]] = {}
    ignored_findings: Set[Tuple[str, str]] = set()
    unmapped: Set[str] = set()
    unrelated: Set[str] = set()
    format_cache: Dict[str, bool] = {}
    ci_self_changed = False

    for change in changes:
        for side in _iter_sides(change):
            path = side.path
            if path in (INDEX_PATH, REASONS_PATH):
                continue
            if _is_default_ci(path):
                ci_self_changed = True
                ignored_findings.add((path, 'default-ci'))
                continue
            use_base = side.side == 'old' or side.status == 'D'
            if use_base and base_index is not None:
                mapping_index = base_index
                if mapping_index.ignored_matches(path):
                    ignored_findings.add((path, 'index-ignored'))
                    continue
            else:
                mapping_index = head_index
                head_ignored = mapping_index.ignored_matches(path)
                if head_ignored:
                    if base_index is None:
                        ignored_findings.add((path, 'bootstrap-index-ignored'))
                    elif base_index.ignored_matches(path):
                        ignored_findings.add((path, 'index-ignored'))
                    else:
                        ignored_findings.add((path, 'head-index-new-ignore'))
                        fail(
                            'new_ignored_path_suppresses_change',
                            'A newly added ignoredPaths rule hides a changed path that was not ignored by the base index; '
                            'this requires explicit review and cannot silently suppress the change in the same snapshot.',
                            path=path,
                        )
                    continue
            source_modules = mapping_index.source_modules(path)
            test_modules = mapping_index.test_modules(path)
            docs_owner = mapping_index.docs_owner(path)
            if len(source_modules) > 1:
                fail(
                    'ambiguous_module_mapping',
                    'Source path matches multiple modules: ' + ', '.join(source_modules),
                    path=path,
                )
            if source_modules:
                change_kind = 'behavioral'
                if side.status == 'M' and side.side is None:
                    if path not in format_cache:
                        format_cache[path] = git.format_candidate(base, head, path)
                    if format_cache[path]:
                        change_kind = 'format-candidate'
                for module_id in source_modules:
                    source_hits.setdefault(module_id, []).append(
                        SourceHit(side.path, side.status, side.other_path, side.side, change_kind)
                    )
            if test_modules:
                for module_id in test_modules:
                    test_changes.setdefault(module_id, set()).add(path)
            if docs_owner is not None:
                doc_changes.setdefault(docs_owner, set()).add(path)
            if _is_unclassified_project_path(path) and not source_modules and not test_modules and docs_owner is None:
                unmapped.add(path)
            if not source_modules and not test_modules and docs_owner is None and not _is_unclassified_project_path(path):
                unrelated.add(path)

    if ci_self_changed:
        warn(
            'ci_self_change_review_required',
            'ModuleCI workflow or tooling changed; manual review is required and no model review is invoked.',
        )

    for path in sorted(unmapped):
        fail(
            'unmapped_source',
            'Relevant project source under Assets or Packages is not matched by any module and is not explicitly ignored.',
            path=path,
        )

    impacted_ids = sorted(set(source_hits.keys()) | set(test_changes.keys()) | set(doc_changes.keys()))
    impacted_manifests: List[Dict[str, object]] = []
    source_ids: Set[str] = set()
    blocked_ids: List[str] = []

    for module_id in impacted_ids:
        module = head_index.modules.get(module_id)
        if module is None and base_index is not None:
            module = base_index.modules.get(module_id)
        if module is None:
            fail('unknown_impacted_module', 'Impacted module is absent from both indexes.', module=module_id)
            continue
        dedup_hits: Dict[Tuple[str, str, str, str, str], SourceHit] = {}
        for hit in source_hits.get(module_id, []):
            key = (hit.path, hit.status, hit.other_path or '', hit.side or '', hit.change_kind)
            dedup_hits[key] = hit
        entries = [dedup_hits[key] for key in sorted(dedup_hits)]
        source_json = []
        for hit in entries:
            item = {'path': hit.path, 'status': hit.status, 'changeKind': hit.change_kind}
            if hit.other_path is not None:
                item['otherPath'] = hit.other_path
            if hit.side is not None:
                item['side'] = hit.side
            source_json.append(item)

        changed_tests = sorted(test_changes.get(module_id, set()))
        changed_docs = sorted(doc_changes.get(module_id, set()))
        required_docs = sorted(module.docs_paths)
        valid_docs = []
        for docs_path in changed_docs:
            if docs_path in module.docs_paths and git.blob_oid(head, docs_path) is not None:
                valid_docs.append(docs_path)
        for docs_path in required_docs:
            if git.blob_oid(head, docs_path) is None:
                if module.status == 'pilot':
                    fail(
                        'missing_doc_target',
                        'A docsPaths target for an impacted pilot module does not exist as a file at head.',
                        module=module_id,
                        path=docs_path,
                    )
                else:
                    warn(
                        'missing_doc_target',
                        'A docsPaths target for an impacted legacy module does not exist as a file at head.',
                        module=module_id,
                        path=docs_path,
                    )

        reason_supplied = bool(entries) and module_id in reasons
        if not entries:
            source_kind = 'none'
        elif all(hit.change_kind == 'format-candidate' for hit in entries):
            source_kind = 'format-candidate'
        else:
            source_kind = 'behavioral'

        if module.status == 'pilot' and entries and not valid_docs and not reason_supplied:
            if source_kind == 'format-candidate':
                fail(
                    'format_candidate_requires_docs_or_reason',
                    'Whitespace-only changes are only unverified candidates; provide module documentation or an explicit '
                    'rationale in review-reasons.json changed in this diff. Manual review remains required.',
                    module=module_id,
                )
            else:
                fail(
                    'behavior_change_requires_docs_or_reason',
                    'Pilot module source changed without a matching docs change or an explicit current-diff rationale.',
                    module=module_id,
                )
        if any(hit.change_kind == 'format-candidate' for hit in entries):
            warn(
                'format_candidate_unverified',
                'git diff --ignore-all-space found no whitespace-insensitive difference, but this is not semantic proof: '
                'string literals, preprocessor lines, and YAML must be verified manually.',
                module=module_id,
            )
        if module.status == 'legacy' and (entries or changed_tests):
            warn(
                'legacy_module_alert',
                'Legacy module changed: alert only, deterministic documentation gate is not enforced; manual review is still pending.',
                module=module_id,
            )
        if entries and not changed_tests:
            warn(
                'tests_not_changed',
                'No changed test matched the module testPaths patterns; review test impact using the listed patterns.',
                module=module_id,
            )

        dependency_docs = []
        for dependency_id in sorted(module.dependencies):
            dependency = head_index.modules.get(dependency_id)
            if dependency is None and base_index is not None:
                dependency = base_index.modules.get(dependency_id)
            if dependency is None:
                warn(
                    'missing_dependency_module',
                    'A direct dependency module is absent from both indexes.',
                    module=module_id,
                )
                continue
            dependency_paths = sorted(dependency.docs_paths)
            dependency_docs.append({'module': dependency_id, 'paths': dependency_paths})
            for dependency_path in dependency_paths:
                if git.blob_oid(head, dependency_path) is None:
                    warn(
                        'missing_dependency_doc',
                        'A direct dependency docs target is missing at head.',
                        module=module_id,
                        path=dependency_path,
                    )

        if module.status == 'legacy' and (entries or changed_tests or changed_docs):
            review_state = 'legacy_alert'
        elif entries:
            if valid_docs:
                review_state = 'docs_changed'
            elif reason_supplied:
                review_state = 'reason_only'
            else:
                review_state = 'blocked'
                blocked_ids.append(module_id)
        elif changed_tests:
            review_state = 'tests_only'
        else:
            review_state = 'docs_only'

        if entries:
            source_ids.add(module_id)
        impacted_manifests.append({
            'id': module_id,
            'status': module.status,
            'sourceChanges': source_json,
            'sourceChangeKind': source_kind,
            'changedDocs': changed_docs,
            'validChangedDocs': sorted(valid_docs),
            'requiredDocs': required_docs,
            'docsSatisfied': bool(valid_docs),
            'reasonSupplied': reason_supplied,
            'changedTests': changed_tests,
            'testPatterns': sorted(module.test_patterns),
            'dependencyDocs': dependency_docs,
            'reviewState': review_state,
        })

    if reasons_changed:
        for reason_id in sorted(reasons):
            if reason_id not in source_ids:
                fail(
                    'stale_review_reason',
                    'A changed rationale was supplied for a module without a source change in this snapshot and was ignored.',
                    module=reason_id,
                )
        if not source_ids:
            warn(
                'review_reasons_without_source_change',
                'review-reasons.json changed without any impacted source module; the rationale is stale for this diff.',
            )
    elif reasons_oid is not None and blocked_ids:
        warn(
            'review_reasons_not_in_current_diff',
            'An existing review-reasons.json was not changed in this diff and cannot justify a missing docs change.',
        )

    review_required = bool(impacted_manifests) or index_changed or bool(unmapped) or reasons_changed or ci_self_changed
    review_status = 'pending' if review_required else 'not_required'
    violations = _dedupe_findings(violations)
    warnings = _dedupe_findings(warnings)
    deterministic_status = 'fail' if violations else 'pass'

    changed_json = []
    for change in changes:
        item = {'status': change.status, 'path': change.path}
        if change.old_path is not None:
            item['oldPath'] = change.old_path
        changed_json.append(item)

    ignored_json = [
        {'path': path, 'reason': reason}
        for path, reason in sorted(ignored_findings)
    ]
    base_info = {
        'commit': base,
        'tree': base_tree,
        'indexBlob': base_index_oid,
        'bootstrap': base_index is None,
    }
    head_info = {
        'commit': head,
        'tree': head_tree,
        'indexBlob': head_index_oid,
    }

    digest_view = {
        'toolVersion': TOOL_VERSION,
        'schemaVersion': SCHEMA_VERSION,
        'base': base_info,
        'head': head_info,
        'reasonsBlob': reasons_oid,
        'changedPaths': changed_json,
        'indexChanges': index_changes,
        'impactedModules': impacted_manifests,
        'violations': [_finding_identity(item) for item in violations],
        'warnings': [_finding_identity(item) for item in warnings],
        'deterministicStatus': deterministic_status,
        'reviewStatus': review_status,
    }
    digest = 'sha256:' + _sha256_json(digest_view)

    manifest: Dict[str, object] = {
        'schemaVersion': SCHEMA_VERSION,
        'toolVersion': TOOL_VERSION,
        'base': base_info,
        'head': head_info,
        'reasonsBlob': reasons_oid,
        'changedPaths': changed_json,
        'ignoredChanges': ignored_json,
        'unmappedSource': sorted(unmapped),
        'unrelatedPaths': sorted(unrelated),
        'indexChanges': index_changes,
        'impactedModules': impacted_manifests,
        'violations': violations,
        'warnings': warnings,
        'deterministicStatus': deterministic_status,
        'reviewStatus': review_status,
        'reviewRequired': review_required,
        'semanticReview': 'not_performed',
        'digest': digest,
    }
    return manifest, 1 if violations else 0


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = argparse.ArgumentParser(description='Evaluate the deterministic module documentation contract.')
    parser.add_argument('--repo', default='.', help='Git repository root')
    parser.add_argument('--mode', choices=('push', 'pr'), default='push', help='pr uses base/head merge-base; push uses the supplied base')
    parser.add_argument('--base', required=True, help='Base commit SHA (or an explicit local override)')
    parser.add_argument('--head', default='HEAD', help='Head commit SHA or HEAD')
    parser.add_argument('--output', help='Write JSON manifest to this path')
    args = parser.parse_args(argv)

    output_path = Path(args.output) if args.output else None
    if output_path is not None and output_path.exists() and output_path.is_file():
        output_path.unlink()

    try:
        manifest, exit_code = evaluate_repository(args.repo, args.mode, args.base, args.head)
    except ContractError as exc:
        sys.stderr.write('module-contract: error: ' + str(exc) + NL)
        return 2

    text = json.dumps(manifest, indent=2, sort_keys=True, ensure_ascii=True) + NL
    if output_path is not None:
        output_path.parent.mkdir(parents=True, exist_ok=True)
        with output_path.open('w', encoding='utf-8', newline=NL) as handle:
            handle.write(text)
        sys.stdout.write(
            'module-contract: deterministic={} review={} digest={}'.format(
                manifest['deterministicStatus'], manifest['reviewStatus'], manifest['digest']
            ) + NL
        )
    else:
        sys.stdout.write(text)
    return exit_code


if __name__ == '__main__':
    sys.exit(main())
