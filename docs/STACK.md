# Stack

## Used

| Tool | Why |
|---|---|
| .NET 10 + C# 14 | `net10.0`, nullable reference types; the SDK version is pinned in `global.json`. |
| dotnet CLI + MSBuild | The standard build; one solution `Library.sln`. |
| dotnet format | Whitespace and code style from `.editorconfig`. |
| .NET analyzers (`latest-recommended`) | Quality, reliability and security rules in the build, warnings as errors. |
| xUnit + FsCheck | Example-based tests; property tests use a seeded generator oracle. |
| coverlet | Line coverage of the library. |
| NuGet lock files | `packages.lock.json` per project, restored in locked mode. |
| gitleaks | Secret scanning locally and in CI. |
| GitHub Actions + Dependabot | CI over the local gates; weekly dependency updates. |

## Discarded

| Tool | Why not |
|---|---|
| `AnalysisMode` All | Hundreds of style-only rules; `latest-recommended` keeps the rules that find bugs. |
| StyleCop.Analyzers | `dotnet format` and `.editorconfig` cover layout without another package. |
| Central package management | One library and one test project. |
| Shell scripts for gates | Not portable to Windows; the gates are a C# program in `scripts/Check/`. |
