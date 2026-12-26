# Testing

## Running

```sh
dotnet test Library.sln                # xUnit tests
dotnet run --project scripts/Check --  # the gates
```

## Test files

Tests live in `tests/`, namespace `Trysac.UnityAssetAuditor.Tests`:

- `TextureAuditTests.cs`: `TEXTURE_TOO_LARGE` at 4096 against the default limit 2048, no finding at 2048, and `TEXTURE_UNCOMPRESSED` for `textureCompression: 0`.
- `ReferenceAuditTests.cs`: `BROKEN_REFERENCE` with file and line, the built-in GUIDs being ignored, and `DUPLICATE_GUID` naming both paths.
- `ReferenceOracleTests.cs`: property-style checks against a seeded generator oracle; no FsCheck dependency.
- `IgnoreAndOptionsTests.cs`: ignore file, `IgnoredGuids`, option validation and the file size limit.
- `OutputTests.cs`: text and JSON formatting and byte-identical output across runs.
- `ExceptionTests.cs`: `AssetAuditorException` codes and message truncation.
- `CliTests.cs`: `AssetAuditorCli.Run` exit codes 0, 1 and 2 and the messages on standard error.
- `CliProcessTests.cs`: starts the CLI as a separate process on a fixture project and checks that the output contains `TEXTURE_TOO_LARGE` and the exit code is 1.
- `StartupHook.cs`: the .NET startup hook that routes the child process to `Program.Main`.
- `TempProject.cs` and `Fixtures.cs`: helpers that create temporary Unity-style projects.

## Policy

- Tests exercise the public API and assert returned values, thrown exceptions and their codes.
- Tests are deterministic: no network, no wall clock, no dependence on test order.
- Each bug fix starts with a failing test that reproduces it.
