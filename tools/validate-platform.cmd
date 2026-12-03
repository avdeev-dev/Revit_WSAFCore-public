@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "MODE=%~1"
if not defined MODE set "MODE=pure"
if /i "%MODE%"=="pure" goto mode_ok
if /i "%MODE%"=="all" goto mode_ok
if "%MODE%"=="2024" goto mode_ok
if "%MODE%"=="2025" goto mode_ok
if "%MODE%"=="2026" goto mode_ok
if "%MODE%"=="2027" goto mode_ok
goto usage

:mode_ok
set "APIROOT=%ProgramFiles%\Autodesk"
set "APIDIR="
set "NUGET=false"
if not "%~1"=="" shift
:options
if "%~1"=="" goto options_done
if /i "%~1"=="-UseNuGetRevitApi" goto opt_nuget
if /i "%~1"=="-ApiRoot" goto opt_root
if /i "%~1"=="-RevitApiDir" goto opt_dir
goto usage
:opt_nuget
set "NUGET=true"
shift
goto options
:opt_root
if "%~2"=="" goto usage
set "APIROOT=%~2"
shift
shift
goto options
:opt_dir
if "%~2"=="" goto usage
set "APIDIR=%~2"
shift
shift
goto options

:options_done
if not defined APIDIR goto start
if /i "%MODE%"=="pure" goto usage
if /i "%MODE%"=="all" goto usage
if /i "%NUGET%"=="true" goto usage

:start
if not defined LOCALAPPDATA (
    echo LOCALAPPDATA is not defined.
    exit /b 1
)
set "ERRORLEVEL="
set "DOTNET_EXE=dotnet.exe"
if exist "%LOCALAPPDATA%\WFAS\dotnet\dotnet.exe" set "DOTNET_EXE=%LOCALAPPDATA%\WFAS\dotnet\dotnet.exe"
if defined WFAS_DOTNET_EXE set "DOTNET_EXE=%WFAS_DOTNET_EXE%"
if /i "%DOTNET_EXE%"=="dotnet.exe" goto sdk_selected
if not exist "%DOTNET_EXE%" (
    echo Configured dotnet.exe not found.
    exit /b 1
)
for %%D in ("%DOTNET_EXE%") do set "DOTNET_ROOT=%%~dpD"
set "PATH=%DOTNET_ROOT%;%PATH%"
:sdk_selected
set "OUT=%LOCALAPPDATA%\WFASPlatformValidation\cmd-%RANDOM%-%RANDOM%-%RANDOM%"
if exist "%OUT%" (
    echo Validation directory collision. Run again.
    exit /b 1
)
mkdir "%OUT%"
if errorlevel 1 exit /b 1
set "LOG=%OUT%\validation.log"
pushd "%~dp0.."
if errorlevel 1 exit /b 1
echo Validation output: "%OUT%"
> "%LOG%" echo WFAS Platform validation - %MODE% - %DATE% %TIME%
call :run --info
if errorlevel 1 goto sdk_failed
call :run --version
if errorlevel 1 goto sdk_failed
call :run msbuild tools\PlatformEvidence.proj -t:SourceEvidence "-p:EvidenceDir=%OUT%"
if errorlevel 1 goto failed

for %%T in (GeometrySmoke RuntimeSmoke PolicySmoke SourceImportSmoke) do (
    call :run run --project platform\tests\%%T\%%T.csproj -c Release
    if errorlevel 1 goto failed
)
for %%M in (WFAS.Settings WFAS.Mvvm WFAS.Diagnostics) do (
    call :run build platform\src\%%M\%%M.csproj -c Release
    if errorlevel 1 goto failed
)
> "%OUT%\PURE_PASS.txt" echo Pure smoke tests and builds passed; no real Revit API execution.
if /i "%MODE%"=="pure" goto passed
if /i "%MODE%"=="all" goto all_years
call :year "%MODE%"
if errorlevel 1 goto failed
goto passed

:all_years
for %%Y in (2024 2025 2026 2027) do (
    call :year %%Y
    if errorlevel 1 goto failed
)

:passed
> "%OUT%\VALIDATION_PASS.txt" echo Requested automated checks passed: %MODE%. Manual Revit acceptance remains required.
echo PASS: "%OUT%"
popd
exit /b 0

:sdk_failed
echo A usable .NET SDK was not found. Runtime alone is insufficient.
echo Extract the approved Windows x64 SDK ZIP to "%LOCALAPPDATA%\WFAS\dotnet".
echo Or set WFAS_DOTNET_EXE to the full path of a working SDK dotnet.exe.
>> "%LOG%" echo SDK preflight failed. No tests were executed.
goto failed

:failed
> "%OUT%\VALIDATION_FAIL.txt" echo Validation failed. See validation.log.
echo FAILED: "%LOG%"
popd
exit /b 1

:year
set "YEAR=%~1"
set "FRAMEWORK=net8.0-windows"
if "%YEAR%"=="2024" set "FRAMEWORK=net48"
if "%YEAR%"=="2027" set "FRAMEWORK=net10.0-windows"
if /i "%NUGET%"=="true" goto year_nuget
set "API=%APIROOT%\Revit %YEAR%"
if defined APIDIR set "API=%APIDIR%"
for %%P in ("%API%") do set "API=%%~fP"
set "MAJOR=%YEAR:~2%"
call :run msbuild tools\PlatformEvidence.proj -t:ApiEvidence "-p:EvidenceDir=%OUT%" "-p:RevitApiDir=%API%" "-p:ExpectedApiMajor=%MAJOR%"
if errorlevel 1 exit /b 1
call :run build platform\src\WFAS.UI\WFAS.UI.csproj -c Release "-p:TargetFrameworks=%FRAMEWORK%"
if errorlevel 1 exit /b 1
call :run build platform\src\WFAS.Revit\WFAS.Revit.csproj -c Release "-p:RevitVersion=%YEAR%" "-p:UseNuGetRevitApi=false" "-p:RevitApiDir=%API%"
if errorlevel 1 exit /b 1
call :run build platform\tests\SourceImportWindows\SourceImportWindows.csproj -c Release "-p:RevitVersion=%YEAR%" "-p:UseNuGetRevitApi=false" "-p:RevitApiDir=%API%"
if errorlevel 1 exit /b 1
goto year_pass

:year_nuget
call :run build platform\src\WFAS.UI\WFAS.UI.csproj -c Release "-p:TargetFrameworks=%FRAMEWORK%"
if errorlevel 1 exit /b 1
call :run build platform\src\WFAS.Revit\WFAS.Revit.csproj -c Release "-p:RevitVersion=%YEAR%" "-p:UseNuGetRevitApi=true"
if errorlevel 1 exit /b 1
call :run build platform\tests\SourceImportWindows\SourceImportWindows.csproj -c Release "-p:RevitVersion=%YEAR%" "-p:UseNuGetRevitApi=true"
if errorlevel 1 exit /b 1

:year_pass
> "%OUT%\REVIT_%YEAR%_COMPILE_PASS.txt" echo Revit %YEAR% compile-only checks passed; no real Revit execution.
exit /b 0

:run
echo [dotnet] %*
>> "%LOG%" echo [dotnet] %*
"%DOTNET_EXE%" %* >> "%LOG%" 2>&1
set "RC=%ERRORLEVEL%"
>> "%LOG%" echo Exit code: %RC%
if not "%RC%"=="0" exit /b 1
exit /b 0

:usage
echo Usage: validate-platform.cmd [pure^|2024^|2025^|2026^|2027^|all] [-ApiRoot "path"] [-RevitApiDir "path"] [-UseNuGetRevitApi]
echo RevitApiDir is allowed only for a single year with local API references.
exit /b 2
