# unity-asset-auditor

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

Limits: a project with more files than `MaxFiles` raises `TOO_MANY_FILES`; directory depth is limited to 64; symbolic links are not followed.

## Command line

The library project builds the command when its output type is set to an executable:

```
dotnet build src/Library.csproj -c Cli -p:OutputType=Exe -p:UseAppHost=false -o out
dotnet out/Trysac.UnityAssetAuditor.dll <path> --format text|json [--max-texture-size <pixels>] [--ignore-file <file>]
```

Exit code 0 means no findings, 1 means findings, 2 means an error. When `<path>` has no `Assets` folder, standard error gets `error: no Assets folder in <path>`.

There is no separate console project: the entry point is `Trysac.UnityAssetAuditor.Program.Main` inside the library. The test suite starts it as a separate process through a .NET startup hook (`tests/StartupHook.cs`) and checks output and exit code.

## Limitations

- Tested on hand-written fixture files in Unity text format, not inside the Unity editor.
- Binary-serialized files are reported as skipped, never as clean.
- Texture settings are read from `maxTextureSize` and `textureCompression` lines of any `.meta`; platform overrides are not interpreted.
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
