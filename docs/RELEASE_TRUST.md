# WFAS Update 3.0 — integrity and trust

## Утверждённая политика
- Один поток публикации каждого продукта из принятого main; нет Alpha/Stable branches, channels или channel identity.
- Источник — фиксированный официальный GitHub repository/release либо согласованная администратором сетевая папка.
- Проверять product, version, Revit year, bounded archive size, exact allowlisted paths, inner manifest, SHA256 и built-in assembly identity.
- SHA256 — контроль целостности, не независимая аутентификация издателя, если пакет и checksum получены из одного источника.
- Перед установкой/публикацией требуется явное подтверждение пользователя/администратора.
- Сохранять safe extraction, atomic state transition, active version pins, backup, rollback и next-start fallback.
- Не перезаписывать загруженные DLL. Bootstrap/Loader/contract/dependency changes требуют закрытого Revit и clean install.
- В Update 3.0 не использовать MetadataWorker, PEReader/Metadata48 compatibility worker или custom metadata contract gate. Оставить только пакетные SHA256, встроенную проверку AssemblyName/Version и проверку доступности команд после загрузки.
- Внешняя подпись, production keys, detached signatures, remote approval catalog и cryptographic rollback chain отложены; не включать без нового решения владельца.
- На рабочем ПК не требуются и не запускаются EXE/BAT/PowerShell. Initial install — ручные CMD-команды из доверенной серверной папки.

## Уровни доказательств
REQUESTED, IMPLEMENTED, CI_PASSED, LIVE_ACCEPTED и RELEASED — разные состояния. Не повышать CI до live acceptance и не считать acceptance разрешением на release без решения владельца.
