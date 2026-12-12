# WFAS Core

## Активная целевая платформа — решение владельца от 12.12.2026

Revit 2024 (.NET Framework 4.8) — единственная активная целевая платформа WFAS_Core, WFAS_Tools, WFAS_Calculations и PBCord. С этого момента разработка, обязательная совместимость, сборка, CI, приёмка и новые установочные комплекты/LOCAL_UPDATE выполняются только для Revit 2024. Revit 2025–2027 отложены до отдельного решения владельца; не создавать для них задачи, не собирать и не требовать их тестирования для завершения текущего плана. Существующие исходники, условные TargetFramework/API ветви, закреплённые DLL и исторические результаты сохранить без изменений. При возвращении к этим платформам провести отдельную актуализацию и приёмку. Это решение имеет приоритет над прежними требованиями 2024–2027 и историческими записями.


Центральный архитектурный и технический центр экосистемы WFAS для Autodesk Revit 2024–2027. Core не является устанавливаемым плагином.

## Продукты
- [WFAS_Tools](https://github.com/avdeev-dev/Revit_WSAFTools-public) — ВКиПТ Утилиты.
- [WFAS_Calculations](https://github.com/avdeev-dev/Revit_WSAFCalculations-public) — ВКиПТ Расчёты.
- [PBCord](https://github.com/avdeev-dev/Revit_PBCord-public) — BIM-координация.

Продукты сохраняют собственные исходники, AddInId, AssemblyName, настройки, установку и независимую версионность. Общие исходники вендорятся контролируемо с точным Core commit SHA; общая runtime DLL не должна связывать продукты.

## Обязательная модель
- Одна каноническая ветка main на продукт.
- Alpha/Stable branches и каналы обновления отменены.
- Временные dev/... branches используются только для разработки и после CI/live acceptance интегрируются в main.
- ToolsRegistry задаёт статусы Stable, Experimental, Service, Retired. Stable — статус инструмента, не канал.
- Целевой механизм — channel-free WFAS Update 3.0, один поток публикации из main.
- Переход с Update 2.x — чистая установка при закрытом Revit, без миграции старого хранилища.

## Компоненты
platform содержит общие контракты, чистую логику, WPF/MVVM, диагностику, настройки, геометрию, ToolsRegistry и Update 3.0. Developer Center/Installer — административные средства и не обязательны для сотрудника. Старые MetadataWorker/MetadataApproval материалы не входят в клиентский путь Update 3.0.

## Документация
- [Архитектура](docs/ARCHITECTURE.md)
- [Дизайн-система](docs/UI_STANDARD.md)
- [Процесс разработки](docs/DEVELOPMENT.md)
- [Дорожная карта](docs/ROADMAP.md)
- [Контекст проекта](docs/PROJECT_CONTEXT.md)
- [ToolsRegistry](docs/TOOLS_REGISTRY.md)
- [WFAS Update 3.0](docs/UPDATE_3_0.md)
- [Первоначальная установка через CMD](docs/CMD_INITIAL_INSTALL.md)
- [Hot Update Simple](docs/HOT_UPDATE_SIMPLE.md)
- [Единая схема распространения](docs/PUBLIC_DISTRIBUTION.md)
- [Preflight](docs/PUBLIC_PREFLIGHT.md)
- [Legacy Update 2.x](docs/UPDATE_2.md)

CI и автономные тесты не заменяют практическую приёмку в Revit. Не публиковать релизы и не выполнять массовое развёртывание без решения владельца.
