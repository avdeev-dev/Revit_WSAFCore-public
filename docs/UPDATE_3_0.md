# WFAS Update 3.0 — единый контракт

## Цель
Один простой механизм установки и обновления WFAS_Tools, WFAS_Calculations и PBCord. Продукты остаются независимыми, но используют общий channel-free contract.

## Release model
- Один release stream каждого продукта из его main.
- В wire descriptor и package identity нет Alpha/Stable channel или branch selector.
- ToolsRegistry описывает зрелость функций и не влияет на версию/канал пакета.
- Версии продуктов независимы.

## Bootstrap / Loader / package
- У каждого продукта собственный Bootstrap adapter, Loader, AddInId, AssemblyName, .addin и store.
- Общие host-independent contracts и source files хранятся в Core и копируются с точным Core SHA.
- Package allowlist, bounded size, inner manifest, SHA256 и проверки product/year/version/assembly identity обязательны.
- Не создавать shared runtime DLL как обязательную зависимость продуктов.

## Initial installation
- Переход с Update 2.x — чистая установка при закрытом Revit.
- Не мигрировать Update2 store и не перезаписывать существующую установку.
- Сотрудник вручную вводит команды в обычном CMD; администратор задаёт путь к подготовленной сетевой папке.
- На ПК сотрудника не запускаются BAT/EXE/PowerShell и не требуются Git/.NET SDK/Developer Center.
- Если preflight обнаруживает конфликт или старую установку, остановиться и сообщить; не удалять/переименовывать файлы автоматически.

## Updates
- Источники: официальный GitHub Releases и согласованная сетевая папка.
- SHA256 подтверждает целостность; внешняя подпись и инфраструктура ключей не входят в согласованный объём.
- Hot Update Simple только для совместимого payload и безопасного idle.
- Если Revit занят или меняется Bootstrap/Loader/contract/dependency, отложить до следующего запуска.
- Сохранять active pin, предыдущую проверенную версию, atomic staging/activation, rollback и interrupted-install recovery.
- Не выполнять тихий downgrade или silent install.

## Product status
- WFAS_Tools: Update3 candidate, CMD first-install guide and package workflow present; ToolsRegistry integration is in progress.
- PBCord: Update3 first-install candidate and 4-year CI present; ToolsRegistry integration is in progress.
- WFAS_Calculations: still on Update2.1 candidate; Update3 first-install and migration are not complete. This blocks unified employee rollout.

## Acceptance
Для каждого продукта и Revit 2024–2027 проверить clean install, correct .addin, package/hash checks, GitHub/network update, safe Hot Update Simple, busy fallback, rollback, совместную загрузку и сохранность пользовательских настроек/моделей. CI не заменяет live Revit acceptance.
