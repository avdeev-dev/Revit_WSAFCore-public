# WFAS Core

Общие компоненты и технические стандарты экосистемы WFAS для Autodesk Revit 2024–2027. Core не является устанавливаемым плагином.

- [WFAS Tools](https://github.com/avdeev-dev/Revit_WSAFTools-public)
- [WFAS Calculations](https://github.com/avdeev-dev/Revit_WSAFCalculations-public)
- [PBCord](https://github.com/avdeev-dev/Revit_PBCord-public)

Компоненты: platform (общая архитектура и тесты), tools/DeveloperCenter, tools/MetadataApproval и tools/PluginInstaller. Исходники tools/MetadataWorker сохранены отдельно как legacy-материал; они не входят в Hot Update Simple, сборку Developer Center или продуктовые пакеты. Продукты имеют собственные версии и не требуют установки друг друга. Developer Center предназначен для разработчика, Installer — для обычной установки пакетов при закрытом Revit.

## Сборки

GitHub Actions: platform-tests, Developer Center standalone/Portable (в Portable встроены MinGit и GitHub CLI) и Installer. Проверка Revit 2024–2027 выполняется отдельной матрицей. Автономные тесты и SHA256 не заменяют практическую приёмку в Revit.

## Документация

- [Архитектура](docs/ARCHITECTURE.md)
- [Контекст проекта](docs/PROJECT_CONTEXT.md)
- [UI](docs/UI_STANDARD.md)
- [Разработка](docs/DEVELOPMENT.md)
- [Дорожная карта](docs/ROADMAP.md)
- [Hot Update Simple](docs/HOT_UPDATE_SIMPLE.md)
- [EXE-Free Client — новая архитектурная цель](docs/EXE_FREE_CLIENT.md)
- [Первоначальная установка Update 3 через CMD без сценариев](docs/CMD_INITIAL_INSTALL.md)
- [WFAS Update 2.0 — план и контракт](docs/UPDATE_2.md)
- [Public Distribution](docs/PUBLIC_DISTRIBUTION.md)
- [Preflight распространения](docs/PUBLIC_PREFLIGHT.md)
- [Безопасность](SECURITY.md)

## Лицензия

Собственный код — MIT (LICENSE). Условия сторонних материалов и компонентов определяются их собственными лицензиями. Не публикуйте рабочие модели, персональные данные, секреты и необработанные журналы.
