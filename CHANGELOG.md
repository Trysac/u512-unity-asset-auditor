# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Add the results of the engine run of 2027-01-01 in `evidence/`, and state the tested level and engine in the README.
- Read texture settings per `platformSettings` block with the platform named in each finding, resolve GUIDs from `Packages` and `Library/PackageCache`, write a `tool-report.v1` JSON report with exit codes 0 to 3 and `--limits`, and add `bench/SeedDefects.cs` with `bench/expected.json`.
- Add `AssetAuditor.Audit`, `AuditOptions`, `Finding` and the `unity-asset-auditor` command to audit Unity text assets for oversized or uncompressed textures, broken GUID references and duplicate GUIDs, with text and JSON output.
- The library targets netstandard2.1 as well as net10.0, so a Unity project can reference it.
- Add the `cli/` console project that builds the `unity-asset-auditor` executable.
- Initial project structure from the factory utility template.

### Changed

- The 64-level directory limit is applied by the library itself; the limit does not change.

### Fixed

- Write the command line output as UTF-8 on Windows when it is redirected to a file.
