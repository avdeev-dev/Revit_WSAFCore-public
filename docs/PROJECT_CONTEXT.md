# WFAS Core — project context

Updated: 2026-12-04

## Purpose and boundaries

WFAS Core is the architecture, standards and shared-tooling center for the WFAS Revit ecosystem. It is not an independently installed Revit add-in. The products remain independent in source, versioning, installation identity and release cadence:

- WFAS_Tools — engineering workflow automation.
- WFAS_Calculations — water/sewer and related calculations from BIM models.
- PBCord — BIM coordination.

Shared code is adopted by a product only through an explicit, reviewed, version-pinned integration. Do not edit a sibling product repository as part of Core work without explicit approval.

## Current public candidate baseline

| Repository | Candidate branch | Product version | Last verified source before this Core change |
|---|---|---:|---|
| Revit_WSAFCore-public | `dev/hot-update-simple-candidate` | Core 0.1.0 / Developer Center 0.6.5 candidate | `7a527169250042c69cf4ccefffeb454c62f09cde` |
| Revit_WSAFTools-public | `dev/hot-update-simple-candidate` | 4.5.13 | `1587723ec193ce671500337726abcea82c4d617a` |
| Revit_PBCord-public | `dev/hot-update-simple-candidate` | 0.7.2 | `c75c89cf348602a9d838d57b450ebea7da6fbf3f` |
| Revit_WSAFCalculations-public | `dev/hot-update-lite-build-baseline-candidate` | 0.6.6 | `52fdf1ca018e9848a4527445117f70b2f2aa5ce0` |

These are candidate branches only. Do not publish Stable or modify main/Alpha/Stable as part of this migration. PBCord's separate acceptance work must not be overwritten or merged by Core maintenance.

## Hot Update Simple architecture

- Developer Center performs offline PEReader compatibility approval outside the Revit process through the self-contained `MetadataApproval.exe` helper.
- The helper checks the exact package, loader, active baseline and candidate bytes and creates the local `WFAS-SIMPLE-1` approval receipt.
- The existing product loader remains responsible for queue validation, current-session checks, idle scheduling, activation, acknowledgement, rollback and recovery.
- First migration changes to the loader require a full installation with Revit closed. Compatible core-only updates may use the existing hot-update route.
- WFAS_Calculations remains independent and uses full installation; do not add an artificial hot-update contract.
- SHA256 is integrity evidence, not independent publisher authentication. The deferred signing/catalog work remains outside Public Distribution 1.0.

## MetadataWorker disposition

The legacy `tools/MetadataWorker` source is retained separately as historical/optional source. It is not part of Hot Update Simple, the Developer Center build, Developer Center Portable/source archives or new product packages. Developer Center rejects new Worker-bearing packages. Existing installed Worker directories are not modified by the new managed-file set; legacy backup snapshot entries are accepted only for the exact known old filenames and are not restored or rewritten by the new route.

## Developer Center 0.6.5 scope

Remove the Developer Center's legacy Worker compile, packaging, package-inspection and native-build dependencies. Keep the external MetadataApproval helper, local receipt creation, exact baseline copy, package allowlist, queue serialization and existing backup/rollback behavior. Native package reports use `WorkerState=simple-external-approval` for WFAS_Tools and PBCord, and `not-applicable` for Calculations.

## Acceptance discipline

Separate evidence into source review, compilation, automated tests, package validation, clean-Windows installation and manual Revit acceptance. A successful Actions run or matching SHA256 does not prove installation or runtime behavior in Revit. No public Stable release is authorized until all required gates pass.


## Последнее подтверждённое состояние — 2026-12-04

Core candidate source перед этим обновлением документации: `259d2e3edfffc8e5c27e293f8c6a0711e9e6e579`. Developer Center 0.6.5 собран через локальный batch build; Standalone/Portable и Source ZIP прошли автоматические проверки. Текущие продуктовые версии прошли 12/12 полных package-check, интеграция Tools/PBCord — 8/8, внешний PEReader receipt — 8/8. Актуальные ссылки на run ID, артефакт и незакрытые ручные gates находятся в `PUBLIC_PREFLIGHT.md`.


## Unified candidate distribution artifact

The current distribution candidate is assembled as one checksummed bundle: [artifact 15852357553](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47355348736/artifacts/15852357553), SHA256 `D20C1C6A274503DE2D9D48E3BC1A566C32943F58AA769F984301157BB9D31112`. It contains Developer Center 0.6.5 Portable/Source, WFAS_Tools 4.5.13, PBCord 0.7.2 and WFAS_Calculations 0.6.6 for Revit 2024–2027, package reports and checksums. The candidate is not a Stable release.
