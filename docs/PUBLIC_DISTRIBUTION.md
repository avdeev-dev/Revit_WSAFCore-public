# WFAS Public Distribution 1.0
Status: approved direction, implementation candidate; not permission to publish. Independent product versions and pinned Core source snapshots remain mandatory.

## Decisions
* Employees receive only Stable by default. Alpha is opt-in via Developer Center, using a per-product/per-Revit-year local developer flag. Hidden UI is not authorization; public Alpha is visible to everyone. No embedded passwords, Windows user allowlists, feature-permission downloads or PATs in employee installations. Only developer tooling may have write credentials.
* Stable source contains accepted features, not an Alpha binary with hidden features. Separate product release versions. Public WFAS_Tools `Alpha` and `Stable` branch refs now point to 4.5.13 candidate and 4.5.12 baseline respectively; no tags or Releases have been created. PBCord and Calculations remain main-only. Until release branches are protected and manual acceptance is complete, keep production workflow unchanged.
* A single Update command queries the exact official public repository (fixed owner/repo per product); never trust a user-supplied update endpoint. No Git or .NET SDK on employee computers. Stable tags vM.m.p (non-prerelease); Alpha tags vM.m.p-alpha (prerelease). Never mix channels or silently fall back. A switch from Alpha to older Stable needs explicit full reinstall with Revit closed.
* Owner decision 2026-12-03: simplify 1.0. Use the existing administrator-initiated local Developer Center workflow and explicit user-approved GitHub Releases download/install. Fixed official repository via HTTPS, correct asset/channel/year/product/version, bounded size, SHA256 from GitHub release metadata or verified administrator build, safe ZIP layout and inner manifest, exact installed loader/contract/dependency compatibility, queue serialization and idle checks, backup and rollback. Never execute downloaded scripts automatically. Same-origin SHA256 is integrity, not independent publisher authentication. No silent/unattended public activation in 1.0; existing signed receivers stay disabled. Optional detached signatures, independent release approval catalog, persistent cryptographic history/rotation and signed queue/recovery redesign deferred to 1.1. Do not weaken existing local safety checks or use arbitrary endpoints. For publicly distributed updates, show official source and selected version, require explicit approval; actual publication and enablement remain separately authorized after acceptance.
* Existing loader/core contracts, independent loader versions, single-writer queue, limits, safe extraction, idle/operation gates, rollback and backups remain. Hot activation only for compatible, verified core-only package. For loader/contract/dependency changes prepare verified package and instruct to close Revit; never overwrite a loaded loader. First migration requires restart.
* Public CI: GitHub-hosted only, read-only by default, pin actions to reviewed full commit SHAs, no secrets in untrusted builds, protected release environments, minimal release token permissions, validated exact source SHA. No auto merge or deployment. Keep private quota-limited CI from starting during development.
* Diagnostics stay local by default; explicit export for review, no auto-post to public Issues, no identity/model paths or credentials in public artifacts. SMNX names and engineering parameters unchanged per owner decision. No work paths embedded; local-only config outside Git.
* New public repositories with clean approved snapshots preferred over exposing old histories. Do not rewrite history, rotate credentials, change visibility, delete old artifacts or publish working releases until separately authorized and evidence gates met. All existing private repos stay private.
* Root MIT does not grant third-party rights. Owner decision 2026-12-02: preserve the complete normative documentation, SP30 extract, SMART data and calculation resources unchanged; do not remove them from development or distribution candidates. Record sources and redistribution terms separately; public availability alone does not establish third-party redistribution rights. If a specific unresolved rights question remains, block public export of the affected repository rather than deleting engineering documentation. Preserve SMNX names.

## Work sequence
1. Dedicated dev/public-distribution-1.0 branches, verified baselines. Central policy and tests.
2. Tools: eliminate user access controls and secrets, preserve only necessary transitional ABI/package compatibility; simplify update UI, validate Stable selection first. No use of old permissions to ship unaccepted features into Stable.
3. PBCord/Calculations: privacy and CI guards, release adapters, product-specific validation and installation. No cross-product dependency.
4. Developer Center: local channel preference only; keep privileged operations separate, update installer and package checks together.
5. History/secret scan and license evidence, clean publication snapshot, protected GitHub settings, compiled/tested 2024 and 2027 for current internal acceptance (retain 2025–2026 compatibility), Revit manual acceptance, no public release until all gates pass.

## Baselines
Core b6c73c31d3a3f6f694402f0f9ed36d6b161d94e6; Tools dcffe792728db76ded6b232107a33fe1001d401d (4.5.12); Calculations bb97e7804b3ca583d279058c66b81e3143edcb70 (0.6.6); PBCord c54351f5bff80f0980c5ce95b9fe54eb959a2414 (0.7.1). Developer Center 0.6.3 branch d503b2b50b772951d96f6509e57337c527a9c1e8 is independent; integrate separately. Tests/compilation and public readiness not confirmed.

## Current acceptance matrix
Source integration is not release acceptance. Public source builds and release acceptance are separate gates.


## Implementation checkpoint — 2026-12-04

Current public candidate branches:
- Core, Tools and PBCord: `dev/hot-update-simple-candidate`.
- Calculations: `dev/hot-update-lite-build-baseline-candidate`.

Current product versions: WFAS_Tools 4.5.13, PBCord 0.7.2 and WFAS_Calculations 0.6.6. All 12 Revit 2024–2027 product ZIPs passed archive/content checks and Developer Center full-package validation. Independent bundle audit verified 56/56 bundle SHA256 entries, 483 internal package-file hashes, 14/14 ZIP integrity checks, active add-in assembly paths and absence of MetadataWorker. Developer Center 0.6.6 is built through its local batch procedure; Portable and Source archives pass clean-PATH smoke on Windows Server 2022. These checks are build/package evidence, not Revit installation acceptance. Stable is not published; remaining gates are clean Windows 10/11 and manual Revit installation/runtime/rollback acceptance.


## CI evidence — 2026-12-04

Developer Center 0.6.5 standalone/Portable packaging succeeded (Actions run `47351720928`, artifact `15849029097`). Hot Update Simple package integration passed all 8 Tools/PBCord Revit combinations (run `47351328015`), and external PEReader receipt verification passed all 8 combinations (run `47351328030`). A separate matrix has been added to validate the current 12 product/year packages with Developer Center's own full-package checker. Stable remains unchanged and unpublished.


## Final candidate validation — 2026-12-04

Developer Center 0.6.6 was built using the repository's own `BUILD_DEVELOPER_CENTER.bat --compile-only` path. Standalone EXE, Portable ZIP, Source ZIP, archive SHA256, absence of MetadataWorker and clean-PATH runtime smoke all passed in Actions run `47361085671` (artifact `15854111875`). Developer Center accepted all 12 current product/year packages and the 8 next-version Tools/PBCord integration cases in run `47362546408`. External PEReader/WFAS-SIMPLE-1 receipt verification passed 8/8 in run `47362546447`.

The unified bundle is complete. Remaining candidate work is a separate clean Windows 10/11 workstation installation and manual Revit runtime/rollback acceptance. Live PBCord hot update remains deferred until a compatible newer main-channel package is prepared; Calculations remains full-install-only. No Stable tag or GitHub Release has been published.


## Unified candidate bundle — 2026-12-04

The complete candidate distribution bundle was assembled and uploaded: [WFAS-Public-Distribution-Candidate-2026-12-04](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546408/artifacts/15856390651). It contains Developer Center 0.6.6 Portable and Source, all 12 current product/year ZIPs, per-package build/validation reports, a manifest and `SHA256SUMS.txt`. Bundle SHA256: `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`.

The producing workflow completed 21/21 jobs successfully; external PEReader receipt preflight completed 8/8. This is a candidate distribution artifact only. A separate clean Windows 10/11 workstation test and live Revit installation/update/rollback acceptance remain open. The public Tools Alpha/Stable branch refs exist, but no Stable tag, GitHub Release or employee distribution has been published.
