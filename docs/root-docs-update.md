# Text for the root files

The maintainer copies these blocks; the factory cannot write the root files.

## README.md (add under the usage section)

```
### Command

    dotnet run --project cli -- <project> --format json [--max-texture-size 2048] [--ignore-file <file>] [--limits <file>]

`--format json` writes a `tool-report.v1` document (see docs/REPORT.md). Exit codes: 0 pass or advisory, 1 error finding, 2 usage or configuration, 3 Assets has no file.

Texture settings are read per block of `platformSettings` and every finding names the platform. GUIDs declared under `Packages` or `Library/PackageCache` are not broken references. What the auditor cannot read is in docs/LIMITATIONS.md.

bench/SeedDefects.cs is an editor script that seeds a new Unity project with known defects; bench/expected.json lists the expected findings. The repository tests use handwritten files that reproduce them; the script has not been run by the tests.
```

## llms.txt (add a line)

```
- cli/ holds the console entry point; src/ holds the library. Report contract: schemas/c5-tool-report.v1.schema.json. Limits: docs/LIMITATIONS.md.
```

## AGENTS.md (replace the folder map rows)

```
| `src/` | The library (`Library.csproj`, netstandard2.1 and net10.0). |
| `cli/` | The console project (`Cli.csproj`) with the entry point. |
| `bench/` | Unity editor script that seeds defects and the expected findings (not compiled by dotnet). |
| `schemas/` | The C5 report schema. |
```
