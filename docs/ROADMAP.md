# WFAS Unified Development 2.0 / Update 3.0 — дорожная карта

1. Синхронизировать Core и продуктовую документацию с одной main и отказом от Alpha/Stable branches/channels.
2. [x] Внедрить общий ToolsRegistry contract во все три продукта, сохранив продуктовые каталоги и права. Кандидатные адаптеры добавлены; подтвердить их отдельными CI и live Revit checks.
3. [ ] Завершить интеграцию channel-free Update 3.0 Bootstrap/Loader/version-store/publisher contracts; общие source snapshots уже совпадают и привязаны к Core commit d3bb31870f36d90076599ba5640df67ca7033c76.
4. Завершить CMD-only first install для каждого продукта; на ПК сотрудника не запускать BAT/EXE/PowerShell и не требовать Git/SDK.
5. Перевести WFAS_Calculations с Update 2.1 на Update 3.0; не мигрировать старое хранилище, использовать clean install.
6. Удалить из нового пути Update2 channel selectors, Alpha/Stable workflows, scripts и UI. Исторические Update2 материалы пометить legacy.
7. Пройти CI 2024–2027, package allowlist, SHA256, source pin checks и независимые продуктовые smoke tests.
8. Провести практическую приёмку: сначала Revit 2024, затем 2027; чистая установка, совместная загрузка трёх продуктов, Hot Update Simple, busy fallback, rollback.
9. После acceptance объединить candidate изменения в main каждого продукта и выпускать продукты независимо одним потоком.
10. Удалить legacy Alpha/Stable branches только после очистки workflows/docs/UI и проверки отсутствия зависимостей.

## Приоритеты по решению владельца (11.12.2026)

- Developer Center исключён из активного плана до отдельного решения владельца. Существующий код сохраняется как legacy; не использовать его Alpha/Stable операции для Update 3.0. Переработка Developer Center не является условием приёмки трёх плагинов.
- Первоначальная установка — только ручные команды стандартного Windows CMD с путём к сетевой папке. Не запускать BAT, PowerShell или сторонний EXE; не требовать Git, Python или SDK на ПК сотрудника.
- Следующий приоритет: проверка Hot Update Simple, полного обновления и отката; продуктовые исправления, новые независимые версии, комплект LOCAL_UPDATE и CMD Initial Install для практической приёмки Revit 2024. Публикация сотрудникам — только после отдельного согласования; не привязывать её к Developer Center.

CI green не означает LIVE_ACCEPTED. Не менять инженерные алгоритмы в рамках механической унификации.
