# Процесс разработки и приёмки

1. Перед началом проверить репозиторий, ветку, VERSION.txt и базовый commit SHA.
2. Работать в отдельной ветке; main — интеграционная базовая линия. Не изменять другие продукты без согласования.
3. Проверить diff, обработку ошибок, транзакции, Revit API, секреты и зависимости.
4. Собирать отдельно для каждой поддерживаемой версии Revit; сохранять журнал сборки.
5. На Windows проверять запуск, повторные команды, отмену, закрытие документов, перенос окон, DPI, несколько мониторов, совместную установку всех продуктов.
6. Для инженерных расчётов — контрольные примеры, единицы, граничные условия и проверка нормативных ссылок.
7. Результаты маркировать: статический анализ, сборка, тесты Revit, ручная приёмка. Не выдавать непроведённые проверки за выполненные.
8. Релизы и теги независимы. Обновление общих компонентов — отдельное изменение в каждом продукте.
9. Не хранить токены, пароли, локальные пользовательские конфиги, логи с персональными данными, модели заказчиков и сборочные артефакты в Git. Перед публикацией проверять staged diff.
10. Обновления и откат тестировать на отдельном окружении; не перезаписывать загруженные DLL небезопасным способом.

Защиту main, PR и проверки CI настроить отдельно после определения процесса сборки.


## Текущая кандидатная линия — 2026-12-04

Разработка распространения выполняется только в кандидатных ветках:

- Core / Tools / PBCord: `dev/hot-update-simple-candidate`.
- Calculations: `dev/hot-update-lite-build-baseline-candidate`.

Зафиксированные версии: WFAS_Tools 4.5.13, PBCord 0.7.2, WFAS_Calculations 0.6.6; Developer Center 0.6.6. В публичном WFAS_Tools созданы ветки Alpha (4.5.13) и Stable (4.5.12); теги и Releases не создавались. Перед следующим изменением заново проверить HEAD, VERSION и документацию соответствующего репозитория.

Последняя автоматическая приёмка Core-кандидата:

- 12/12 текущих продуктовых пакетов Revit 2024–2027 приняты полным `Developer Center --package-check` после проверки внешнего SHA256.
- 8/8 кандидатных интеграционных сценариев Tools/PBCord пройдены.
- 8/8 внешних PEReader / WFAS-SIMPLE-1 receipt сценариев пройдены.
- Developer Center собран через `BUILD_DEVELOPER_CENTER.bat --compile-only`; Portable и Source ZIP проверены на отсутствие MetadataWorker; Portable smoke прошёл с ограниченным системным PATH.

Подробные run ID и остаточные gates ведутся в `PUBLIC_PREFLIGHT.md`. Эти результаты подтверждают сборку, упаковку и host-side интеграцию, но не заменяют установку и ручную проверку в Revit. Stable, теги и employee distribution не публиковать без отдельного подтверждения владельца.


## Distribution bundle completion — 2026-12-04

The unified candidate distribution workflow completed 21/21 jobs successfully. The bundle includes Developer Center 0.6.6 Portable/Source, all 12 current product/year ZIPs, validation/build reports, manifest and SHA256 sums. Artifact: [15856390651](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47362546408/artifacts/15856390651). SHA256: `58E136595FF2D0CAA1945492D870E20349C7B8592486AEA7FD2F5EAB3DC276AD`. External PEReader receipt matrix passed 8/8 in run `47362546447`. Remaining acceptance is on a separate clean Windows 10/11 workstation and in live Revit; Stable is not published.

## EXE-Free Client — согласованное направление 2026-12-04

[Новый стандарт](EXE_FREE_CLIENT.md): Developer Center и MetadataApproval.exe остаются необязательными домашними/административными средствами. Рабочий клиент использует разрешённые DLL и GitHub Releases без отдельных EXE, скриптов, Git или SDK. Горячая проверка переносится в согласованный in-process компонент с сохранением проверок совместимости и отката; замена загрузчика требует закрытия Revit и разрешённого копирования или IT-развёртывания. Предыдущая реализация внешней квитанции остаётся исторической кандидатной линией до отдельной миграции. Новый путь ещё не реализован и не принят в Revit.


## WFAS Unified Development 2.0 — CMD first-install candidates — 2026-12-10

- WFAS_Tools 4.7.10, branch `dev/unified-development-2.0`, HEAD `2ad05735a4da8bedaae9e27aec44f9103b553beb`: manual CMD first-install package path. Client archive allowlist contains Bootstrap, seed and descriptor; no executable installer script. Revit 2024–2027 build matrix is pending.
- PBCord 0.7.28, same candidate branch, HEAD `9c42ba3688de24d83410db5327d437aa8152e410`: same product-specific Update 3 first-install model. PBCord remains independently versioned; ceiling-space fixes are not edited by this installer work.
- WFAS_Calculations 0.6.8, branch `dev/unified-development-2.0`, current candidate HEAD `cddb24dc4de055f55552493c5f206ceb51c0f194`: own Update 2.1 Bootstrap 2.1.0, Loader contract revision 2, shared Hot Update Simple semantics, exact-byte in-process compatibility gate, safe-idle activation and next-start fallback. Candidate migration package contains text-only CMD clean-install and legacy direct-Loader migration guides; direct full-install-only workflow is retired.
- Core documentation now states the product-specific contract split. The intended output is 12 candidate packages (3 products × Revit 2024–2027), not one merged plugin.
- Current CI evidence: WFAS_Tools run `48573770520` passed UI audit and Revit 2024–2027 package builds (4/4); the folder-name audit and model-backed system/legend checks passed. WFAS_Calculations Update 2.1 run `48573881992` is the current guide-bearing candidate matrix; 2024, 2025 and 2027 have passed, 2026 is still running at this checkpoint. The prior Update 2.1 build `48570514442` passed all four targets before the CMD-guide and icon/UI smoke additions; it is not substituted for the current run.
- `EmployeeRollout=false` remains in all product packages. Alpha, Stable, main, tags and GitHub Releases are unchanged. No employee deployment is authorized.

Next gates: finish CI for all 12 product/year builds; inspect each outer ZIP, exact file allowlist, SHA256 inventory, embedded seed where applicable and CMD simulation; then perform clean-workstation and live Revit acceptance. Revit 2024 is the first practical target. Revit 2025–2027 remain separate compatibility checks. A successful CI run is not live Revit acceptance.
