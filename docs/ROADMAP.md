# Дорожная карта WFAS Core

Обновлено: 2026-12-04. Текущий статус относится к кандидатной линии Public Distribution 1.0; Stable не публикуется.

## 1. Hot Update Simple и Developer Center

- [x] Выбрать упрощённый внешний PEReader approval вместо обязательного MetadataWorker.
- [x] Сохранить локальное подтверждение точных байтов WFAS-SIMPLE-1.
- [x] Убрать MetadataWorkerPackage из исходников, компиляции, диагностики и NativeBuild Developer Center.
- [x] Сохранить совместимость чтения старых snapshot-записей Worker без изменения старых установленных каталогов.
- [x] Обновить Developer Center до 0.6.5 и локальную сборку через BUILD_DEVELOPER_CENTER.bat.
- [x] Проверить Standalone EXE, Portable ZIP, Source ZIP, SHA256 и отсутствие MetadataWorker.
- [x] Проверить Portable на Windows Server 2022 с очищенным системным PATH и запуском встроенных MinGit/GitHub CLI.
- [x] Пройти 12/12 проверок текущих пакетов через Developer Center.
- [x] Пройти 8/8 интеграционных сценариев Tools/PBCord и 8/8 внешних PEReader receipt сценариев.
- [ ] Подтвердить Portable на отдельной чистой рабочей станции Windows 10/11.
- [ ] Провести ручную приёмку установки, горячего обновления и отката в работающем Revit.

## 2. Public Distribution 1.0

- [x] Создать независимые public candidate repositories и отдельные candidate branches.
- [x] Собрать и проверить пакеты WFAS_Tools 4.5.13, PBCord 0.7.2 и WFAS_Calculations 0.6.6 для Revit 2024–2027.
- [x] Проверить внутренние и внешние SHA256 и отсутствие MetadataWorker во всех 12 пакетах.
- [x] Собрать единый candidate distribution bundle: Developer Center Portable + 12 продуктовых ZIP + manifest/checksums (artifact `15852357553`, SHA256 `D20C1C6A274503DE2D9D48E3BC1A566C32943F58AA769F984301157BB9D31112`).
- [ ] Проверить комплект на чистой Windows и подтвердить установку нужных продуктов.
- [ ] Получить отдельное разрешение владельца на Stable, tags и GitHub Releases.

## 3. Общая архитектура и дизайн-система

- [ ] Завершить сопоставление фактических SDK, Revit API, зависимостей и идентификаторов всех продуктов.
- [ ] Утвердить версионирование и обратную совместимость общих компонентов Core.
- [ ] Сформировать общие Fluent UI design tokens и библиотеку иконок по проверенным решениям WFAS_Tools/PBCord.
- [ ] Согласовать общие C#-стандарты, диагностику, логирование, обработку ошибок и Revit API adapters.
- [ ] Настроить полную матрицу автоматических тестов и совместной установки Revit 2024–2027.

## 4. Продуктовая независимость

- [ ] Продолжать интеграцию общих компонентов только отдельными согласованными изменениями в каждом продукте.
- [ ] Не менять версии и исходники WFAS_Tools, PBCord или WFAS_Calculations без согласования.
- [ ] Сохранять отдельные release notes, installer, versioning и rollback для каждого продукта.

## Правило выпуска

Зелёный CI, SHA256 и Portable smoke подтверждают только соответствующие автоматические проверки. Они не означают, что Revit installation/runtime acceptance выполнены. Stable не изменять до завершения ручной приёмки и явного разрешения владельца.
