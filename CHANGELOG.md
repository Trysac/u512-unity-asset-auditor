# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Add `AssetAuditor.Audit`, `AuditOptions`, `Finding` and the `unity-asset-auditor` command to audit Unity text assets for oversized or uncompressed textures, broken GUID references and duplicate GUIDs, with text and JSON output.
- The library targets netstandard2.1 as well as net10.0, so a Unity project can reference it.
- Add the `cli/` console project that builds the `unity-asset-auditor` executable.
- Initial project structure from the factory utility template.

### Changed

- The 64-level directory limit is applied by the library itself; the limit does not change.
