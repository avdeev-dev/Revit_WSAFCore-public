# WFAS Unified Development & Distribution 2.0 / Update 3.0

Статус: согласованное направление владельца; реализация остаётся кандидатной до CI и практической приёмки.

## 1. Единая модель
- Одна каноническая ветка main на каждый продукт.
- Alpha/Stable branches и каналы обновления отменены.
- Временные dev/... branches допустимы только для разработки; после проверки изменения объединяются в main.
- Один поток публикации на продукт; версии WFAS_Tools, WFAS_Calculations и PBCord независимы.
- Release tags могут отражать версию продукта, но не должны иметь channel semantics.
- Legacy Alpha/Stable workflows/scripts/docs/branches не используются для нового выпуска и удаляются после миграции и проверки ссылок.

## 2. ToolsRegistry
ToolKind: Stable, Experimental, Service, Retired. ToolMode: Work/Test. Stable — статус инструмента, не канал. Каждый продукт владеет собственным каталогом. Registry не заменяет права. Experimental не требует отдельной сборки или релиза.

## 3. Update 3.0
- Один channel-free Bootstrap / Loader / Core / Update Center contract.
- Источники: фиксированный официальный GitHub repository/release и согласованная сетевая папка.
- Сотруднику не нужны Git, .NET SDK, Developer Center, EXE, BAT или PowerShell.
- Первоначальная установка — ручные команды CMD с заданным администратором серверным путём. Текстовая инструкция не запускается как script.
- Переход с Update 2.x — clean install при закрытом Revit. Старое хранилище не мигрировать, существующую установку/настройки не перезаписывать.
- Проверять product/year/version, bounded size, exact allowlist, SHA256, assembly identity и совместимость.
- Safe staging, atomic activation, active pins, backup, rollback, busy guards и next-start fallback.
- Hot Update Simple только при совместимом payload и безопасном idle.
- SHA256 подтверждает целостность, но не независимую подлинность издателя. Внешняя подпись и отдельная инфраструктура ключей не входят в согласованный объём.

## 4. Публикация
Перед публикацией проверить точный main SHA, версию, успешную матрицу Revit 2024–2027, package integrity и live Revit acceptance. Публикация требует явного разрешения владельца. CI green и публичная видимость репозитория не являются разрешением на массовое развёртывание.
