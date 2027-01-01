# Module CI contract

This directory provides the deterministic module documentation gate and its tests. The workflow is `.github/workflows/module-contract.yml`; the existing `recycle-lint.yml` workflow is untouched.

## Workflow and base resolution

The hosted workflow runs on `push` and `pull_request` updates, uses `ubuntu-latest`, Python 3, and `actions/checkout@v4` with `fetch-depth: 0`. It has read-only `contents` permission, no secrets, no model or hosted review API, and never uses `pull_request_target`. Checkout selects the exact PR head SHA (or `github.sha` for push), and the fixture tests run in a separate step before the contract command so the tested and evaluated snapshots align.

For pull requests the CLI receives `github.event.pull_request.base.sha` and `github.event.pull_request.head.sha`; `--mode pr` resolves the base to their merge-base. For pushes it receives `github.event.before` and `github.sha`; the before commit is used directly. Missing, all-zero, or unknown commits/trees fail with exit code 2 rather than claiming that nothing changed. In particular, a new-branch push has an all-zero `event.before`. CI cannot invent a trusted base, so local validation uses an explicit override:

```
python3 Tools/ModuleCI/module_contract.py --repo . --mode push --base <known-commit-sha> --head HEAD
```

For a local PR-style comparison use `--mode pr --base <target-sha> --head <pr-head-sha>`.

A pull request is untrusted. The workflow uses `pull_request`, not `pull_request_target`, disables persisted checkout credentials, and grants only read access. Because the workflow executes repository code, branch protection should also review changes to `.github/workflows/module-contract.yml` and `Tools/ModuleCI/`.

The artifact contains only the JSON manifest (paths, statuses, patterns, findings, and digest). Source file contents, diffs, and rationale text are not written to the artifact. The script itself uses subprocess argv, `git diff --name-status -z -M`, file-level `git diff --quiet` checks, and exact Git object lookups. It never scans the repository tree.

## Index contract

The index is read from `Docs/Engineering/MODULES.json` at HEAD. Missing or invalid index data is a hard error. Shape:

```json
{
  "schemaVersion": 1,
  "modules": [
    {
      "id": "sample",
      "title": "Sample module",
      "sourcePaths": ["Assets/Sample/**"],
      "docsPaths": ["Docs/Sample.md"],
      "testPaths": ["Assets/Tests/Sample/**"],
      "status": "pilot",
      "dependencies": ["other-module"]
    }
  ],
  "ignoredPaths": ["Assets/ThirdParty/**"]
}
```

`dependencies` is optional. Module ids match `[A-Za-z0-9][A-Za-z0-9_.-]*`. Paths are repository-relative, use `/` even on Windows, and reject absolute paths, drive letters, empty segments, `.`/`..`, and backslashes. `docsPaths` are exact paths and must be unique across modules. Pilot modules require non-empty `docsPaths` and `testPaths`; legacy modules may leave them empty.

Glob semantics for `sourcePaths`, `testPaths`, and `ignoredPaths`:

- `*` matches any run of characters except `/` inside one segment; `?` matches one such character; bracket classes follow case-sensitive `fnmatchcase` segment matching.
- `**` is valid only as a complete segment and matches zero or more complete path segments. Thus `Assets/**/*.cs` matches both `Assets/Foo.cs` and `Assets/A/B/Foo.cs`.
- Braces and backslash escapes are not supported. Dotfiles are not special. Matching is case-sensitive and covers the complete path.

Changed paths under `Assets/` or `Packages/` are treated conservatively. Ordinary art, media, engine, and `.meta` assets from the explicit non-source allowlist are unrelated unless mapped. Every other path, including recognized code/shader suffixes such as `.cs`, `.asmdef`, `.shader`, `.hlsl`, `.cg`, `.glsl`, `.metal`, `.uss`, and `.yaml`, must match a module or an explicit ignore rule; unknown code extensions cannot silently pass. Otherwise the run fails with `unmapped_source`, and an ambiguous match also fails. Old/deleted/rename-old sides are classified with the base index, while new/modified/added sides use the head index; when no base index exists the bootstrap fallback is explicit and reported as `index_bootstrap`. A cross-module rename flags both modules, and deletions are evaluated too.

`ignoredPaths` applies only from the index at HEAD. If a newly added or changed ignore rule hides a changed path that the base index did not ignore, the run fails with `new_ignored_path_suppresses_change`. Changing the index is also reported for manual review. Fixed self-CI paths (`.github/workflows/module-contract.yml` and `Tools/ModuleCI/`) are always skipped as CI plumbing; they cannot be used to hide project source.

A legacy module produces an alert warning and review remains pending, but the pilot documentation gate does not block it. Legacy tests/docs paths may be empty, and a missing legacy docs target warns rather than fails. When a base index exists, adding a new legacy module, changing an existing pilot module to legacy, or removing a prior pilot module is a deterministic violation. Moving pilot-owned source into an existing legacy module still evaluates the old side against the former pilot contract. With no base index the manifest reports bootstrap explicitly and does not treat the initial adoption modules as new legacy entries.

## Gate and review reasons

For an impacted pilot module, changed project source requires either a changed file from that same module's `docsPaths` or a current-diff per-module rationale. Docs belonging to another module, or only to a direct dependency, never satisfy the gate. Deleted or changed `docsPaths` make the owning module impacted, and every pilot `docsPaths` target of an impacted module must exist as a blob at HEAD; a missing target fails, while a missing legacy target warns. Test-only and docs-only changes make their owning module impacted and keep review pending.

Rationales live in `Tools/ModuleCI/review-reasons.json`:

```json
{
  "schemaVersion": 1,
  "reasons": {
    "sample": "Why this change has no documentation change."
  }
}
```

This file is considered only when it appears in the base-to-head diff. Within a changed file, only entries that are newly added or whose value changed relative to the base blob are current; unchanged inherited entries are ignored even when the file itself was touched. A changed rationale for a module without an impacted source change is a stale violation, and any reasons edit keeps review required/pending. The manifest exposes the head `reasonsBlob` Git blob id and only a boolean per module, never rationale text.

Changed tests matching `testPaths` are reported together with the exact patterns. Absence of a changed test is review guidance only, never a blind deterministic requirement. Direct dependency documentation paths are listed as review context one hop only; transitive dependencies are not traversed.

Whitespace handling is deliberately conservative. A file-level `git diff --ignore-all-space` match is labelled `format-candidate`, never semantic proof. It still requires module docs or a current-diff rationale, and `format_candidate_unverified` warns that string literals, preprocessor lines, and manual checks remain necessary. YAML files are never classified as format-only candidates. With a rationale, a format candidate can pass the deterministic check, but the review status stays pending.

## Manifest and digest

The JSON manifest contains base/head commits, trees and index blob ids plus top-level `reasonsBlob`; changed paths and statuses; ignored changes; impacted module ids with source changes, changed docs, required docs, changed tests, test patterns, and direct dependency docs; deterministic violations and warnings; `deterministicStatus` (`pass` or `fail`); `reviewStatus` (`pending` or `not_required`); `reviewRequired`; `semanticReview` set to `not_performed`; and `digest`. CI self-path changes are ignored for source classification but keep manual review required and never call a model.

The digest is SHA-256 over canonical JSON containing the base/head commits and trees, index and reasons blob ids, changed path statuses, impacted module path data, findings, and deterministic/review statuses. It does not depend on the checkout path, so identical snapshots produce the same cache key.

The tool never declares semantic completion, never merges, and never changes code. Review is supplied and verified by humans or by a future adapter that consumes the digest and manifest. Such an adapter is intentionally deferred and not part of this change.

## Local checks

Run the fixture-based stdlib tests without touching the real repository:

```
python3 -m unittest discover -s Tools/ModuleCI -p 'test_*.py' -v
```

They create temporary Git repositories and exercise behavior without documentation, format candidates with and without a current-diff reason, matching docs, unknown/art source classification, cross-module renames and deletions with base-index ownership, removed pilot modules, docs-target deletion, test-only/docs-only review, legacy empty paths and missing docs warnings, pilot downgrade, bootstrap and invalid-schema hard errors, no-diff and unrelated changes, per-key stale reasons and reasons-only edits, digest stability, direct-only dependency docs, new ignore suppression, YAML whitespace, and CI self changes. The workflow YAML can be syntax-reviewed locally; hosted Actions execution is not claimed by these local tests.

Hosted validation on PR #2 passed all fixtures and the deterministic check ([positive run](https://github.com/BoyLei/LGameFrameWork/actions/runs/53092929359)); an isolated negative push that removed the pilot document failed as expected ([negative run](https://github.com/BoyLei/LGameFrameWork/actions/runs/53093009316)). A branch-creation push with no valid before commit fails closed; do not treat that failure as positive review or bypass the required check. Keep test-only branch creation separate from a candidate PR head SHA to avoid sharing the same GitHub check context.
