# WFAS ToolsRegistry

## Общий контракт
WFAS.ToolsRegistry — host-independent контракт описания функций. Каждый продукт владеет своим каталогом команд; общей runtime-зависимости нет.

## Статусы и режимы
- ToolKind.Stable — проверенный инструмент.
- ToolKind.Experimental — экспериментальный инструмент.
- ToolKind.Service — служебный элемент.
- ToolKind.Retired — выведенная из эксплуатации функция.
- ToolMode.Work — обычный рабочий режим.
- ToolMode.Test — явный режим экспериментальных функций.

## Поведение
- Stable: видим в Work, скрыт в Test; исполняем в обоих режимах.
- Experimental: видим только в Test; исполняем только в Test и после host lifecycle gate.
- Service: видим и доступен в обоих режимах, чтобы пользователь мог управлять состоянием приложения.
- Retired и неизвестный ID: скрыты и недоступны.
- User-hidden элементы остаются скрытыми, кроме Service controls.
- Registry не является системой прав и не заменяет проверку разрешений/контекста Revit.

## Интеграция
- ID команд стабильны и не зависят от подписи UI.
- Каталог создаётся отдельно в каждом продукте.
- Общий ToolRegistry.cs копируется из Core в продукт и компилируется в его собственную сборку; не ссылаться на общую runtime DLL.
- Продуктовые каталоги должны иметь тесты на дубли, неизвестные ID, режим Work/Test, Service visibility и Retired denial.


## Текущий статус кандидатной интеграции — 2026-12-10
- WFAS_Tools: ToolRegistry интегрирован в Loader; CI 5/5 после интеграции.
- WFAS_Calculations: ToolRegistry интегрирован; старый Alpha-only Developer/VersionCommand UI удалён из рабочей ленты; CI продукта прошёл.
- PBCord: ToolRegistry интегрирован в Loader; PB_Back/PB_Info/PB_Clear имеют Retired статус; CI продукта прошёл.
- Все три продукта вендорят одинаковый ToolRegistry.cs из публичного Core commit 02899749f7cd64ff1001cb58c87e5771c265a739. Каталоги и права остаются продуктово-специфичными.
- Это подтверждает candidate/CI status, но не практическую приёмку в Revit.
