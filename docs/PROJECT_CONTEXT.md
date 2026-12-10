# WFAS Core — project context

## Current candidate branch baseline — 2026-12-10 (supersedes historical source tables)

| Product | Integration branch | Candidate version from VERSION.txt | Candidate source SHA (code baseline) |
|---|---|---:|---|
| WFAS_Tools | `dev/unified-development-2.0` | 4.7.10 | `3d108c1d2ea8fa6ff7f8f5e551c79e7689d2e1db` |
| WFAS_Calculations | `dev/unified-development-2.0` | 0.6.8 | `cddb24dc4de055f55552493c5f206ceb51c0f194` |
| PBCord | `dev/unified-development-2.0` | 0.7.28 | `0991159c3bbc8f5ea6a6120e9a410578f458b6d2` |
| WFAS_Core | `dev/unified-development-2.0` | 0.1.0 | `f27ac931e493bce6c604ae51684db54c8261e90f` |

These are candidate branch values read from the repositories, not a declaration of live Revit acceptance or Stable publication. The Core SHA is the code baseline before the documentation-only synchronization recorded in this checkpoint; subsequent Core documentation commits do not change the product source baseline. They do not move Alpha/Stable/main, create tags or authorize employee rollout. The previously owner-confirmed Tools 4.7.9 and PBCord 0.7.24 remain historical checkpoints. Product version resets (Tools 5.0.0, Calculations 1.0.0, PBCord 1.0.0) remain target versions only after integration and acceptance. The products retain independent source, versioning, installation identities and release cadence.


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
| Revit_WSAFCore-public | `dev/hot-update-simple-candidate` | Core 0.1.0 / Developer Center 0.6.6 candidate | `3c4ca0bcc1c78e8d81ff38d92d83263e422d3282` |
| Revit_WSAFTools-public | `dev/hot-update-simple-candidate` | 4.5.13 | `1587723ec193ce671500337726abcea82c4d617a` |
| Revit_PBCord-public | `dev/hot-update-simple-candidate` | 0.7.2 | `c75c89cf348602a9d838d57b450ebea7da6fbf3f` |
| Revit_WSAFCalculations-public | `dev/hot-update-lite-build-baseline-candidate` | 0.6.6 | `52fdf1ca018e9848a4527445117f70b2f2aa5ce0` |

Candidate source branches remain as listed. In the public WFAS_Tools repository, branch pointers were created: `Alpha` → candidate commit `1587723ec193ce671500337726abcea82c4d617a` (4.5.13), and `Stable` → baseline commit `4debf21c7bff3cc6e366b3aad2d400fb176d10a1` (4.5.12). No product source commits, tags or GitHub Releases were added by this branch setup. PBCord and Calculations remain main-only. Do not merge/promote candidates or publish Stable without explicit approval. PBCord's separate acceptance work must not be overwritten or merged by Core maintenance.

## WFAS Update 3 architecture — candidate

- WFAS_Tools and PBCord have product-specific Bootstrap 3.0.0 and Loader integrations on `dev/unified-development-2.0`. Bootstrap validates the initial seed and channel-free descriptor, supports GitHub Releases or an explicitly configured local folder, and delegates runtime ownership to the product Loader.
- The Loader checks exact active/candidate Core bytes and the product/Revit compatibility contract. Hot activation is allowed only through its registered Revit safe-idle gate. A failed gate defers the package to the next Revit start; it does not overwrite the currently loaded Core. Previous-version retention and rollback remain product-owned.
- Bootstrap/Loader changes and incompatible changes require a full installation with Revit closed. Compatible Core-only updates may use the hot path only when the Loader contract explicitly allows it.
- WFAS_Calculations remains independent and uses its own Update 2.1 Bootstrap 2.1.0, Loader and Hot Update Simple contract revision 2. Compatible Core-only packages may be hot-activated after exact-byte/metadata checks and the Revit safe-idle gate; otherwise they defer to next startup. Bootstrap/Loader/contract changes require a closed-Revit migration. Its Update 2.1 store is separate from Tools/PBCord Update 3 stores.
- The employee package contains no installer scripts, standalone EXE, PowerShell, Git, GitHub CLI or .NET SDK. CI build/test tooling remains on hosted runners.
- SHA256 is integrity evidence relative to the included manifest, not independent publisher authentication. No Stable promotion or employee rollout is authorized by a successful CI run alone.

## MetadataWorker disposition

The legacy `tools/MetadataWorker` source is retained separately as historical/optional source. It is not part of Hot Update Simple, the Developer Center build, Developer Center Portable/source archives or new product packages. Developer Center rejects new Worker-bearing packages. Existing installed Worker directories are not modified by the new managed-file set; legacy backup snapshot entries are accepted only for the exact known old filenames and are not restored or rewritten by the new route.

## Developer Center 0.6.6 scope

Remove the Developer Center's legacy Worker compile, packaging, package-inspection and native-build dependencies. Keep the external MetadataApproval helper, local receipt creation, exact baseline copy, package allowlist, queue serialization and existing backup/rollback behavior. Native package reports use `WorkerState=simple-external-approval` for WFAS_Tools and PBCord, and `not-applicable` for Calculations.

## Acceptance discipline

Separate evidence into source review, compilation, automated tests, package validation, clean-Windows installation and manual Revit acceptance. A successful Actions run or matching SHA256 does not prove installation or runtime behavior in Revit. No public Stable release is authorized until all required gates pass.


## Последнее подтверждённое состояние — 2026-12-04

Core candidate source перед этим обновлением документации: `3c4ca0bcc1c78e8d81ff38d92d83263e422d3282`. Developer Center 0.6.6 собран через локальный batch build; Standalone/Portable и Source ZIP прошли автоматические проверки. Текущие продуктовые версии прошли 12/12 полных package-check, интеграция Tools/PBCord — 8/8, внешний PEReader receipt — 8/8. PBCord локальный импорт переведён в режим полной установки без права публиковать hot-update как main. Подробные run ID и оставшиеся ручные gates находятся в `PUBLIC_PREFLIGHT.md`.


## Unified candidate distribution artifact

The current distribution candidate is assembled as one checksummed bundle: [artifact 15856390651](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546408/artifacts/15856390651), SHA256 `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`. It contains Developer Center 0.6.6 Portable/Source, WFAS_Tools 4.5.13, PBCord 0.7.2 and WFAS_Calculations 0.6.6 for Revit 2024–2027, package reports and checksums. The candidate is not a Stable release.

## Practical acceptance candidates — 2026-12-04

WFAS_Tools Alpha 4.5.14 at `46f245073000dd57ac7d157f65872b0c3af27f0b`; PBCord 0.7.3 at `d19065ec030d559a206fa81d165f409d60ff4b95` in isolated `dev/hot-update-acceptance-0.7.3`, not main. Both pair builds compile baseline and candidate from the same engineering source and validate non-core bytes plus ZIP hashes. No changes to engineering core algorithms. PBCord's independent loader was corrected and bumped to 0.7.2 in both rebuilt baseline/candidate packages after a lifecycle test detected missing in-session activation. Tools loader remains 4.5.13. Developer Center 0.6.7 adds compatibility for both build-report formats and exact candidate-loader check for Tools. Both product pair builds and Developer Center 0.6.7 CI passed; the dedicated paired external approval run 47386002091 was still executing at this checkpoint. PBCord main requires explicit approval of draft PR #1. Live Revit acceptance is not complete. The previous 0.6.6 bundle is historical; clean Windows and live Revit acceptance remain open.

## EXE-Free Client — согласованное направление 2026-12-04

[Новый стандарт](EXE_FREE_CLIENT.md): Developer Center и MetadataApproval.exe остаются необязательными домашними/административными средствами. Рабочий клиент использует разрешённые DLL и GitHub Releases без отдельных EXE, скриптов, Git или SDK. Горячая проверка переносится в согласованный in-process компонент с сохранением проверок совместимости и отката; замена загрузчика требует закрытия Revit и разрешённого копирования или IT-развёртывания. Предыдущая реализация внешней квитанции остаётся исторической кандидатной линией до отдельной миграции. Новый путь ещё не реализован и не принят в Revit.

## WFAS Update 2.0 — новая ветка

[План и контракт](UPDATE_2.md) уточняет EXE-Free Client: пользователь подтвердил допустимость автоматического обновления DLL. Постоянный Bootstrap выбирает заранее проверенный версионный каталог при следующем запуске, без ручного копирования при штатном полном обновлении. Хранение: активная и предыдущая принятая версии, одно ожидающее обновление; мягкий лимит 50 MiB на продукт и год Revit. Первая миграция Bootstrap остаётся отдельной. На ветке `dev/update-2.0` начата реализация общего policy-модуля; действующие продуктовые ветки и релизы не изменены.

## WFAS_Tools Update 2.0 first integration checkpoint — 2026-12-04

- Core metadata warning follow-up matrix 47403839889 passed 4/4, including net48 with zero warnings/errors and 32 PE assertions per target.
- Tools isolated `dev/update-2.0` commit `c6eb78cadeb9852adba684da32acdbff2957b864` from Alpha `46f245073000dd57ac7d157f65872b0c3af27f0b`: 4.5.15 candidate, Loader 4.5.15, Bootstrap 2.0.0. Shared sources pinned at Core `edfa653a1e2eee9232b08209a52caf6188aa581b`. Alpha/Stable/main not moved; no releases/tags published.
- Real Revit API compilation and 4/4 product build jobs passed in [Tools run 47408212414](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47408212414), zero warnings/errors. 68/68 actual package/storage/selection assertions (17 per target). Artifacts: 2024 `15880655965`, 2025 `15878829763`, 2026 `15880771125`, 2027 `15880282673`.
- Full-only initial Alpha integration: approved seed, versioned startup delegation to existing Loader, manual background GitHub update check/stage, no legacy in-place updates in versioned mode. CI pair 4.5.15 to 4.5.16 (TEST_PAIR_ONLY, not published) with changed real Loader and byte-identical Bootstrap verifies next-start selection, acknowledgement, previous retention and local rollback state. No live Revit startup or assembly execution in the smoke tests.
- Open: actual Revit load context/ribbon binding, live source download, hot activation and previous-core rollback, production startup approval and full rollback UI, Alpha/Stable selection, Fluent UI, storage diagnostics, net48 PE dependency isolation, real workstation acceptance. Ensure malformed PE pending offers are deferred safely (AssemblyName.GetAssemblyName can throw BadImageFormatException). Do not deploy candidates or promote channels before acceptance.

## Tools hot route checkpoint — 2026-12-04

- Shared `DeferHot` API persists exact pending Hot -> NextStart on failed idle revalidation; Core run [47409966515](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47409966515) passed 4/4, 688 assertions across all targets including the producer fixture.
- Tools isolated dev/update-2.0 candidate 4.5.16, Loader 4.5.16, Bootstrap 2.0.0 (new pre-acceptance bytes), commit `6bfc4db4b0e1ff35a9bbe05d778539819f084b1c`. Shared source pin `364cdf2bb700244300c6a3a9c20a66f60c2fa089`. Actual product CI [47410156099](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47410156099) passed 4/4, zero compiler warnings/errors, 164/164 assertions (20 real DLL metadata/storage and 21 package/selection per target). Four ZIP packages per target: seed 4.5.16, hot-only 4.5.17 and 4.5.18, full-only 4.5.19. Test pairs are not releases.
- Modern Revit 2025–2027 versioned route invokes in-process PE gate on actual active core bytes, validates candidate command types, persists acceptance then changes in-memory command assembly. Long-lived services remain on session core; no in-place file replacement. Old session pins retained through process exit. Manual rollback on safe idle, compatible hot or next-start pointer. If activation fails before acceptance, retain trial pin and recover after process exit; no automatic second loader in same process. Revit 2024 currently stages full only in new route; metadata test in net48 smoke does NOT prove 2024 runtime isolation.
- Pending: isolated net48 metadata runtime route, real Revit safe-idle/command/ribbon binding, diagnostics and storage limits, live GitHub releases/approval, Fluent UI, other two products and actual corporate workstation acceptance. No Alpha/Stable/main pointers or releases changed.

## Update 2.0 repeat code review checkpoint

Scope: common Update 2.0 policy, state/store, package and GitHub transport, startup selection and metadata gate, plus modified Tools Bootstrap/Loader integration and selected engineering command lifetime call sites. Not an exhaustive review of all legacy engineering algorithms or other products. No live Revit invocation.

- Core audit commits `9fb61f148a49f03e88d394236dedad456dae08cb` and `2d1ac4eefa2d4c1be054487ed87bfadb759c83c0`. Runs [47412903226](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47412903226) and [47413530930](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47413530930) passed 4/4 each. Latest suite 748 assertions including producer fixture (187 per target). Channel isolation, explicit rollback protection, corrupt pending quarantine, tag moved during transfer, and accepted corruption recovery with exclusive pin.
- Tools audit `9a2bdf6076ae04072110130bb2b30a65bf8c7da4` passed [47413180145](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47413180145), 4/4, 164 actual-package assertions, no compiler warnings/errors. Initial exact hashes, activation limit fallback, idle reentrancy and visible owned window guards, callback registration before acknowledgment, no re-download of previous/quarantined version. Latest Tools `4ceb710b72b9f0d38ab5b71b45d8eb969c9fc46f` pins Core `2d1ac4eefa2d4c1be054487ed87bfadb759c83c0`; added two real-package accepted corruption regression assertions per target. [Run 47413833587](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47413833587) queued at checkpoint; not claimed passed.
- Open risk register: net48 in-process PE dependency isolation; actual Revit binding/ribbon/idle and external-event lifetime, partial startup cleanup; user-visible release check/status and discard of deferred pending, true storage measurement/soft target and conservatively retained corrupt/partial paths; live GitHub release access and channel promotion policy; no final Stable release until acceptance. PBCord/Calculations not changed. No deployment or official release publication.


## Product hot-update and naming checkpoint — 2026-12-10

- WFAS_Calculations 0.6.8 has the Update 2.1 Bootstrap 2.1.0 and product contract revision 2 wired into the versioned startup route. The Loader now registers only the versioned idle adapter when Bootstrap mode is active; the legacy direct-Loader WFAS-SIMPLE queue is not run in parallel. A compile error caused by the legacy queue's Process method shadowing System.Diagnostics.Process was fixed. Update 2.1 CI run [48570514442](https://github.com/avdeev-dev/Revit_WSAFCalculations-public/actions/runs/48570514442) passed 4/4 Revit targets before CMD guide packaging was added. The current guide-bearing run [48573881992](https://github.com/avdeev-dev/Revit_WSAFCalculations-public/actions/runs/48573881992) passed all four Revit targets, including CMD guide and Fluent icon/WPF smoke checks.
- Calculations migration artifacts now include text-only CMD instructions for clean install and one-time migration from the legacy direct Loader, plus exact SHA256 inventory. The old direct-Loader full-install workflow has been retired; it must not be used as an employee package. The guides preserve the old manifest as a .bak file outside Revit's .addin scan pattern and do not delete/overwrite old Loader/Core files.
- WFAS_Tools install folder and .addin assembly path are WFAS_Tools. The current branch had a stale VKiPT_Utilities.addin filename and old folder path in tools/update3/build-bootstrap.ps1 and tools/update3/Verify/Program.cs; both are corrected. The prior build [48570724706](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/48570724706) passed the new UI audit but failed package build on the stale path. Corrected build run [48573770520](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/48573770520) passed UI audit and all four Revit targets. CLR assembly/namespace identities VKiPT.Utilities.* are intentionally retained to avoid an unreviewed assembly identity migration; no install directory uses VKiPT_Utilities.
- WFAS_Tools UI audit now guards that the System Legend panel is registered on the ВКиПТ Утилиты tab and is not classified as a Test panel, and that Auto Insulation obtains system names using RBS_DUCT_PIPE_SYSTEM_ABBREVIATION_PARAM from model pipe/fitting/accessory categories.
- Current work remains isolated to dev/unified-development-2.0. No Alpha/Stable/main refs, tags, GitHub Releases or employee rollout are changed. Live Revit hot activation, rollback and workstation migration remain open acceptance gates.

## Final CI checkpoint for requested WFAS changes — 2026-12-10

- WFAS_Tools 4.7.10 candidate: [run 48573770520](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/48573770520) completed successfully. UI audit and all four Revit build/package jobs passed. The audit verifies the main-tab placement of “Условные обозначения”, model-backed system abbreviation source, and that manifests/build scripts use the WFAS_Tools install folder. Artifacts: Revit 2024 `16416819773`, 2025 `16419075931`, 2026 `16416914654`, 2027 `16419080857`.
- WFAS_Calculations 0.6.8 candidate: [run 48573881992](https://github.com/avdeev-dev/Revit_WSAFCalculations-public/actions/runs/48573881992) completed successfully, 4/4 Revit targets. It includes Update 2.1 Bootstrap 2.1.0, contract revision 2, CMD clean-install and legacy migration guides, SHA256 inventories, icon rendering smoke and the detailed hot-update explanation. Artifacts: Revit 2024 `16417498905`, 2025 `16416794879`, 2026 `16417394316`, 2027 `16419386200`.
- The current WFAS_Tools install folder is already used by the manifests; stale old folder paths in the Update 3 bootstrap builder and package verifier were fixed. CLR assembly/namespace identities `VKiPT.Utilities.*` remain deliberately unchanged to avoid breaking the loaded assembly contract. The Revit ribbon tab name remains “ВКиПТ Утилиты”.
- These are CI candidate artifacts, not employee Stable releases. No Alpha/Stable/main refs, tags, GitHub Releases or employee rollout were changed. Live Revit hot activation, practical rollback and employee workstation migration remain required acceptance steps.
