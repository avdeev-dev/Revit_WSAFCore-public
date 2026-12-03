$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
  $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
  if (!(Test-Path (Join-Path $fx 'csc.exe'))) { throw 'Windows .NET Framework 4.8 compiler required' }
  & ./New-Icon.ps1
  # Native csc.exe needs absolute Windows paths for shared sources.
  $sharedDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'DeveloperCenter'
  $workerSource = Join-Path $sharedDir 'MetadataWorkerPackage.cs'
  $loaderPolicySource = Join-Path $sharedDir 'ToolsLoaderVersionPolicy.cs'
  foreach ($source in @($workerSource,$loaderPolicySource)) {
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Shared source missing: $source" }
  }
  $compilerArgs = @('/nologo','/target:winexe','/platform:anycpu','/codepage:65001','/win32icon:PluginInstaller.ico','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Core.dll','/reference:System.IO.Compression.dll','/reference:System.IO.Compression.FileSystem.dll',"/reference:$fx\WPF\PresentationFramework.dll","/reference:$fx\WPF\PresentationCore.dll","/reference:$fx\WPF\WindowsBase.dll",'/reference:System.Xaml.dll','/out:WFAS_Plugin_Installer.exe','PluginInstaller.cs',$workerSource,$loaderPolicySource)
  & (Join-Path $fx 'csc.exe') @compilerArgs 2>&1 | Tee-Object BUILD_REPORT.txt
  if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
  $test = Start-Process -FilePath (Join-Path $PWD 'WFAS_Plugin_Installer.exe') -ArgumentList '--self-test' -Wait -PassThru
  if ($test.ExitCode -ne 0) { throw 'Installer self-test failed; see BUILD_REPORT.txt' }
  Add-Content BUILD_REPORT.txt 'PASS: isolated synthetic package, backup/restore, SHA256 rejection, missing Worker rejection and pending queue rejection; actual Revit and real candidate packages not tested.'
  $out=Join-Path $PWD 'output'
  New-Item -ItemType Directory -Force $out | Out-Null
  $zip=Join-Path $out 'WFAS_Plugin_Installer_0.2.0_candidate.zip'
  Compress-Archive -Path WFAS_Plugin_Installer.exe,README.txt,VERSION.txt -DestinationPath $zip -Force
  $hash=(Get-FileHash $zip -Algorithm SHA256).Hash
  Set-Content -Encoding ascii (Join-Path $out 'SHA256.txt') "$hash  $(Split-Path $zip -Leaf)"
  Copy-Item BUILD_REPORT.txt $out -Force
} finally { Pop-Location }
