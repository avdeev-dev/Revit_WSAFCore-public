WFAS Developer Center 0.6.7 Portable — реальные ветки GitHub

Hot Update Simple: проверка совместимости выполняется внешним MetadataApproval.exe через PEReader и создаёт локальное подтверждение WFAS-SIMPLE-1. Для PBCord горячая очередь доступна только для пакета, загруженного из успешного workflow run ветки main; локально импортированный ZIP допускает только полную установку и никогда не помечается как main. Developer Center больше не компилирует, не упаковывает и не требует MetadataWorker. Новые пакеты с MetadataWorker отклоняются. Старые каталоги MetadataWorker, оставшиеся от прежних установок, не входят в управляемый набор файлов и не изменяются; старые резервные копии продолжают читаться. MetadataApproval.exe входит только в Portable Developer Center, не в продуктовые ZIP. В локальных отчётах WFAS_Tools и PBCord указывается WorkerState=simple-external-approval; для WFAS_Calculations — not-applicable.

WFAS_Tools: Alpha — разработка, Stable — релизы сотрудников. Скачать с GitHub получает успешную сборку Alpha, проверяет workflow, SHA и принадлежность коммита Alpha. Установить Alpha — только из такой сборки. Выбор Alpha — история успешных запусков Alpha, а не локальный архив. Подготовка переноса создаёт PR из отдельной ветки на точном выбранном SHA после проверки четырёх ZIP и подтверждения ручной приёмки. PR не сливается автоматически; требуется новая версия выше Stable и ненулевые изменения относительно Stable. После слияния и сборки Stable публикуется официальный GitHub Release по существующей процедуре. Выложить Stable — скачивает последний опубликованный не предварительный Release, проверяет достижимость коммита тега из Stable, VERSION.txt, SHA256 GitHub asset, внутренний пакет и просит подтвердить приёмку. Копирует только ZIP выбранного года в настроенный источник сотрудников. Не перезаписывает. Если последний Release не принадлежит Stable, останавливается. Локальные ZIP и сборки не считаются Alpha; для WFAS_Tools эти действия скрыты на основном экране. Для Calculations/PBCord пока main, Stable-кнопки отключены до согласования веток. Источники Git для WFAS_Tools закреплены на Alpha; существующая локальная main не переключается автоматически. Новая схема заменяет прежнюю прямую публикацию. GitHub Release требуется для Stable. CI проверяет приложение и отдельные условия веток/хешей; авторизованная работа с настоящими GitHub ветками и Revit проверяется отдельно.

История прежних версий (не действующий регламент):

WFAS Developer Center 0.5.3 Portable

Главный экран: после выбора проекта и Revit нажмите «Скачать с GitHub», «Собрать локально» или «Открыть готовый ZIP». Последняя кнопка импортирует внутренний установочный ZIP, а не внешний артефакт GitHub Actions. Проверяются состав, SHA256SUMS.txt, DLL и манифест; для импортированного ZIP доверие к происхождению подтверждает администратор. Установите пакет себе, выполните приёмку и нажмите «Опубликовать» в блоке «Для сотрудников». GitHub Release и тег не нужны. Копируется точный проверенный ZIP, не файлы из AppData и не локальные настройки администратора. Для локальной сборки проверьте, что исходный шаблон конфигурации и права подходят сотрудникам. Не публикуйте непроверенные пакеты.

В настройках задайте общую папку сотрудников или отдельную существующую папку для каждого Revit. Индивидуальный путь имеет приоритет; при недоступности ошибка, без скрытого fallback. Выбранный ZIP и <ZIP>.sha256 размещаются в <источник>/<продукт>/<версия>. ZIP становится видимым после контрольной суммы; новый год можно добавить к той же версии, существующий пакет не перезаписывается. При аварийном завершении проверьте .publish_YYYY.lock, staging и контрольные суммы, прежде чем вручную удалять оставшийся lock. Не изменяйте опубликованные ZIP. Installer 0.1.2 поддерживает этот формат и соответствующие отдельные источники. Четыре ZIP из одного запуска по-прежнему можно опубликовать через «Релизы», только если все годы используют общий корень; при раздельных источниках публикуйте каждый год отдельно. Тесты используют временные каталоги и синтетический пакет, не реальные плагины и не сетевой ресурс. Приёмка на рабочей Windows и сетевой папке обязательна.

WFAS Developer Center 0.5.2 Portable — кандидат

Главный экран «Плагины»: выберите проект в верхнем списке и год Revit. «Скачать с GitHub» получает пакет последней успешной сборки main (не обязательно опубликованный релиз). «Установить / обновить версию плагина» активна только после проверки пакета выбранного проекта и года. Для другой сборки используйте историю. «Собрать локально» копирует исходники в отдельную локальную папку, запускает dotnet build для двух проектов, формирует и проверяет ZIP. Для 2024–2026 нужен SDK 8.x, для 2027 SDK 10.x (существующий global.json сохраняется). Облачная сборка не требует локального SDK и использует только GitHub main. Локальные пакеты являются тестовыми и не публикуются автоматически. Для WFAS_Core доступны Git и облачная сборка, но установка плагина отключена.

Исходники / Git: «Скачать / обновить исходники» клонирует в пустую папку либо выполняет pull --ff-only чистой рабочей копии. «Отправить изменения в GitHub» показывает список изменений и запрашивает подтверждение, затем выполняет add -u, commit при необходимости и push; новые неотслеживаемые файлы автоматически не добавляются. Расширенные команды и журналы перенесены в отдельный раздел. Публикация для сотрудников остаётся на странице «Релизы».

Реальная локальная сборка всех трёх проектов, авторизация GitHub и установка в Revit требуют приёмки; CI тестирует сам Developer Center, не все плагины.

WFAS Developer Center 0.5.1 Portable
MinGit определяется только относительно EXE, старые GIT_EXE/MINGIT настройки игнорируются. В настройках — кнопка проверки встроенных инструментов. В журнале отдельно показываются исполняемый файл и рабочая папка. Дочерним процессам передаются GIT_EXE, MINGIT_DIR и WFAS_GIT_EXE; старые BAT могут переопределять их самостоятельно. Локальная сборка Утилит требует совместимых BAT и .NET SDK; облачная сборка выполняется отдельно через GitHub Actions.

WFAS Developer Center 0.5.0 Portable

Настройки → Общая папка релизов сотрудников: укажите существующий полный путь к All_Release (UNC или локальный). Путь общий для всех проектов. В GitHub Actions выберите успешную сборку main и передайте её в раздел Релизы, задайте X.Y.Z и нажмите «Опубликовать». Подтвердите приёмку всех четырёх пакетов в Revit. Программа проверяет ZIP и содержимое, копирует четыре пакета и SHA256.txt во временный каталог глубиной три уровня и переносит готовую папку в All_Release/<имя продукта>/<версия>. Установщик сотрудников видит только готовую папку (глубина до двух). Перезапись версии запрещена. Запись в All_Release должна быть доступна только ответственным за релизы. Публикация на сетевую папку не создаёт GitHub Release, не требует тега и не меняет репозиторий плагина. Черновики GitHub Releases остаются отдельной функцией. Прежний режим локального комплекта Утилит сохранён отдельно. Реальный сетевой ресурс и Revit требуют приёмки. CI проверяет перенос четырёх тестовых файлов, совпадение хешей, блокировку дубликата и неполного комплекта.

WFAS Developer Center 0.4.0 Portable — кандидат

Новая страница «Релизы»: выберите успешный запуск main, передайте его в черновик, задайте версию. Тег vX.Y.Z должен заранее существовать на точном коммите запуска. Только после ручной проверки всех четырёх пакетов в Revit подтвердите подготовку. Программа скачивает и проверяет четыре пакета, формирует SHA256.txt и создаёт черновик GitHub Release. Публикация остаётся ручной в браузере; рабочие плагины не меняются. При ошибке создания/загрузки черновика проверьте его комплектность в GitHub перед публикацией. Windows CI выполняет изолированный smoke test ZIP и замены файлов во временной папке. Это не испытание установки в Revit.

WFAS Developer Center 0.3.0 Portable — кандидат на испытания

GitHub Actions: выберите проект, обновите таблицу, выберите успешную сборку main, загрузите список артефактов и скачайте нужный пакет. Проверяются SHA256 ZIP и внутренних файлов, версия DLL, манифест и отчёт сборки. Пакеты: установка проверенного пакета только в профиль текущего пользователя, после подтверждения и закрытия Revit. Существующие github.ini и permissions.json Утилит сохраняются. Общесистемные установки и альтернативный манифест Утилит блокируются. Резервные копии находятся в %LOCALAPPDATA%\WFAS_Developer_Center\backups; восстановление через выбор snapshot.txt. Не запускайте Revit до окончания операции. После аварийного завершения или неудачного восстановления проверьте резервную копию и operation.lock вручную. Копии могут содержать локальные настройки доступа; не публикуйте их. Пакеты не являются цифровой подписью; используйте только доверенные сборки. Автоматическая публикация и приёмка в Revit не выполняются. Выбор скачанного пакета действует в текущем сеансе Developer Center. Инвентаризация показывает файлы в профиле пользователя, не фактически загруженную сборку.

WFAS Developer Center 0.2.1 Portable (Windows x64)
Распакуйте весь Portable ZIP в разрешенную локальную папку. Запустите EXE. runtime содержит MinGit и GitHub CLI; отдельная установка и системный PATH не нужны. В разделе GitHub Actions нажмите «Войти в GitHub», завершите авторизацию в браузере. Учётные данные сохраняет GitHub CLI в профиле пользователя; не переносите их между компьютерами. Запуск приложений и доступ к GitHub должны быть разрешены организацией. SDK для локальных сборок Revit не включены. Облачные сборки не требуют локального SDK. Не удаляйте runtime. Внутренние проверки пакетов и автоматическая установка пока не реализованы.

WFAS Developer Center 0.2.0 — предварительная версия

Запустите готовый WFAS_Developer_Center.exe из распакованного пакета. Для облачных операций установите GitHub CLI (gh.exe в PATH) и выполните в терминале gh auth login --hostname github.com. Developer Center не хранит токены. После изменения PATH перезапустите приложение.

Страница «GitHub Actions»: выберите репозиторий, проверьте авторизацию, получите последние запуски, скопируйте числовой ID из журнала, просмотрите задания или журнал ошибок. Запуск сборки main требует подтверждения. Для загрузки укажите точное имя артефакта, например PBCord-Revit2024, WFAS_Calculations-Revit2024, VKiPT-Utilities-Revit2024 или WFAS-Developer-Center. SHA256.txt проверяется для всех перечисленных файлов и ZIP; внутренние манифесты пакетов ещё не проверяются. Загрузки сохраняются в отдельные папки профиля. Не запускайте установку до проверки пакета. Инвентаризация показывает версии DLL только в пользовательской папке Revit, не подтверждает загрузку плагина.

Автоматическая установка, откат и публикация облачных пакетов ещё не реализованы. Существующие локальные функции сохранены. Визуальная и функциональная приёмка Windows требуется.

Историческая инструкция 0.1.0 (локальные операции):
WFAS Developer Center 0.1.0 — тестовая версия на основе VKiPT Developer Center 3.2 WPF

Установка: распаковать в отдельную папку, запустить BUILD_DEVELOPER_CENTER.bat.
Нужны Windows, .NET Framework 4.5+ с WPF и csc.exe, Git (или MinGit), SDK для сборки самих плагинов.
Запускать WFAS_Developer_Center.exe только после успешной сборки. Старое приложение не заменяется.

1. Выберите продукт в верхнем списке или на странице «Обзор».
2. В настройках укажите его локальный корень, Git.exe, папки сборки и публикации, ветку. Сохраните.
   Для WFAS_Tools читаются прежние настройки пути и Git, если они существуют; путь публикации задаётся заново.
3. Если исходников ещё нет, «Проект → Клонировать репозиторий» работает только с пустой папкой.
   Если исходники уже есть, не клонируйте поверх них. Настройте Git в существующем корне вручную,
   проверьте origin, .gitignore и индекс перед первым коммитом. Не добавляйте секреты, логи и модели.
4. «GitHub» — status/log, fetch, pull --ff-only на чистом дереве, commit/push отслеживаемых и заранее добавленных файлов, тег.
   Новые файлы добавляются вручную через CMD; учётные данные Git настраиваются отдельно, не в программе.
5. Сборка, проверка пакетов SHA256, установка и публикация сохранены только для WFAS_Tools.
   Установщик теперь ищется в корне выбранного репозитория. Если его нет, проверка остановится.
   Для остальных продуктов кнопки сборки/установки/публикации отключены до анализа исходников.
6. Публикация — только после ручной приёмки, явно задайте правильный путь публикации.

Настройки и журналы: %LocalAppData%\WFAS_Developer_Center. Профили продуктов независимы.
GitHub origin фиксирован для каждого проекта. Версии на обзоре читаются из локальных VERSION.txt, не из GitHub.
Светлая/тёмная тема и исходная иконка 3.2 сохранены. Это WPF, не WinUI 3.

Проверка: исходник адаптирован статически; компиляция Windows/WPF, визуальная проверка и реальные операции Git/сборки/установки не проводились.
При ошибке сборки пришлите BUILD_DEVELOPER_CENTER.log. До приёмки не публикуйте рабочие пакеты.


0.5.6 — WFAS_Tools Hot Update
================================
База: dev/developer-center-0.5.5-pbcord-hot (24cb7781), также сохранены исправления из dev/developer-center-0.5.5 (44ea209b) по изоляции интерфейсов. Первоначально установить WFAS_Tools 4.5.8+ при закрытом Revit. Выберите WFAS_Tools / год Revit, скачайте успешную сборку Alpha, затем «Горячее обновление Alpha для администратора». Переключатель автоматической отправки выключен по умолчанию и относится только к WFAS_Tools. Пакеты Stable и локальные ZIP не допускаются в этот сценарий. Скачивание и проверка не означают установки. Revit проверяет контракт, настройки, SHA-256 и активирует в Idling; статус виден на главном экране и обновляется каждые 3 секунды. При restart_required закрыть Revit и нажать «Полная установка Alpha для администратора». При нескольких процессах Revit запрос ожидает. Очередь независима от PBCord: полный ZIP и три строки pending.txt (GUID, hex SHA-256, версия), четыре строки status (состояние, версия, SHA-256, сообщение). Корень %LOCALAPPDATA%\\VKiPT_Utilities\\HotUpdate\\<год>. Атомарная публикация под publish.lock, другой незавершённый запрос не перезаписывается. Повтор того же запроса возвращает его ID. Старые запросы сохраняются для диагностики. Не изменяется публикация Stable для сотрудников. Установленная версия ядра и загрузчика отображаются отдельно после горячего обновления. PBCord сохраняет свой протокол. Smoke-тесты очереди работают в временной папке, не изменяют Revit. Полная проверка горячей активации требует работающего Revit. Не изменены остальные плагины и main.

0.6.0 — локальная приёмка: точный снимок GitHub, одна или все версии Revit, существующие тесты продуктов, проверка ZIP/SHA256, отдельный диагностический архив. См. docs/LOCAL_ACCEPTANCE.md в репозитории. Облачные задания не запускаются автоматически в этой ветке.

0.6.1: BUILD_DEVELOPER_CENTER.bat теперь после компиляции и тестов создаёт полный Portable ZIP с закреплёнными MinGit и GitHub CLI, проверяет SHA256 и запуск обоих инструментов. --compile-only оставляет только EXE, --no-download использует проверенные локальные архивы. Компактный обзор и Fluent ComboBox.

0.6.2: local Windows build and Portable packaging use native .NET/C# and direct dotnet/Python calls, not PowerShell. Use BUILD_DEVELOPER_CENTER.bat. Approved upstream ZIP archives are SHA256-checked; --no-download uses the local archive cache. See docs/LOCAL_ACCEPTANCE.md.

0.6.3: short local staging and output directories (%LOCALAPPDATA%\WFAS_DC), path-length checks before extraction and phase-specific packaging logs. Reuse verified upstream cache. Windows acceptance pending.

Public distribution candidate: project/year-specific local developer channel switch on Overview. Stable default. This marker changes discovery only, does not install, authorize or downgrade. The public update flow is not yet accepted. Existing package and queue contracts remain unchanged. Do not publish this branch.

Public distribution transition: Developer Center accepts either both legacy Tools package configurations or neither. Mixed layouts and obsolete manifest entries are rejected. Native packaging follows the source pair, and full config-free installation does not overwrite or remove existing local config files. Legacy backup/restore target lists remain intact. This is compatibility preparation; the Tools producer and loader migration remains a separate step. Windows compilation and tests pending.


Public distribution diagnostic candidate (Core source pin aa3251c21d9903c2a47b0a533954e40f0cdcb125):
WFAS_Developer_Center.exe --inspect-signed-package <WFAS_Tools|WFAS_Calculations|PBCord> <2024..2027> <Stable|Alpha> <tag> <approved-commit-SHA> "<local ZIP>" "<independently obtained RSA public key XML>"
The ZIP must have adjacent .manifest and .sig files. This explicit developer diagnostic verifies the canonical signature against the supplied key and SHA, then inspects a bounded private copy of the exact signed ZIP and both DLL identities, product/year, checksums and add-in manifests. It does NOT establish trust in the supplied key, GitHub provenance/immutability, release acceptance or installation authorization. No public installation, queueing, script execution or configuration changes occur. Existing private/local install workflows remain unchanged. No SDK required for the existing native build; actual Windows compilation and tests remain pending.

Independent Tools loader candidate: source policy pinned to Core 622dc397d6af42efab2a031076ee5c32b65fbc43. Config-free packages accept a loader at least 4.5.12 and no newer than the release, or the exact product version; legacy layouts still require equal DLL versions. Native builds read src/Loader/VERSION.txt when present and check a repeated build with a changed PluginVersion before producing ZIP. No public activation authorized by version equality. Windows tests pending.


WFAS Developer Center 0.6.6
PBCord hot-update provenance fix: local ZIP imports are full-install-only. The hot-update button and auto-queue require a successful, revalidated main workflow run, commit SHA and version. This prevents a candidate/dev-branch package from being labelled as main in the WFAS-SIMPLE-1 receipt. No product repository or product version was changed by this patch.

0.6.7: accepts combined and split BUILD_REPORT formats, binds product version/Revit year/commit to the actual Actions run, rejects acceptance-only baselines as official artifacts, and checks the exact candidate loader hash before queueing WFAS_Tools. No product runtime source or contract changed.
