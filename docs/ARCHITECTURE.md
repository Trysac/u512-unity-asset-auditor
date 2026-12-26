# Architecture

`unity-asset-auditor` is one library (`Trysac.UnityAssetAuditor`) with no dependencies outside the base class library.

## Flow

1. `AssetAuditor.Audit` validates the options and checks that `<project>/Assets` exists.
2. The ignore list is built from `AuditOptions.IgnoredGuids` and the ignore file.
3. Files under `Assets` are listed (depth limit 64, symbolic links not followed, hidden and `~` entries skipped, file count limit) and sorted by ordinal path.
4. Pass one reads every `.meta`: it records the declared GUID and checks the `maxTextureSize` and `textureCompression` lines.
5. Pass two reads `.unity`, `.prefab`, `.asset` and `.mat` files. A file that is not valid UTF-8 text is reported as `SKIPPED_BINARY`. Each `guid:` reference is collected with its line.
6. References are resolved against the GUIDs declared in step 4, the built-in GUIDs and the ignore list. Duplicate declarations are reported.
7. Findings are sorted by path, code, line and message, which makes the output deterministic.

## Design choices

- The scanner is line based with anchored regular expressions that have a match timeout; no YAML parser is used.
- Limits: `MaxFileBytes` (larger files are skipped and reported), `MaxFiles` (typed error), directory depth 64.
- One error type, `AssetAuditorException`, with stable codes in `ErrorCodes`; finding codes are in `FindingCodes`.
- `AssetAuditorCli` holds the command logic and `Program.Main` the process entry point. Both live in the library because the repository has a single project.
- Output is written with `Utf8JsonWriter` and plain text, so two runs are byte-identical.
