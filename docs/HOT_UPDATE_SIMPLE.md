# WFAS Hot Update Simple — candidate status

Status: isolated development candidate. Stable, Alpha, private repositories and existing release branches remain unchanged. No live Revit activation or release acceptance is claimed.

## Agreed design

The full metadata compatibility gate remains outside Revit in Developer Center. The local MetadataApproval.exe helper uses the existing PEReader/HotContract policy; it is not a Revit process worker and is not included in product packages.

After the authorized local publisher validates a complete package, exact active baseline, installed loader and candidate core, it writes a local WFAS-SIMPLE-1 receipt and a copy of the exact baseline bytes in the request folder. The receipt binds request ID, product, Revit year, channel, archive SHA256, operation, baseline/target versions and SHA256 of loader, baseline and candidate. The queue is then published atomically under the existing single-writer lease.

The loader verifies queue fields, receipt, current loader bytes, exact active session bytes and exact candidate bytes before loading. Existing post-load compatibility checks, idle scheduling, transaction protection, limits and snapshot handling remain. Missing, stale, mismatched or unsupported approvals fail closed and require a closed-Revit installation.

The first migration package changes the Loader version and therefore requires a full installation with Revit closed. Subsequent core-only packages may be hot-applied when the loader is unchanged. Legacy queue formats retain their previous fallback path; new packages do not ship MetadataWorker files. Legacy worker source/pins have not been deleted.

## Current candidate implementation

- Developer Center candidate 0.6.5 removes the Developer Center's compile, packaging and install-time dependencies on MetadataWorker. It retains the self-contained runtime/MetadataApproval/MetadataApproval.exe PEReader helper, local WFAS-SIMPLE-1 receipt creation, exact baseline copy and queue publication.
- Developer Center's package allowlist rejects MetadataWorker entries. Legacy Worker directories already present in installations are deliberately left untouched; old backup snapshots containing the exact legacy Worker filenames remain readable, but new snapshots no longer manage those files.
- Native Developer Center builds now report WorkerState=simple-external-approval for WFAS_Tools and PBCord, and not-applicable for WFAS_Calculations. No WORKER_RUNTIME_2024 setting or Worker source is required.
- WFAS_Tools candidate 4.5.13 / Loader 4.5.13 uses the four-line request (id, archive hash, version, channel), validates the receipt in CoreLoader.InstallQueuedSimpleCompatible, and keeps legacy three-line requests on the old fallback.
- PBCord candidate 0.7.2 / Loader 0.7.1 uses the five-line request (id, core hash, archive hash, version, channel), stores baseline.dll and receipt, verifies them on queue consumption and restart recovery, and preserves rollback to previously accepted in-session entries. Rollback to the installed baseline clears the active pointer.
- WFAS_Calculations remains independent at 0.6.6; no Worker migration is required there.

## Verified CI results

- Core Developer Center 0.6.4 standalone/Portable build succeeded, including its self-test and Portable packaging: run 47334712911.
- Hot Update Simple generic receipt tests passed 8/8 on run 47334713129.
- WFAS_Tools 4.5.13 Worker-free packages built for Revit 2024–2027; each package was expanded, checked for absence of MetadataWorker, required DLLs, outer ZIP SHA256 and every entry in SHA256SUMS.txt: run 47335731088.
- PBCord 0.7.2 Worker-free packages built for Revit 2024–2027 with the same checks: run 47335757855.
- PBCord Loader compile matrix passed all four Revit years: run 47335531676.
- WFAS_Tools compile matrix passed all four Revit years: run 47333201194.
- WFAS_Calculations 0.6.6 produced four CI artifacts for Revit 2024–2027: run 47314247840.

The post-migration receipt smoke matrix is being rerun against the actual candidate loader/core sources. The baseline must be the newly installed Loader/Core pair (Tools 4.5.13, PBCord 0.7.2); attempting to hot-update an old loader contract (Tools 4.5.12) is intentionally rejected and must use the full-install path.

## Remaining acceptance gates

1. Finish the actual-candidate receipt matrix for both products and all four Revit years.
2. Verify Developer Center CheckPackage and queue publication against the actual full Worker-free ZIPs, not only fixture ZIPs.
3. Verify rollback/recovery behavior with the exact persisted request and baseline in Windows host tests.
4. Perform closed-Revit installation of Developer Center 0.6.4 and the first product packages.
5. Perform manual Revit acceptance for hot update, rollback, restart recovery and legacy queue rejection on supported Revit versions.

Until these gates pass, do not merge to main/Alpha/Stable, publish a release or claim full migration completion.


## Developer Center 0.6.5 migration checkpoint — 2026-12-04

The Developer Center migration removes the legacy MetadataWorker package policy from its source, compiler inputs, package diagnostics, native build procedure and Portable/source archives. The external MetadataApproval PEReader helper remains the sole offline approval mechanism for Hot Update Simple. Legacy Worker source under `tools/MetadataWorker` is retained outside Developer Center as historical/optional source; it is not a dependency of the new route. Existing installed Worker folders are not deleted or overwritten by the new managed-file operations. The 12 product ZIP archives for Tools 4.5.13, PBCord 0.7.2 and Calculations 0.6.6 were reported as built and checked for outer/inner SHA256 and Worker absence; this does not replace Developer Center's own full-package validation, clean-Windows installation or manual Revit acceptance.


## CI checkpoint — 2026-12-04

- Developer Center 0.6.5 standalone and Portable packaging completed successfully in Actions run `47351720928`; Portable artifact ID `15849029097`.
- Extracted Portable archive passed the build-time content checks for the EXE, MetadataApproval helper and absence of MetadataWorker files.
- Hot Update Simple package integration completed 8/8 Tools/PBCord Revit cases in run `47351328015`.
- External PEReader preflight and exact-byte receipt verification completed 8/8 cases in run `47351328030`.
- The integration workflow now includes a separate 12-case package-validation matrix for the current Tools 4.5.13, PBCord 0.7.2 and Calculations 0.6.6 packages. Its execution is pending.


## Final Developer Center 0.6.5 validation — 2026-12-04

- Developer Center built through the actual `BUILD_DEVELOPER_CENTER.bat --compile-only` procedure.
- Standalone EXE, MetadataApproval self-contained publish, self-test and UI smoke passed.
- Portable ZIP and Source ZIP were expanded and checked; neither contains MetadataWorker. Both archive SHA256 values were checked.
- Portable was launched on a Windows Server 2022 runner with the system PATH restricted to Windows directories; bundled MinGit and GitHub CLI runtime checks passed.
- Developer Center accepted 12/12 current product packages: Tools 4.5.13, PBCord 0.7.2 and Calculations 0.6.6 for Revit 2024–2027.
- Next-version integration passed 8/8 Tools/PBCord cases; external PEReader receipt preflight passed 8/8.

Remaining acceptance is limited to a separate clean Windows 10/11 workstation, manual installation and update/rollback inside Revit, and assembly of the single candidate distribution bundle. No Stable release has been created.


## Unified distribution bundle — 2026-12-04

Developer Center 0.6.5 Portable/Source and all 12 current product ZIPs were assembled into one candidate artifact with package reports, manifest and checksums. [Download artifact 15852357553](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47355348736/artifacts/15852357553). SHA256: `D20C1C6A274503DE2D9D48E3BC1A566C32943F58AA769F984301157BB9D31112`. The producing workflow passed 21/21 jobs; external PEReader receipt preflight passed 8/8. Manual Windows 10/11 workstation and live Revit acceptance remain pending; Stable is not published.
