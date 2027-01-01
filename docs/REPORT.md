# tool-report.v1 output

`unity-asset-auditor <path> --format json` writes one JSON document that follows `schemas/c5-tool-report.v1.schema.json`. The tests check the output against that file with a small validator kept in `tests/SchemaValidator.cs`. The schema is an unmodified copy of the shared contract (SHA-256 `f02112787ac614e62a795cd60e159a6399c6a4866e74eb1d4458455fc00cd3a2`).

| Key | Content |
|---|---|
| `tool`, `tool_version` | `unity-asset-auditor` and the assembly version |
| `date` | UTC time of the run |
| `inputs` | each `.meta`, asset and ignore file that was read, with its SHA-256 |
| `config_sha256` | SHA-256 of the limits file, or of `{"max_texture_size":N}` when no limits file is given |
| `verdict` | `not_measured` without files in Assets, `fail` with an `error` finding, `advisory` with only other findings, else `pass` |
| `findings` | `rule` is the finding code; `value` and `limit` are numbers, strings or null (null when not measured) |
| `summary` | one line, also written to the error stream |

Severity: `SKIPPED_BINARY` is `info`, `SKIPPED_TOO_LARGE` is `warning`, every other code is `error`.

Exit codes: 0 pass or advisory, 1 an `error` finding, 2 usage or configuration (including a missing Assets folder), 3 Assets has no file.

`--limits <file>` reads `{"max_texture_size": 2048}`. If the key is missing and `--max-texture-size` is not given, a finding with rule `no-limit` is reported, it counts as a fail, and texture size is not checked. `--max-texture-size` wins over the file.
