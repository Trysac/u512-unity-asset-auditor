# Security notes

## Threat model

`Trysac.UnityAssetAuditor` is a library that reads files under a project folder and writes text or JSON. It makes no network calls and writes no files.

Defended:

- **Untrusted input**: options and GUID strings are validated; invalid values raise `AssetAuditorException` with a stable code (`INVALID_OPTIONS`, `INVALID_IGNORE_FILE`, `IGNORE_FILE_NOT_FOUND`, `IGNORE_FILE_TOO_LARGE`).
- **Oversized input**: files above `MaxFileBytes` are not read and are reported as `SKIPPED_TOO_LARGE`; the ignore file is subject to the same limit; more than `MaxFiles` files raises `TOO_MANY_FILES`.
- **Deep trees**: directory recursion is limited to 64 levels.
- **Links and hidden entries**: reparse points (symbolic links) and hidden or system entries are skipped, except a linked package directly under `Packages` or `Library/PackageCache`, whose `.meta` files are read for their GUIDs; entries starting with `.` or ending with `~` are skipped as Unity does.
- **Regular expression cost**: all patterns are anchored or bounded and have a 2000 ms match timeout.
- **Silent false negatives**: binary-serialized files and oversized files are reported as skipped findings, not as clean.

Not defended:

- The library does not sandbox file access: any readable path under `Assets` is read, and symbolic links are not followed only for entries that the enumeration reports as reparse points.
- Files are read fully into memory up to `MaxFileBytes` each; total memory is not limited.
- Text-format parsing is line based. Hostile files can produce misleading findings, but the library does not execute any content.
- Platform overrides of texture settings are not interpreted.
- Race conditions: files changed during the audit may be read in an inconsistent state.

## Supply chain

The library has no package dependencies. Lock files, dependency scanning and workflow pinning are described in the repository factory gates; none of them is a runtime protection.

## Publishing

The package is not published to NuGet. Releases are git tags.

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
