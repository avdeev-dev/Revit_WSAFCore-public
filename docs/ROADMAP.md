# Дорожная карта WFAS Core

Обновлено: 2026-12-04. Текущий статус относится к кандидатной линии Public Distribution 1.0; Stable не публикуется.

## 1. Hot Update Simple и Developer Center

- [x] Выбрать упрощённый внешний PEReader approval вместо обязательного MetadataWorker.
- [x] Сохранить локальное подтверждение точных байтов WFAS-SIMPLE-1.
- [x] Убрать MetadataWorkerPackage из исходников, компиляции, диагностики и NativeBuild Developer Center.
- [x] Сохранить совместимость чтения старых snapshot-записей Worker без изменения старых установленных каталогов.
- [x] Обновить Developer Center до 0.6.6 и локальную сборку через BUILD_DEVELOPER_CENTER.bat.
- [x] Запретить PBCord hot update для локальных ZIP; требовать проверенный успешный workflow run ветки main, SHA и VERSION.
- [x] Проверить Standalone EXE, Portable ZIP, Source ZIP, SHA256 и отсутствие MetadataWorker.
- [x] Проверить Portable на Windows Server 2022 с очищенным системным PATH и запуском встроенных MinGit/GitHub CLI.
- [x] Пройти 12/12 проверок текущих пакетов через Developer Center.
- [x] Пройти 8/8 интеграционных сценариев Tools/PBCord и 8/8 внешних PEReader receipt сценариев.
- [ ] Подтвердить Portable на отдельной чистой рабочей станции Windows 10/11.
- [ ] Провести ручную приёмку установки, горячего обновления и отката в работающем Revit.

## 2. Public Distribution 1.0

- [x] Создать независимые public candidate repositories и отдельные candidate branches.
- [x] Собрать и проверить пакеты WFAS_Tools 4.5.13, PBCord 0.7.2 и WFAS_Calculations 0.6.6 для Revit 2024–2027.
- [x] Проверить внутренние и внешние SHA256 и отсутствие MetadataWorker во всех 12 пакетах.
- [x] Собрать единый candidate distribution bundle: Developer Center 0.6.6 Portable/Source + 12 продуктовых ZIP + manifest/checksums (artifact `15856390651`, SHA256 `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`).
- [x] Восстановить публичные каналы WFAS_Tools: Alpha → 4.5.13 candidate, Stable → 4.5.12 baseline; без тегов и GitHub Releases.
- [ ] Проверить комплект на чистой Windows и подтвердить установку нужных продуктов.
- [ ] Получить отдельное разрешение владельца на Stable, tags и GitHub Releases.

## 3. Общая архитектура и дизайн-система

- [ ] Завершить сопоставление фактических SDK, Revit API, зависимостей и идентификаторов всех продуктов.
- [ ] Утвердить версионирование и обратную совместимость общих компонентов Core.
- [ ] Сформировать общие Fluent UI design tokens и библиотеку иконок по проверенным решениям WFAS_Tools/PBCord.
- [ ] Согласовать общие C#-стандарты, диагностику, логирование, обработку ошибок и Revit API adapters.
- [ ] Настроить полную матрицу автоматических тестов и совместной установки Revit 2024–2027.

## 4. Продуктовая независимость

- [ ] Продолжать интеграцию общих компонентов только отдельными согласованными изменениями в каждом продукте.
- [ ] Не менять версии и исходники WFAS_Tools, PBCord или WFAS_Calculations без согласования.
- [ ] Сохранять отдельные release notes, installer, versioning и rollback для каждого продукта.

## Правило выпуска

Зелёный CI, SHA256 и Portable smoke подтверждают только соответствующие автоматические проверки. Они не означают, что Revit installation/runtime acceptance выполнены. Stable не изменять до завершения ручной приёмки и явного разрешения владельца.

## Practical acceptance preparation — 2026-12-04

- [x] WFAS_Tools 4.5.14 source in public Alpha (`46f245073000dd57ac7d157f65872b0c3af27f0b`); paired baseline 4.5.13 and unchanged loader 4.5.13.
- [x] PBCord 0.7.3 source in isolated `dev/hot-update-acceptance-0.7.3` (`d19065ec030d559a206fa81d165f409d60ff4b95`); corrected loader 0.7.2 in both paired 0.7.2/0.7.3 ZIPs. Restored active/history switch after persistence. No main promotion yet.
- [x] Verify actual paired artifacts and SHA256: WFAS_Tools run 47383935142 (4/4), PBCord corrected run 47385172817 (4/4). 20 product archives including unchanged Calculations; 8 paired loader byte comparisons; independent archive audit.
- [x] Build and pass CI for Developer Center 0.6.7 (run 47384475363, artifact 15866780578). User-workstation acceptance remains open.
- [ ] Approve PBCord main promotion (draft PR #1) and produce official main-channel build before live hot activation. No Stable release or tags.
- [ ] Complete dedicated real-pair external PEReader and package-validator run 47386002091; record final result.
- [ ] Complete user workstation and live Revit acceptance (begin with Tools).

## Следующая архитектурная цель — EXE-Free Client

- [x] Согласовано направление: Developer Center дома, на работе только Revit и разрешённые DLL; GitHub — сборка и источник релизов.
- [ ] Согласовать с IT автоматическую загрузку обновлений и допустимые источники.
- [ ] Реализовать версионированный EXE-free контракт пакетов и проверку каналов.
- [ ] Реализовать общий in-process updater и проверку метаданных для Revit 2024–2027.
- [ ] Отдельно внедрить в Tools/PBCord; Calculations — полная установка без EXE.
- [ ] Проверить горячую активацию, откат и полное обновление при закрытом Revit.
- [ ] Пройти корпоративную Windows/Revit приёмку перед Stable.

См. [EXE-Free Client](EXE_FREE_CLIENT.md). Предыдущие результаты CI относятся к прежнему пути, а не к новой реализации.

## WFAS Update 2.0 — новая ветка

[План и контракт](UPDATE_2.md) уточняет EXE-Free Client: пользователь подтвердил допустимость автоматического обновления DLL. Постоянный Bootstrap выбирает заранее проверенный версионный каталог при следующем запуске, без ручного копирования при штатном полном обновлении. Хранение: активная и предыдущая принятая версии, одно ожидающее обновление; мягкий лимит 50 MiB на продукт и год Revit. Первая миграция Bootstrap остаётся отдельной. На ветке `dev/update-2.0` начата реализация общего policy-модуля; действующие продуктовые ветки и релизы не изменены.

## Update 2.0 checkpoint

Common policy, package verifier/producer, disk storage and GitHub release reader/tag binding passed their separate host tests. Startup coordinator added on dev/update-2.0; real Revit adapters and activation tests remain open. No product releases or Stable changed.

- [x] Host-independent startup trial/recovery coordinator, including real killed CI child process; matrix 47402930382 passed 4/4.
- [x] In-process PE compatibility alpha gate using actual compiled synthetic DLLs; matrix 47403504617 passed 4/4 (668 cumulative assertions), one net48 nullable-flow warning corrected in follow-up.
- [ ] Integrate Revit Bootstrap/command routing and hot activation with actual product DLLs, persist approved provenance, validate net48 dependency isolation in Revit and perform end-to-end acceptance.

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

## Unified Development 2.0 / Update 3.0 — 2026-12-08

- Core: channel-free Update3 source settings no longer construct or decode the legacy Update2 `UpdateSource`; regression tests cover GitHub/folder round-trips, rejection of Alpha as a source mode and malformed legacy payloads. Core WPF window is built for net48, net8.0-windows and net10.0-windows and uses the shared Fluent palette with persistent light/dark theme.
- WFAS_Tools 4.7.9: product-specific Update3 Bootstrap, source selection, GitHub/folder clients, real update staging, safe-idle hot activation through the Loader gate, next-start fallback, rollback and 50 MiB soft storage diagnostic integrated on `dev/unified-development-2.0`. Core source pin: `c34d0d2b8f500842f62bb9fb741ab45b64e2e352`; Tools HEAD: `60126fc9c3ef16168f5f407bd5cbfc3a96fc4f72`. Core CI [48130331789](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/48130331789) 7/7; Tools CI [48130740633](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/48130740633) 5/5. Four first-install pilot artifacts generated.
- Safety: primary Tools employee `.addin` remains unchanged. Pilot BAT refuses existing WFAS/Update2/Command Strip installations; clean-profile first install only. No live Revit acceptance, public release, main/stable promotion or employee rollout.
- Next: port the same shared Update3 contract into PBCord 0.7.24 on `dev/unified-development-2.0`, preserving the 0.7.16–0.7.23 ceiling-space fixes. Do not modify the active ceiling-fix branches, `alpha`, `stable`, `main`, or acceptance baselines. Then port WFAS_Calculations 0.6.8. Each product remains independently versioned and must pass its own CI and live Revit acceptance before manifest migration.


## WFAS Unified Development 2.0 — CMD first-install candidates — 2026-12-10

- WFAS_Tools 4.7.10, branch `dev/unified-development-2.0`, HEAD `2ad05735a4da8bedaae9e27aec44f9103b553beb`: manual CMD first-install package path. Client archive allowlist contains Bootstrap, seed and descriptor; no executable installer script. Revit 2024–2027 build matrix is pending.
- PBCord 0.7.28, same candidate branch, HEAD `9c42ba3688de24d83410db5327d437aa8152e410`: same product-specific Update 3 first-install model. PBCord remains independently versioned; ceiling-space fixes are not edited by this installer work.
- WFAS_Calculations 0.6.8, branch `dev/unified-development-2.0`, current candidate HEAD `cddb24dc4de055f55552493c5f206ceb51c0f194`: own Update 2.1 Bootstrap 2.1.0, Loader contract revision 2, shared Hot Update Simple semantics, exact-byte in-process compatibility gate, safe-idle activation and next-start fallback. Candidate migration package contains text-only CMD clean-install and legacy direct-Loader migration guides; direct full-install-only workflow is retired.
- Core documentation now states the product-specific contract split. The intended output is 12 candidate packages (3 products × Revit 2024–2027), not one merged plugin.
- Current CI evidence: WFAS_Tools run `48573770520` passed UI audit and Revit 2024–2027 package builds (4/4); the folder-name audit and model-backed system/legend checks passed. WFAS_Calculations Update 2.1 run `48573881992` is the current guide-bearing candidate matrix; 2024, 2025 and 2027 have passed, 2026 is still running at this checkpoint. The prior Update 2.1 build `48570514442` passed all four targets before the CMD-guide and icon/UI smoke additions; it is not substituted for the current run.
- `EmployeeRollout=false` remains in all product packages. Alpha, Stable, main, tags and GitHub Releases are unchanged. No employee deployment is authorized.

Next gates: finish CI for all 12 product/year builds; inspect each outer ZIP, exact file allowlist, SHA256 inventory, embedded seed where applicable and CMD simulation; then perform clean-workstation and live Revit acceptance. Revit 2024 is the first practical target. Revit 2025–2027 remain separate compatibility checks. A successful CI run is not live Revit acceptance.
