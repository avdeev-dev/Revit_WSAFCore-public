@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0" || goto fail
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto fail
if not exist DeveloperCenter.cs goto fail
if not exist NativeBuild.cs goto fail
if not exist DeveloperCenter.manifest goto fail
if not exist DeveloperCenter.ico goto fail
where dotnet >nul 2>nul
if errorlevel 1 goto fail
dotnet publish ..\MetadataApproval\MetadataApproval.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o runtime\MetadataApproval
if errorlevel 1 goto fail
if not exist runtime\MetadataApproval\MetadataApproval.exe goto fail
for %%I in ("%CSC%") do set "FX=%%~dpI"
if exist WFAS_Developer_Center.candidate.exe del /q WFAS_Developer_Center.candidate.exe
if exist WFAS_Developer_Center.candidate.exe goto fail
"%CSC%" /nologo /target:winexe /platform:anycpu /codepage:65001 /win32manifest:DeveloperCenter.manifest /win32icon:DeveloperCenter.ico /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:"%FX%WPF\PresentationFramework.dll" /reference:"%FX%WPF\PresentationCore.dll" /reference:"%FX%WPF\WindowsBase.dll" /reference:System.Xaml.dll /out:WFAS_Developer_Center.candidate.exe DeveloperCenter.cs NativeBuild.cs PublicPackageDiagnostics.cs ReleaseChannel.cs SignedReleaseManifest.cs ToolsLoaderVersionPolicy.cs PublicSignedReceiver.cs > BUILD_DEVELOPER_CENTER.log 2>&1
set "RC=%ERRORLEVEL%"
type BUILD_DEVELOPER_CENTER.log
if not "%RC%"=="0" goto fail
if not exist WFAS_Developer_Center.candidate.exe goto fail
start "" /wait "%CD%\WFAS_Developer_Center.candidate.exe" --self-test
if errorlevel 1 (
  echo FAIL: package and local verification self-test >> BUILD_DEVELOPER_CENTER.log
  goto fail
)
echo PASS: package and local verification self-test >> BUILD_DEVELOPER_CENTER.log
start "" /wait "%CD%\WFAS_Developer_Center.candidate.exe" --ui-test
if errorlevel 1 (
  echo FAIL: isolated UI smoke test >> BUILD_DEVELOPER_CENTER.log
  goto fail
)
echo PASS: isolated UI smoke test >> BUILD_DEVELOPER_CENTER.log
move /y WFAS_Developer_Center.candidate.exe WFAS_Developer_Center.exe >nul
if errorlevel 1 goto fail
echo Build and smoke tests succeeded: WFAS_Developer_Center.exe
if /i "%~1"=="--compile-only" goto success
if /i "%~1"=="--no-download" (
  start "" /wait "%CD%\WFAS_Developer_Center.exe" --package-portable --no-download
) else (
  start "" /wait "%CD%\WFAS_Developer_Center.exe" --package-portable
)
set "RC=%ERRORLEVEL%"
if exist PACKAGE_PORTABLE.log type PACKAGE_PORTABLE.log
if not "%RC%"=="0" goto fail
:success
popd
pause
exit /b 0
:fail
echo ERROR: build or smoke test failed. Check BUILD_DEVELOPER_CENTER.log and PACKAGE_PORTABLE.log.
pause
exit /b 1
