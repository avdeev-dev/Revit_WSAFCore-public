# ТЕКУЩАЯ ПОЛИТИКА WFAS — 2026-12-10

Владелец отменил Alpha/Stable branches и каналы обновления. Одна main на продукт, один поток публикации. ToolsRegistry: Stable / Experimental / Service / Retired; Stable — только статус функции. Update 3.0 channel-free. WFAS_Calculations пока не переведён с Update 2.1 и является блокером общего rollout. В Update 3.0 Hot Update Simple не использует MetadataWorker, Metadata48 или PEReader: пакет проверяется по SHA256 и AssemblyName/Version, затем runtime проверяет набор команд при активации. Legacy Update2 code remains isolated and is not the new employee path. Все более старые Alpha/Stable сведения ниже — исторические и superseded; не использовать их как действующую политику.

# WFAS Hot Update Simple — current product candidate status (2026-12-10)

Status: candidate only. No Stable release, tags, live Revit activation or employee rollout are claimed.

## Current product integrations

- WFAS_Tools and PBCord use their own product-specific Update 3 Bootstrap/Loader implementations on `dev/unified-development-2.0`.
- WFAS_Calculations 0.6.8 now uses its own Bootstrap 2.1.0 and Loader contract revision 2. Its existing in-process PE gate, version store, exact-byte verification, safe-idle activation, next-start fallback, rollback, and Stable-default/Alpha-opt-in UI are integrated through the versioned startup path.
- Calculations' legacy WFAS-SIMPLE receipt queue is registered only for the legacy direct-Loader path. When Bootstrap sets the versioned mode, only `VersionedPort.OnIdle` is registered; the legacy queue is not run in parallel.
- Product versions, AddInIds, install folders, stores, Alpha/Stable identities and release cadences remain independent. Calculations does not share the Tools/PBCord Update 3 Bootstrap or store.

## Calculations CI evidence

- Source branch: `dev/unified-development-2.0`.
- Initial Update 2.1 candidate workflow [run 48570514442](https://github.com/avdeev-dev/Revit_WSAFCalculations-public/actions/runs/48570514442) passed 4/4 Revit targets before CMD-guide packaging.
- Current guide-bearing Update 2.1 workflow [run 48573881992](https://github.com/avdeev-dev/Revit_WSAFCalculations-public/actions/runs/48573881992) passed 4/4 Revit targets (2024–2027). Artifacts: Revit 2024 `16417498905`, 2025 `16416794879`, 2026 `16417394316`, 2027 `16419386200`.
- The workflow built Bootstrap, Loader and Core; validated actual product PE metadata, package layout, exact SHA256 inventory, CMD clean-install and legacy migration guide order, sequential compatible Core-only versions, safe-idle policy and rollback. WPF smoke also rendered all eight Fluent ribbon icons in 16/32 px and light/dark themes, and verified the hot-update explanation and full-migration warning. Revit 2024's net48 metadata bridge was built and exercised in the isolated smoke host.
- This is CI evidence only. No actual Revit process, live hot activation, clean employee workstation or manual rollback has been accepted.
- Migration artifacts include plain-text CMD guides for clean first install and one-time migration from the legacy direct Loader. EmployeeRollout remains false.

## Shared runtime rules

Compatible Core-only packages may hot-activate only after exact Loader, Bootstrap, dependency, contract, active baseline and candidate bytes are revalidated and the Revit safe-idle gate passes. If not, the exact candidate is deferred to the next Revit startup. The currently loaded Core is never overwritten. Bootstrap, Loader, dependency or contract changes require a closed-Revit migration. CI, SHA256 and metadata tests do not prove live host activation.

---

# WFAS Hot Update Simple — candidate status

Status: isolated development candidate. No Stable release, tags or live Revit activation are claimed. Public WFAS_Tools Alpha/Stable branch refs point to the 4.5.13 candidate and 4.5.12 baseline; no product source was changed by creating those refs.

## Agreed design

The full metadata compatibility gate remains outside Revit in Developer Center. The local MetadataApproval.exe helper uses the existing PEReader/HotContract policy; it is not a Revit process worker and is not included in product packages.

After the authorized local publisher validates a complete package, exact active baseline, installed loader and candidate core, it writes a local WFAS-SIMPLE-1 receipt and a copy of the exact baseline bytes in the request folder. The receipt binds request ID, product, Revit year, channel, archive SHA256, operation, baseline/target versions and SHA256 of loader, baseline and candidate. The queue is then published atomically under the existing single-writer lease.

The loader verifies queue fields, receipt, current loader bytes, exact active session bytes and exact candidate bytes before loading. Existing post-load compatibility checks, idle scheduling, transaction protection, limits and snapshot handling remain. Missing, stale, mismatched or unsupported approvals fail closed and require a closed-Revit installation.

The first migration package changes the Loader version and therefore requires a full installation with Revit closed. Subsequent core-only packages may be hot-applied when the loader is unchanged. Legacy queue formats retain their previous fallback path; new packages do not ship MetadataWorker files. Legacy worker source/pins have not been deleted.

## Current candidate implementation

- Developer Center candidate 0.6.6 removes the Developer Center's compile, packaging and install-time dependencies on MetadataWorker. It retains the self-contained runtime/MetadataApproval/MetadataApproval.exe PEReader helper, local WFAS-SIMPLE-1 receipt creation, exact baseline copy and queue publication.
- Developer Center's package allowlist rejects MetadataWorker entries. Legacy Worker directories already present in installations are deliberately left untouched; old backup snapshots containing the exact legacy Worker filenames remain readable, but new snapshots no longer manage those files.
- Native Developer Center builds now report WorkerState=simple-external-approval for WFAS_Tools and PBCord, and not-applicable for WFAS_Calculations. No WORKER_RUNTIME_2024 setting or Worker source is required.
- WFAS_Tools candidate 4.5.13 / Loader 4.5.13 uses the four-line request (id, archive hash, version, channel), validates the receipt in CoreLoader.InstallQueuedSimpleCompatible, and keeps legacy three-line requests on the old fallback.
- PBCord candidate 0.7.2 / Loader 0.7.1 uses the five-line request (id, core hash, archive hash, version, channel), stores baseline.dll and receipt, verifies them on queue consumption and restart recovery, and preserves rollback to previously accepted in-session entries. Rollback to the installed baseline clears the active pointer. Developer Center 0.6.6 allows hot queue publication only for a successful, revalidated `main` workflow run; local ZIP imports are full-install-only and cannot be labelled as `main`.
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

1. Test Developer Center 0.6.6 Portable on a separate clean Windows 10/11 workstation.
2. Perform closed-Revit full installation of the selected product/year packages and verify plugin loading in live Revit.
3. Test backup and rollback from Developer Center snapshots for WFAS_Tools, PBCord and WFAS_Calculations.
4. For WFAS_Tools, run the Alpha workflow on the public `Alpha` branch and test hot update only after a successful branch-bound package is available and the installed loader matches.
5. PBCord 0.7.2 changes Loader to 0.7.1 and is a full-install candidate. Live PBCord hot update waits for a newer main-channel core package with the same installed loader. WFAS_Calculations remains full-install-only.

Until clean-Windows and live Revit acceptance pass, do not publish a Stable release or employee distribution.


## Developer Center 0.6.6 migration checkpoint — 2026-12-04

The Developer Center migration removes the legacy MetadataWorker package policy from its source, compiler inputs, package diagnostics, native build procedure and Portable/source archives. The external MetadataApproval PEReader helper remains the sole offline approval mechanism for Hot Update Simple. Legacy Worker source under `tools/MetadataWorker` is retained outside Developer Center as historical/optional source; it is not a dependency of the new route. Existing installed Worker folders are not deleted or overwritten by the new managed-file operations. The 12 product ZIP archives for Tools 4.5.13, PBCord 0.7.2 and Calculations 0.6.6 were reported as built and checked for outer/inner SHA256 and Worker absence; this does not replace Developer Center's own full-package validation, clean-Windows installation or manual Revit acceptance.


## CI checkpoint — 2026-12-04

- Developer Center 0.6.5 standalone and Portable packaging completed successfully in Actions run `47351720928`; Portable artifact ID `15849029097`.
- Extracted Portable archive passed the build-time content checks for the EXE, MetadataApproval helper and absence of MetadataWorker files.
- Hot Update Simple package integration completed 8/8 Tools/PBCord Revit cases in run `47351328015`.
- External PEReader preflight and exact-byte receipt verification completed 8/8 cases in run `47351328030`.
- The integration workflow now includes a separate 12-case package-validation matrix for the current Tools 4.5.13, PBCord 0.7.2 and Calculations 0.6.6 packages. Its execution is pending.


## Final Developer Center 0.6.6 validation — 2026-12-04

- Developer Center built through the actual `BUILD_DEVELOPER_CENTER.bat --compile-only` procedure.
- Standalone EXE, MetadataApproval self-contained publish, self-test and UI smoke passed.
- Portable ZIP and Source ZIP were expanded and checked; neither contains MetadataWorker. Both archive SHA256 values were checked.
- Portable was launched on a Windows Server 2022 runner with the system PATH restricted to Windows directories; bundled MinGit and GitHub CLI runtime checks passed.
- Developer Center accepted 12/12 current product packages: Tools 4.5.13, PBCord 0.7.2 and Calculations 0.6.6 for Revit 2024–2027.
- Next-version integration passed 8/8 Tools/PBCord cases; external PEReader receipt preflight passed 8/8.

Remaining acceptance is limited to a separate clean Windows 10/11 workstation and manual installation/rollback inside Revit. The unified candidate bundle is complete. No Stable release has been created.


## Unified distribution bundle — 2026-12-04

Developer Center 0.6.6 Portable/Source and all 12 current product ZIPs were assembled into one candidate artifact with package reports, manifest and checksums. [Download artifact 15856390651](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546408/artifacts/15856390651). SHA256: `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`. The producing workflow passed 21/21 jobs; external PEReader receipt preflight passed 8/8 in run `47362546447`. Manual Windows 10/11 workstation and live Revit acceptance remain pending; Stable is not published.

## EXE-Free Client — согласованное направление 2026-12-04

[Новый стандарт](EXE_FREE_CLIENT.md): Developer Center и MetadataApproval.exe остаются необязательными домашними/административными средствами. Рабочий клиент использует разрешённые DLL и GitHub Releases без отдельных EXE, скриптов, Git или SDK. Горячая проверка переносится в согласованный in-process компонент с сохранением проверок совместимости и отката; замена загрузчика требует закрытия Revit и разрешённого копирования или IT-развёртывания. Предыдущая реализация внешней квитанции остаётся исторической кандидатной линией до отдельной миграции. Новый путь ещё не реализован и не принят в Revit.
