# WFAS Distribution — EXE-Free Client

Status: accepted architectural direction, implementation and live acceptance pending. 2026-12-04.

## Scope and corporate policy

The workplace client must not require WFAS executable applications, installers, shell scripts, Git, GH CLI, SDK, or a separate updater process. Revit add-in DLLs are allowed by the user-reported corporate policy. Obtain IT confirmation of direct GitHub access and dynamic updates of approved DLLs, including any signing or allowlisting requirements. Do not bypass application control or download restrictions; use an IT-approved internal mirror if necessary. Developer Center and its external metadata helper remain optional home/admin tools, never dependencies of the client.

## First installation without scripts

The approved initial-install direction is manual CMD input from a plain-text `CMD-INSTALL-RU.txt` guide. Employee packages must not contain `.bat`, `.cmd`, PowerShell scripts, or standalone executables. The guide uses individual native CMD commands (`set`, `if`, `mkdir`, `copy`, `move`, `rmdir`) entered one line at a time; it is documentation, not an executable installer. Revit must be closed. The employee copies only the product's allowlisted Bootstrap DLL, seed archive, release descriptor and `.addin` manifest from an IT-controlled read-only network share into a same-volume staging folder under the user Addins directory. The Bootstrap folder is moved first and the `.addin` manifest last. Existing product installs, legacy stores, global installs, or stale staging folders cause a stop; no files are removed or overwritten. Full procedure and server layout: [CMD Initial Install](CMD_INITIAL_INSTALL.md).

The optional `certutil.exe` check uses a Windows-supplied utility, not a WFAS-distributed executable. Use it only if corporate policy permits; otherwise the administrator verifies package hashes on the controlled server. Do not bypass application control.

## Release and channels

GitHub Actions builds and tests four Revit targets. GitHub Releases (not expiring Actions artifacts) are the intended client distribution surface. Only explicit owner-approved versions may be published to the employee Stable channel. Alpha is an explicit administrator/test preference; existing product-specific main/Alpha/Stable contracts are preserved until reviewed migration. No token or write credential on employee computers. Public release reads over HTTPS use fixed repository/asset identities; no arbitrary URLs or downloaded executable launch. Distinguish prerelease and stable explicitly. Preserve product independence and separate release versions.

Each client ZIP contains allowlisted DLLs (including pinned necessary dependencies, where approved), addin manifest and nonexecutable data/checksum files only. Reject EXE, scripts, MSI, nested packages and unexpected file types or paths. CI tests inner and outer SHA256, identity, target Revit, loader and core versions, exact bytes, direct references and ABI/contract. SHA256 alone is integrity, not publisher identity; enforce IT-required authenticity controls. Do not release candidate builds to employees.

## Hot update

The employee client uses a versioned, in-process, product-pinned update component for WFAS_Tools, PBCord and WFAS_Calculations. Tools/PBCord use their product-specific Update 3 Bootstrap/Loader integrations; Calculations uses its independent Bootstrap 2.1.0 and Loader contract revision 2. Keep downloads and hashing off the Revit API thread; activation only at safe idle with no conflicting transaction or open product operation. Retain single-writer/session protection, bounded downloads, previous accepted bytes, acknowledgements and safe rollback/recovery. Check actual active Core and exact Loader/Bootstrap/dependency bytes, not only installed disk Core or version number. Inspect candidate metadata without executing it. Reuse the reviewed PE compatibility policy; test the isolated .NET Framework 4.8 dependency closure for Revit 2024 and .NET 8/10 for 2025–2027. CI prevalidation does not replace local session compatibility checks. Fail closed on missing provenance, wrong year, changed Loader/Bootstrap/dependencies/contract, denied policy or incompatible metadata. No Revit restart for approved compatible Core-only updates. First Bootstrap/Loader migration requires closed Revit. Legacy direct-Loader queues remain disabled in the versioned route and are not a fallback for failed compatibility.

## Full update

The in-Revit UI can detect a full update, download and verify the approved ZIP, and tell the user to close Revit. First installation or replacement of loader/locked DLLs uses manual file copy with Revit closed, or existing IT-approved deployment infrastructure. No helper EXE, BAT, PowerShell, scheduled task or attempt to overwrite a loaded loader. After restart, show effective version and verify installation. Retain a local last-known-good package for recovery. Do not imply that a running Revit process can complete replacement of its own loaded loader after exit.

## Acceptance sequence

1. Define versioned release asset manifest and channel/approval rules, test EXE-free package allowlist and downloads.
2. Implement shared source-level update component; test .NET Framework 4.8/.NET 8/.NET 10, dependency isolation, failure paths, network unavailability, rollback and restart.
3. Integrate independently in WFAS_Tools, PBCord and WFAS_Calculations with product-pinned Bootstrap/Loader contracts. Tools/PBCord use their Update 3 line; Calculations uses Update 2.1 Bootstrap 2.1.0 and contract revision 2. Each product keeps its own store, identity and release cadence. Compatible Core-only updates may hot-activate only after exact-byte/metadata checks and a safe Revit idle gate; otherwise defer to next start. Bootstrap/Loader/contract migration requires closed Revit. Calculations no longer remains full-install-only.
4. Verify no external process launch and no employee Git/SDK/credential dependency. Test CI all four Revit targets and actual corporate-policy Windows/Revit. Test full install/update/rollback with Revit closed.
5. Promote to Stable only after manual acceptance and explicit owner approval. Existing candidate builds and the home/admin Developer Center remain independent. No working product code or release was changed by this document.

## WFAS Update 2.0 — новая ветка

[План и контракт](UPDATE_2.md) уточняет EXE-Free Client: пользователь подтвердил допустимость автоматического обновления DLL. Постоянный Bootstrap выбирает заранее проверенный версионный каталог при следующем запуске, без ручного копирования при штатном полном обновлении. Хранение: активная и предыдущая принятая версии, одно ожидающее обновление; мягкий лимит 50 MiB на продукт и год Revit. Первая миграция Bootstrap остаётся отдельной. На ветке `dev/update-2.0` начата реализация общего policy-модуля; действующие продуктовые ветки и релизы не изменены.
