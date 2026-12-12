# Архитектура и совместимость WFAS

## Границы продуктов
WFAS_Tools — автоматизация инженерного проектирования. WFAS_Calculations — самостоятельные инженерные расчёты по BIM-модели. PBCord — независимая BIM-координация. WFAS_Core — общие стандарты, source snapshots, тесты и build/release tooling; не пользовательский Revit add-in.

Каждый продукт сохраняет собственные исходники, AddInId, AssemblyName, настройки, установку и версионность. Не создавать runtime-зависимость одного продукта от другого.

## Ветки и релизы
Для каждого продукта одна каноническая ветка main. Alpha/Stable branches и каналы обновления отменены. Временные dev/... branches — только рабочие кандидаты. Stable в ToolsRegistry — статус функции, не канал, не ветка и не тип релиза.

## ToolsRegistry
Общий контракт WFAS.ToolsRegistry использует ToolKind: Stable, Experimental, Service, Retired и ToolMode: Work/Test. Каждый продукт владеет своим каталогом команд. Реестр не заменяет систему прав. Service controls видимы в обоих режимах; Stable — Work; Experimental — Test; Retired и неизвестные команды недоступны. Экспериментальная команда исполняется только после явного Test mode и прохождения host lifecycle gate.

## Целевые платформы
| Revit | Целевая среда |
|---|---|
| 2024 | .NET Framework 4.8 |
| 2025–2026 | .NET 8 |
| 2027 | .NET 10 |

Проверять реальные TargetFramework, API references и сборочные проекты каждого продукта.

## Общие исходники
- Чистую логику отделять от Revit API и продуктовых адаптеров.
- Общие source snapshots версионируются в Core и копируются в продукт с точным SHA.
- Не использовать автоматическое обновление source dependencies.
- Продуктовые различия в правах, интерфейсе и инженерном поведении не затирать механической синхронизацией.

## Revit API и UI
- Revit API вызывается только в допустимом контексте.
- Modeless WPF использует ExternalEvent там, где требуется доступ к модели.
- Document/Element/API объекты не передавать в фоновые задачи; использовать DTO и чистые данные.
- Изменения модели выполнять в корректных транзакциях, поддерживать отмену и обработку ошибок.
- Fluent WPF/MVVM, единые токены, иконки, DPI и темы.

## Update 3.0
Общий source snapshot WFAS.Update3 содержит channel-free wire descriptor, Bootstrap/Loader host lifecycle, version store, package verification и две общие Fluent WPF UI части Update3Window/FluentPaletteSource. WFAS.Update2.1 snapshot сохранён отдельно только для traceability legacy. Старый WFAS.Update project не является новым клиентским Update3 контрактом. Внешний descriptor не содержит channel или branch selector; внутренние legacy Update2-типы не должны попадать в новую схему публикации.

Текущая кандидатная интеграция:
- WFAS_Tools, PBCord и WFAS_Calculations имеют собственные Update 3 Bootstrap/Loader adapters. Кандидатные сборки CMD Initial Install и LOCAL_UPDATE прошли CI для Revit 2024–2027 на 11.12.2026; практическая совместная приёмка ещё не выполнена.
- Update2/Update2.1 workflows и исходники сохраняются только для исторической совместимости; не использовать их для новых пакетов Update3.
- Для Calculations обязательны инженерные regression checks перед созданием Update3 пакетов, независимо от WPF UI smoke tests.
- CMD first-install contract: текстовые команды ручного ввода, без BAT/EXE/PowerShell/Git/SDK на ПК сотрудника.
- Update 2.x store не мигрируется. Если preflight обнаруживает старую установку/хранилище, установка останавливается; автоматическое удаление или перезапись запрещены.
- Hot Update Simple только при проверенных SHA256/AssemblyName и доступности команд после runtime activation; без MetadataWorker/PEReader. При несовместимости или занятом Revit — next-start.
- SHA256 — целостность, не независимая аутентификация издателя. Внешняя подпись/ключевая инфраструктура не входит в согласованный объём.

Контрольная точка 12.12.2026: Bootstrap 3.0.1, общий Fluent UI, горячее обновление/откат/повторная установка подтверждены владельцем в Revit 2024; next-start с изменённым Loader подтверждён отдельно на WFAS_Calculations 0.7.2 → 0.7.3. Штатные Core-only CI для трёх продуктов зелёные. Подробные commit/run и ограничения приёмки — ROADMAP.md. Восстановление несовместимого Bootstrap — отдельная ручная процедура при закрытом Revit, без автоматического удаления, см. UPDATE3_REPAIR.md. Не считать весь инженерный функционал или другие годы Revit практически принятыми.
