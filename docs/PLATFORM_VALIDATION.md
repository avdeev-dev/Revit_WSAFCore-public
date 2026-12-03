# Local WFAS Platform validation

Status: validation tooling prepared; no successful run claimed. Core is a source platform, not a standalone Revit installer. Do not install its test assemblies into Revit.

Use a separate Windows checkout or extracted source archive of the exact sync commit. Git, GitHub CLI and a running Revit are not required. Use .NET SDK 8 for pure checks, .NET SDK 10 for 2027, and .NET Framework 4.8 targeting pack (or restore access to reference assemblies) for 2024. The .NET 8 runtime is required to run the pure tests. Package restore may need network or populated NuGet cache. The primary validate-platform.cmd entry point runs native CMD and dotnet.exe/MSBuild directly; PowerShell, Python, administrator access and execution-policy changes are not required. The former PowerShell script remains optional for environments where it is available.

From repository root:

    tools\validate-platform.cmd pure
    tools\validate-platform.cmd 2024
    tools\validate-platform.cmd all

The default is pure. By default, Windows matrix builds use local matching RevitAPI.dll and RevitAPIUI.dll from Program Files\\Autodesk\\Revit <year>. For a nonstandard install:

    tools\validate-platform.cmd 2024 -RevitApiDir "D:\Autodesk\Revit 2024"

For all years under a custom root use -ApiRoot "D:\Autodesk". If local API references are unavailable, explicitly select -UseNuGetRevitApi (restores the same floating API package patterns as existing CI; not an offline build or a pinned release). Do not run builds concurrently against one checkout. The CMD runner uses tools/PlatformEvidence.proj for SHA256 evidence and local API assembly major-version checks. The local API references are not copied or modified.

Each CMD invocation writes a new cmd-<random> folder. Logs and source fingerprints go to %LOCALAPPDATA%\\WFASPlatformValidation\\<run>. PURE_PASS.txt indicates the four smoke suites and three pure module builds passed. REVIT_<year>_COMPILE_PASS.txt means WPF, Revit adapter and source import compile checks passed for that year. VALIDATION_PASS.txt means only the requested automated checks passed. VALIDATION_FAIL.txt and validation.log describe failure. A pure pass does not imply any Revit compile pass. Preserve validation.log, SOURCE_SHA256.txt and any API_<major>_SHA256.txt files for review; do not commit generated logs or binaries.

The full matrix is required for platform acceptance. Separately test real Revit document and view switches, modal window closure, event unsubscription, cancellation/rollback, DPI and co-installed products. Neither compile-only checks nor stub tests prove actual Revit behavior. Developer Center compatibility and adoption of the new source snapshot require separate acceptance. No install, publication, version bump or auto-update is performed by this tool.

Hosted CI: current sync branch does not trigger a hosted matrix on push. Manual hosted run is optional only with explicit compute authorization and when GitHub supports dispatch from the selected ref. The prior failure has no compiler logs; exact cause remains unverified.

## SDK discovery and fail-closed validation
The Windows logs received on 2026-12-02 showed runtime 8.0.34 and no SDK, with signed exit code -2147450735. Earlier CMD runs could continue because IF ERRORLEVEL 1 does not match negative codes. Disregard their PASS markers. No successful tests were established. The new runner normalizes every nonzero dotnet exit to 1, logs the original exit code and requires dotnet --version to succeed before running tests.

Use a company-approved x64 SDK ZIP from https://dotnet.microsoft.com/en-us/download/dotnet/8.0 (SDK, Windows Binaries, x64; .NET 8 is now out of support, retained for the existing compatibility checks only). Extract directly into %LOCALAPPDATA%\\WFAS\\dotnet, with dotnet.exe and sdk/ in that directory. The script recognizes this portable host without changing system PATH or requiring administrator privileges. Alternatively set WFAS_DOTNET_EXE to the full executable path for an existing SDK. For full matrix validation also provide a compatible .NET 10 SDK/runtime as documented above. Local portable SDK usage must comply with organizational policy. No automatic download is performed. Windows execution of the repaired runner still requires verification.
