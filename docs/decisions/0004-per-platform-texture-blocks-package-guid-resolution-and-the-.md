# Per-platform texture blocks, package GUID resolution and the C5 tool report

Status: accepted (generated, pending human review)

## Context

The auditor read texture settings line by line, so it could not say which platform a finding belonged to and it flagged blocks that Unity ignores. References to official packages were reported as broken because only Assets was scanned. The portfolio needs a common report (tool-report.v1) and exit codes, and the console entry point moves to its own project.

## Decision

Read platformSettings as blocks and report only DefaultTexturePlatform and overridden blocks, with the platform named in the message; keep the line-by-line reading when no block names a buildTarget. Resolve GUIDs also from .meta files under Packages and Library/PackageCache. Return an AuditResult with one Measure per finding so the report can carry numeric value and limit without changing Finding. Build the report in ToolReport with severity by code (skipped binary info, skipped too large warning, others error). A JSON limits file gives max_texture_size; a missing key is a no-limit error finding. Exit codes are 0, 1, 2 and 3. Format that the auditor cannot read is documented in docs/LIMITATIONS.md and not guessed.

## Consequences

Findings are more precise and official package references no longer fail. Projects without Library/PackageCache still report package references as broken, which is declared. --format json changed shape to tool-report.v1, while the library ToJson keeps the old shape. Scanning package meta files costs time and counts against MaxFiles. The process test runs dotnet run on cli/Cli.csproj, which is slower than the old startup hook.
