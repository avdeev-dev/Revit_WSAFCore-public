# WFAS Core

Общие компоненты и технические стандарты экосистемы WFAS для Autodesk Revit 2024–2027. Core не является устанавливаемым плагином.

- [WFAS Tools](https://github.com/avdeev-dev/Revit_WSAFTools-public)
- [WFAS Calculations](https://github.com/avdeev-dev/Revit_WSAFCalculations-public)
- [PBCord](https://github.com/avdeev-dev/Revit_PBCord-public)

Компоненты: platform (общая архитектура и тесты), tools/MetadataWorker, tools/DeveloperCenter, tools/PluginInstaller. Продукты имеют собственные версии и не требуют установки друг друга. Developer Center предназначен для разработчика, Installer — для обычной установки пакетов при закрытом Revit.

## Сборки

GitHub Actions: ручной запуск platform-tests, Developer Center (EXE без MinGit и GitHub CLI) и Installer. Проверка Revit 2024–2027 — отдельная матрица. Принятые релизы публикуются отдельно после испытаний. Автономные тесты не заменяют практическую приёмку в Revit.

## Документация

- [Архитектура](docs/ARCHITECTURE.md)
- [UI](docs/UI_STANDARD.md)
- [Разработка](docs/DEVELOPMENT.md)
- [Безопасность](SECURITY.md)

## Лицензия

Собственный код — MIT (LICENSE). Условия сторонних материалов и компонентов определяются их собственными лицензиями. Не публикуйте рабочие модели, персональные данные, секреты и необработанные журналы.
