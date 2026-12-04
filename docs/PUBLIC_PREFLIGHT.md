# WFAS Public Distribution — preflight checklist

Updated: 2026-12-04. Candidate work only; no Stable release is authorized.

## Product packages

| Product | Candidate version | Revit matrix | Reported ZIP result |
|---|---:|---:|---:|
| WFAS_Tools | 4.5.13 | 2024–2027 | 4/4 built and archive/content checks passed |
| PBCord | 0.7.2 | 2024–2027 | 4/4 built and archive/content checks passed |
| WFAS_Calculations | 0.6.6 | 2024–2027 | 4/4 built and archive/content checks passed |

Independent bundle audit: 56/56 SHA256SUMS entries match; all 14 nested ZIPs open; 483 internal package-file hashes match; active add-in assembly paths exist; MetadataWorker is absent. These checks prove package integrity, not installation in Revit.

## Developer Center 0.6.6

- [x] Core candidate commit contains no compile/runtime dependency on MetadataWorkerPackage.
- [x] Standalone Developer Center EXE builds and self-test/UI smoke tests pass through the local batch build.
- [x] Portable archive contains Developer Center EXE and MetadataApproval.exe, and contains no MetadataWorker files.
- [x] Source ZIP was expanded and verified to contain no legacy Worker source/files/directories.
- [x] Developer Center full-package validator passed for all 12 current product/year builds.
- [x] Hot Update Simple integration validates Tools and PBCord package checks and exact-byte receipt handoff (8/8 Revit matrix).
- [x] Legacy Developer Center snapshots with old Worker rows remain readable without modifying installed legacy Worker folders.
- [x] Portable extraction/first-launch smoke passed on Windows Server 2022 with system PATH restricted to Windows directories; bundled MinGit/GitHub CLI launched successfully without external dotnet on PATH.
- [x] PBCord local ZIP import is full-install-only; hot queue requires a successful revalidated main workflow run, commit SHA and matching version.
- [ ] Final user-workstation acceptance on clean Windows 10/11, including first-run permissions and configuration.

## Runtime acceptance

- [ ] Closed-Revit first migration install succeeds for each product/year selected for acceptance.
- [ ] Hot update succeeds for supported Tools/PBCord loader/core combinations.
- [ ] Revit acknowledges activation and the Developer Center reports the matching request state.
- [ ] Rollback, restart recovery, stale queue rejection and legacy queue rejection pass on Windows host tests.
- [ ] Manual Revit acceptance confirms model stability and no unexpected restart for compatible core-only updates.

## Release gate

WFAS_Tools public Alpha/Stable branch refs point to 4.5.13 candidate and 4.5.12 baseline. No tags, GitHub Releases or employee distribution are published. Do not interpret public repository visibility, green CI, archive hashes or local receipt creation as release authorization.


## Final CI evidence — 2026-12-04

- Developer Center 0.6.6 local batch build, Standalone, Portable, Source ZIP and clean-PATH smoke: [run 47361085671](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47361085671), artifact `15854111875`.
- Current product packages through Developer Center full-package validation and next-version Tools/PBCord integration: run `47362546408`, 12/12 + 8/8 successful.
- External PEReader and WFAS-SIMPLE-1 receipt matrix: [run 47362546447](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546447), 8/8 successful.

Unified candidate distribution bundle is complete: [artifact 15856390651](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546408/artifacts/15856390651), SHA256 `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`. Remaining gates are physical clean-Windows 10/11 workstation acceptance and manual Revit installation/runtime/rollback acceptance. Live PBCord hot update requires a compatible newer main-channel package; Calculations remains full-install-only. Stable is not published.


## Unified candidate bundle — 2026-12-04

- [x] Distribution workflow passed all 21 jobs: 12 current package builds/Developer Center checks, 8 Tools/PBCord integration cases and the bundle assembly/upload job.
- [x] External PEReader / WFAS-SIMPLE-1 receipt preflight passed 8/8 in run `47362546447`.
- [x] Unified archive uploaded as artifact [15856390651](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546408/artifacts/15856390651); SHA256 `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`.
- [x] Developer Center 0.6.6 PBCord provenance gate passed automated self-test and UI smoke: local imports cannot be queued as main; main workflow run/SHA/version are revalidated before queue publication.

Only physical Windows 10/11 workstation acceptance and live Revit installation/update/rollback acceptance remain before any Stable release decision.
