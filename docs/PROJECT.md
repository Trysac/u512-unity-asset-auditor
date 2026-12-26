# Project record

## Objective

Audit a Unity project from its text files for oversized textures, missing texture compression and broken GUID references, without a Unity installation, so that the check can run in CI.

## Scope

- In scope: the public API documented in [README.md](../README.md): `AssetAuditor.Audit`, `AuditOptions`, `Finding`, `AssetAuditorException`, the text and JSON formatters, and the command line `unity-asset-auditor`.
- Out of scope: editor windows, binary-serialized assets (reported as skipped), changing assets, reading texture pixels, and any dependency outside the base class library.

## Timeline

| Date | Event                                                 |
| ---- | ----------------------------------------------------- |
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric                  | Value               |
| ----------------------- | ------------------- |
| Tokens (input / output) | 355791 / 92475      |
| Hours (human)           | pending measurement |
| Cost (USD)              | 0.6909              |
