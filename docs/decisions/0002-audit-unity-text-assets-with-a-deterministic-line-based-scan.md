# Audit Unity text assets with a deterministic line-based scanner

Status: accepted (generated, pending human review)

## Context

Unity stores texture import settings, GUID declarations and references in text .meta, scene, prefab, asset and material files. CI needs an audit without the editor. Binary-serialized assets cannot be read this way, and the repository has a single library project.

## Decision

Scan files line by line with anchored regular expressions in two passes: first .meta files (declared GUIDs and texture settings), then scene-like files (references). Report binary-serialized or oversized files as SKIPPED_BINARY or SKIPPED_TOO_LARGE findings instead of treating them as clean. Sort findings totally (path, code, line, message) and write JSON by hand so output is byte-identical. Keep the CLI logic in the library (AssetAuditorCli, Program.Main) and test it as a separate process through a .NET startup hook.

## Consequences

No dependencies and no YAML parser; the audit is deterministic and bounded by file size, file count and depth limits. Only the key lines the audit needs are understood, so platform overrides are not interpreted. Projects with binary assets exit with 1 because skipped files are findings. There is no standalone executable until a console project is added by a maintainer.
