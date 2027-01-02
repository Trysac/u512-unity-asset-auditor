# unity-asset-auditor

> **Level: L2.** Tested on 2027-01-01 with Unity 6000.3.27f1 with URP, on Windows. CI does not run the engine. Cases, results and limits: [evidence/2027-01-01](evidence/2027-01-01/README.md).

Audits a Unity project from its text files: textures larger than a configured size, textures without compression, and `guid:` references to assets that no `.meta` file declares. The audit runs in CI without a Unity installation, because Unity stores these facts in `.meta`, scene and prefab files.

## Installation

The package is not published to NuGet. Install from the repository:

```
git clone https://github.com/Trysac/u512-unity-asset-auditor
dotnet add <your project>.csproj reference u512-unity-asset-auditor/src/Library.csproj
```

The library targets .NET 10 and uses only the base class library.

## Usage

```csharp
using Trysac.UnityAssetAuditor;

var findings = AssetAuditor.Audit("MyUnityProject", new AuditOptions { MaxTextureSize = 2048 });
Console.Write(AssetAuditor.ToText(findings));
```

`AssetAuditor.Audit(projectPath, options)` reads `Assets/**` and returns `Finding` records ordered by path, then code, then line. The same project gives byte-identical output from `AssetAuditor.ToJson` on every run.

## Public API

- `AssetAuditor.Audit(string projectPath, AuditOptions? options = null)`: returns `IReadOnlyList<Finding>`.
- `AssetAuditor.ToText(IEnumerable<Finding>)` and `AssetAuditor.ToJson(IEnumerable<Finding>)`: formatted reports.
- `AuditOptions`: `MaxTextureSize` (default 2048), `IgnoredGuids`, `IgnoreFile`, `MaxFileBytes` (default 16 MiB), `MaxFiles` (default 200000).
- `AssetAuditorException` with a stable `Code` (see `ErrorCodes`); messages are at most 200 characters.

| Code | Meaning |
|---|---|
| `TEXTURE_TOO_LARGE` | a `.meta` has `maxTextureSize` above `AuditOptions.MaxTextureSize` |
| `TEXTURE_UNCOMPRESSED` | a `.meta` has `textureCompression: 0` |
| `BROKEN_REFERENCE` | a `guid:` in a `.unity`, `.prefab`, `.asset` or `.mat` file that no `.meta` declares; file and 1-based line are given |
| `DUPLICATE_GUID` | two or more `.meta` files declare the same GUID; the message names the paths |
| `SKIPPED_BINARY` | a scene, prefab, asset or material is binary-serialized and was not audited |
| `SKIPPED_TOO_LARGE` | a file is above `AuditOptions.MaxFileBytes` and was not read |

While a `.meta` file is skipped for size, its GUID is unknown, so `BROKEN_REFERENCE` is not reported for the whole project.

The built-in GUIDs `0000000000000000e000000000000000` and `0000000000000000f000000000000000` are never reported. GUIDs that belong to packages can be listed, one per line with `#` comments, in `.unity-asset-auditor-ignore` in the project root, in the file named by `AuditOptions.IgnoreFile`, or in `AuditOptions.IgnoredGuids`. The ignore list affects `BROKEN_REFERENCE` only.

Limits: a project with more files than `MaxFiles` raises `TOO_MANY_FILES`; directory depth is limited to 64; links are not followed, except a linked package directly under `Packages`.

## Command line

```
dotnet run --project cli -- <path> --format text|json [--max-texture-size <pixels>] [--ignore-file <file>] [--limits <file>]
```

`--format json` writes a `tool-report.v1` document, described in [docs/REPORT.md](docs/REPORT.md). Exit code 0 means no error finding, 1 means at least one error finding, 2 means a usage or configuration error, 3 means `Assets` has no file to examine. When `<path>` has no `Assets` folder, standard error gets `error: no Assets folder in <path>`.

Texture settings are read per block of `platformSettings` and every finding names the platform. A GUID declared under `Packages` or `Library/PackageCache` is not a broken reference.

## Limitations

- The unit tests use hand-written files. The auditor was also run on a project generated and imported by Unity 6000.3.27f1 with `bench/SeedDefects.cs`: it reported exactly the four seeded defects of `bench/expected.json` and nothing on the material that references an official package.
- Open the project in Unity once before the audit: without `Library/PackageCache`, references to official packages are reported as broken.
- Binary-serialized files are reported as skipped, never as clean.
- Flow-style `platformSettings` and other formats that are not read are listed in [docs/LIMITATIONS.md](docs/LIMITATIONS.md).
- Folders and files starting with `.` or ending with `~` are skipped, as Unity does.
- Out of scope: editor windows, changing assets, reading pixels.

## Security

The threat model and its limits are described in [docs/SECURITY.md](docs/SECURITY.md).

## How to verify

```
dotnet restore Library.sln --locked-mode
dotnet test Library.sln
dotnet run --project scripts/Check --
```

The tests use no network and no remote service.

## License

MIT.
