# WFAS Public Distribution — preflight checklist

Updated: 2026-12-04. Candidate work only; no Stable release is authorized.

## Product packages

| Product | Candidate version | Revit matrix | Reported ZIP result |
|---|---:|---:|---:|
| WFAS_Tools | 4.5.13 | 2024–2027 | 4/4 built and archive/content checks passed |
| PBCord | 0.7.2 | 2024–2027 | 4/4 built and archive/content checks passed |
| WFAS_Calculations | 0.6.6 | 2024–2027 | 4/4 built and archive/content checks passed |

Owner-reported aggregate: 12/12 archives open; internal SHA256 entries match; MetadataWorker absent. The SHA256 values identify the built archives and their internal files. They do not prove installation in Revit.

## Developer Center 0.6.5

- [x] Core candidate commit contains no compile/runtime dependency on MetadataWorkerPackage.
- [x] Standalone Developer Center EXE builds and self-test/UI smoke tests pass.
- [x] Portable archive contains Developer Center EXE and MetadataApproval.exe, and contains no MetadataWorker files.
- [x] Source ZIP contains only the current Developer Center source/build inputs and no legacy Worker source.
- [ ] Full-package validator accepts the actual Worker-free product ZIPs for every product/year.
- [x] Hot Update Simple integration validates Tools and PBCord package checks and exact-byte receipt handoff (8/8 Revit matrix).
- [x] Legacy Developer Center snapshots with old Worker rows remain readable without modifying installed legacy Worker folders.
- [ ] Portable installation and first launch succeed on a clean Windows machine without Git, GitHub CLI or .NET SDK installed for the end user.

## Runtime acceptance

- [ ] Closed-Revit first migration install succeeds for each product/year selected for acceptance.
- [ ] Hot update succeeds for supported Tools/PBCord loader/core combinations.
- [ ] Revit acknowledges activation and the Developer Center reports the matching request state.
- [ ] Rollback, restart recovery, stale queue rejection and legacy queue rejection pass on Windows host tests.
- [ ] Manual Revit acceptance confirms model stability and no unexpected restart for compatible core-only updates.

## Release gate

Stable branches, tags, GitHub Releases and employee distribution remain unchanged until the preflight is complete and the owner explicitly approves publication. Do not interpret public repository visibility, green CI, archive hashes or local receipt creation as release authorization.


## CI evidence — 2026-12-04

- Developer Center 0.6.5 standalone/Portable build: run `47351720928`, successful; artifact `15849029097`.
- Hot Update Simple package integration for Tools/PBCord: run `47351328015`, 8/8 successful.
- External PEReader and exact-byte receipt matrix: run `47351328030`, 8/8 successful.
- A separate 12-case Developer Center package-validation matrix for the current product versions has been added; it remains pending execution.
