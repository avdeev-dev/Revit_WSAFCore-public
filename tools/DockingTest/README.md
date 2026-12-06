# WFAS Docking Test 0.1.0 — Revit 2024

Independent diagnostic add-in, not WFAS Core or Tools. Target net48 x64; references pinned to Revit API 2024.3.10. No toolkit, model changes, network, updater, timers, global exception handlers, ExternalEvent, or dependencies on WFAS products. A caches one Page; B creates a new Page when Revit requests it. Both use a standard Page with a label and click counter. Passive logging only. The test can crash Revit if native docking fails: save work and use a disposable empty local project.

## Install / remove
Close Revit. With IT permission, temporarily disable WFAS Tools and other third-party add-ins for this session (including manifests in per-user and machine locations or bundles; do not delete any data). Copy WFAS.DockingTest.dll and WFAS.DockingTest.addin next to each other into %APPDATA%\Autodesk\Revit\Addins\2024. If Revit cannot resolve the relative Assembly entry, edit only that entry to the full absolute path of this DLL. Check the SHA256SUMS.txt before editing the manifest. No SDK, scripts, installers or EXE required on the workstation. Open Revit and an empty local project. Add-Ins tab / WFAS Docking Test. To remove, close Revit, remove only these two files and restore the disabled manifests. Do not copy over WFAS Tools.

## Procedure
1. Click Test A, press its Click button once, move/dock it as in the original failure (right/left/bottom, float, or tab with Properties). If blank, click Status, then Test A once. Otherwise close with X and reopen once. Record the operation and result.
2. Repeat for Test B; if Revit crashes, restart with the same test add-in and test B separately.
3. Send %APPDATA%\WFAS_DockingTest\docking.log and, if a crash happened, the latest Revit journal (review for confidential information). Include the affected panel, dock position and whether a second screen was used. No need to upload any model.
4. Only after the isolated test, optionally repeat with WFAS Tools enabled to compare. A healthy bare test is not a proof of product docking.

The log records observed WPF page lifecycle, source changes, API state when requested, and loaded WFAS assembly names (not paths). It does not catch native WPF exceptions or automatically retry Show. No hidden suppression of failures. If both A and B fail, this supports a host/environment or shared Revit API problem; it does not by itself prove a defect in Autodesk code.

Expected acceptance: compile/package integrity in CI; actual docking and crash-free behavior must be checked in Revit 2024.3.1. This is not a product release.
