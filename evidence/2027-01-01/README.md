# Engine evidence, 2027-01-01

- Level: **L2**
- Engine: Unity 6000.3.27f1 with URP
- System: Windows 11
- Tool commit: `43c0e1dc`, or the last commit before it for the cases run earlier that day

The level holds only for this engine and version.

| Case | Expected | Observed |
|---|---|---|
| Generated project with four seeded defects: oversized texture, uncompressed texture, duplicated GUID, reference to a GUID that does not exist | one finding per defect, exit 1 | 4 of 4 defects reported with their own rule, exit 1 |
| The other files of the same project, saved by Unity | no finding | no false positive in 20 files |
| Material that references an asset of an official package | not reported | not reported, with `Library/PackageCache` present |

## Reports

Reports written by the tool in these runs:

- [seeded-defects.report.json](seeded-defects.report.json)

## Limits

- Without `Library/PackageCache` every reference to an official package is reported as broken: 162 such findings in this same project after its `Library` folder was deleted. Open the project in Unity once before the audit.
- The project is generated. No production game was audited.
