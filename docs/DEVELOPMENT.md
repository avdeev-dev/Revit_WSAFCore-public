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
