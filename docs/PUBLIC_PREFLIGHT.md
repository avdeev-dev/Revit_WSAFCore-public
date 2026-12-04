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
- [x] Standalone Developer Center EXE builds and self-test/UI smoke tests pass through the local batch build.
- [x] Portable archive contains Developer Center EXE and MetadataApproval.exe, and contains no MetadataWorker files.
- [x] Source ZIP was expanded and verified to contain no legacy Worker source/files/directories.
- [x] Developer Center full-package validator passed for all 12 current product/year builds.
- [x] Hot Update Simple integration validates Tools and PBCord package checks and exact-byte receipt handoff (8/8 Revit matrix).
- [x] Legacy Developer Center snapshots with old Worker rows remain readable without modifying installed legacy Worker folders.
- [x] Portable extraction/first-launch smoke passed on Windows Server 2022 with system PATH restricted to Windows directories; bundled MinGit/GitHub CLI launched successfully without external dotnet on PATH.
- [ ] Final user-workstation acceptance on clean Windows 10/11, including first-run permissions and configuration.

## Runtime acceptance

- [ ] Closed-Revit first migration install succeeds for each product/year selected for acceptance.
- [ ] Hot update succeeds for supported Tools/PBCord loader/core combinations.
- [ ] Revit acknowledges activation and the Developer Center reports the matching request state.
- [ ] Rollback, restart recovery, stale queue rejection and legacy queue rejection pass on Windows host tests.
- [ ] Manual Revit acceptance confirms model stability and no unexpected restart for compatible core-only updates.

## Release gate

Stable branches, tags, GitHub Releases and employee distribution remain unchanged until the preflight is complete and the owner explicitly approves publication. Do not interpret public repository visibility, green CI, archive hashes or local receipt creation as release authorization.


## Final CI evidence — 2026-12-04

- Developer Center 0.6.5 local batch build, Standalone, Portable, Source ZIP and clean-PATH smoke: [run 47353792233](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47353792233), artifact `15851152345`.
- Current product packages through Developer Center full-package validation: run `47352691022`, 12/12 successful.
- Next-version Tools/PBCord package integration: run `47352691022`, 8/8 successful.
- External PEReader and WFAS-SIMPLE-1 receipt matrix: [run 47353792281](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47353792281), 8/8 successful.

Unified candidate distribution bundle is complete: [artifact 15852357553](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47355348736/artifacts/15852357553), SHA256 `D20C1C6A274503DE2D9D48E3BC1A566C32943F58AA769F984301157BB9D31112`. Remaining gates are physical clean-Windows 10/11 workstation acceptance and manual Revit installation/runtime/rollback acceptance. Stable is not published.


## Unified candidate bundle — 2026-12-04

- [x] Distribution workflow passed all 21 jobs: 12 current package builds/Developer Center checks, 8 Tools/PBCord integration cases and the bundle assembly/upload job.
- [x] External PEReader / WFAS-SIMPLE-1 receipt preflight passed 8/8 in run `47355348806`.
- [x] Unified archive uploaded as artifact [15852357553](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47355348736/artifacts/15852357553); SHA256 `D20C1C6A274503DE2D9D48E3BC1A566C32943F58AA769F984301157BB9D31112`.

Only physical Windows 10/11 workstation acceptance and live Revit installation/update/rollback acceptance remain before any Stable release decision.
