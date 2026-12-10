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
- WFAS_Tools: Update3 candidate and CMD first-install workflow present; ToolsRegistry integrated. Its versioned hot path now uses package SHA/identity checks and runtime command validation, without MetadataWorker or PEReader.
- PBCord: Update3 CMD first-install candidate present; ToolsRegistry integrated. PortRuntime hot path now uses the same simple hash/version/command validation.
- WFAS_Calculations: ToolsRegistry integrated; Update3 CMD first-install workflow has been added and is under CI validation. Migration from the active Update2.1 route and live acceptance remain incomplete. This blocks unified employee rollout.

## Acceptance
Для каждого продукта и Revit 2024–2027 проверить clean install, correct .addin, package/hash checks, GitHub/network update, safe Hot Update Simple, busy fallback, rollback, совместную загрузку и сохранность пользовательских настроек/моделей. CI не заменяет live Revit acceptance.
