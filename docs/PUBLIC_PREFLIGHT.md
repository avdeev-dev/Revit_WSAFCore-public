# WFAS Update 3.0 — preflight

1. Проверить репозиторий, временную candidate branch, HEAD, VERSION.txt и базовый commit.
2. Проверить diff и историю на секреты, корпоративные пути, конфиги, модели заказчиков и внутренние логи.
3. Проверить лицензии кода, иконок, библиотек, нормативных материалов и ресурсов.
4. Проверить фиксированный официальный источник обновлений и корректные product/year/version.
5. Проверить bounded package size, exact ZIP allowlist, SHA256 manifest, assembly identity и Revit compatibility.
6. Проверить employee-side initial install: ручные CMD-команды, сетевой путь администратора, никаких BAT/EXE/PowerShell/Git/SDK.
7. Убедиться, что чистая установка выполняется при закрытом Revit. Если обнаружена старая Update2 установка/manifest/store, остановиться; не мигрировать, не удалять и не перезаписывать автоматически.
8. Проверить Hot Update Simple only-if-safe, busy guards, active pin, atomic staging/activation, rollback и interrupted install recovery.
9. Собрать Revit 2024–2027 и проверить точные артефакты. Практически запустить Revit 2024 и 2027.
10. Проверить совместную установку трёх продуктов и сохранность пользовательских настроек/моделей.
11. Не менять visibility, не удалять branches/tags, не публиковать release и не запускать массовую установку без явного разрешения владельца.

CI и hash checks не заменяют live Revit acceptance. Preflight не является автоматическим разрешением на выпуск.
