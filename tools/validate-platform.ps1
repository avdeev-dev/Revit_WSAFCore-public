[CmdletBinding()]
param(
    [ValidateSet('pure','2024','2025','2026','2027','all')]
    [string]$RevitVersion = 'pure',
    [string]$ApiRoot = (Join-Path $env:ProgramFiles 'Autodesk'),
    [string]$RevitApiDir,
    [switch]$UseNuGetRevitApi
)
$ErrorActionPreference = 'Stop'
if ($RevitApiDir -and ($RevitVersion -in @('pure','all') -or $UseNuGetRevitApi)) {
    throw 'RevitApiDir requires exactly one Revit year and local references.'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runId = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$output = Join-Path (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'WFASPlatformValidation') $runId
New-Item -ItemType Directory -Path $output -Force | Out-Null
Write-Host "Validation output: $output"
Start-Transcript -Path (Join-Path $output 'validation.log') | Out-Null
Push-Location -LiteralPath $root
try {
    $dotnet = (Get-Command dotnet.exe -CommandType Application -ErrorAction Stop).Source
    function Invoke-Dotnet([string[]]$Arguments) {
        Write-Host ('dotnet ' + ($Arguments -join ' '))
        & $dotnet @Arguments
        if ($LASTEXITCODE -ne 0) { throw "dotnet exited with code $LASTEXITCODE" }
    }
    Invoke-Dotnet -Arguments @('--info')
    # The source fingerprint is for traceability, not a release signature.
    $sourceFiles = @(Get-ChildItem (Join-Path $root 'platform') -File -Recurse |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
        Sort-Object FullName)
    $sourceFiles | ForEach-Object {
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        "$hash  $($_.FullName.Substring($root.Length + 1))"
    } | Set-Content -LiteralPath (Join-Path $output 'SOURCE_SHA256.txt') -Encoding UTF8
    $smokeTests = @('GeometrySmoke','RuntimeSmoke','PolicySmoke','SourceImportSmoke')
    foreach ($test in $smokeTests) {
        Invoke-Dotnet -Arguments @('run','--project',"platform/tests/$test/$test.csproj",'-c','Release')
    }
    foreach ($module in @('WFAS.Settings','WFAS.Mvvm','WFAS.Diagnostics')) {
        Invoke-Dotnet -Arguments @('build',"platform/src/$module/$module.csproj",'-c','Release')
    }
    Set-Content -LiteralPath (Join-Path $output 'PURE_PASS.txt') -Value 'Pure smoke tests and builds passed; no real Revit API execution.'
    $years = @()
    if ($RevitVersion -eq 'all') { $years = @('2024','2025','2026','2027') }
    elseif ($RevitVersion -ne 'pure') { $years = @($RevitVersion) }
    foreach ($year in $years) {
        $framework = switch ($year) {
            '2024' { 'net48' }
            '2027' { 'net10.0-windows' }
            default { 'net8.0-windows' }
        }
        $apiArgs = @("-p:RevitVersion=$year")
        if ($UseNuGetRevitApi) {
            $apiArgs += '-p:UseNuGetRevitApi=true'
        } else {
            $api = if ($RevitApiDir) { $RevitApiDir } else { Join-Path $ApiRoot "Revit $year" }
            $api = (Resolve-Path -LiteralPath $api).Path
            foreach ($dll in @('RevitAPI.dll','RevitAPIUI.dll')) {
                $dllPath = Join-Path $api $dll
                if (-not (Test-Path -LiteralPath $dllPath -PathType Leaf)) { throw "Missing $dllPath" }
                $assembly = [Reflection.AssemblyName]::GetAssemblyName($dllPath)
                Write-Host "$year $dll assembly version: $($assembly.Version)"
                if ($assembly.Version.Major -ne ([int]$year - 2000)) { throw "API major version does not match Revit $year : $dllPath" }
                Get-FileHash -LiteralPath $dllPath -Algorithm SHA256 | Out-Host
            }
            $apiArgs += @('-p:UseNuGetRevitApi=false',"-p:RevitApiDir=$api")
        }
        Invoke-Dotnet -Arguments @('build','platform/src/WFAS.UI/WFAS.UI.csproj','-c','Release',"-p:TargetFrameworks=$framework")
        Invoke-Dotnet -Arguments (@('build','platform/src/WFAS.Revit/WFAS.Revit.csproj','-c','Release') + $apiArgs)
        Invoke-Dotnet -Arguments (@('build','platform/tests/SourceImportWindows/SourceImportWindows.csproj','-c','Release') + $apiArgs)
        Set-Content -LiteralPath (Join-Path $output "REVIT_${year}_COMPILE_PASS.txt") -Value "Revit $year compile-only checks passed; no real Revit execution."
    }
    Set-Content -LiteralPath (Join-Path $output 'VALIDATION_PASS.txt') -Value "Requested automated checks passed: $RevitVersion. Manual Revit acceptance remains required."
    Write-Host "PASS: $output"
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $output 'VALIDATION_FAIL.txt')
    throw
} finally {
    Pop-Location
    Stop-Transcript | Out-Null
}
