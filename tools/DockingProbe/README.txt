# Temporary native docking probe — Revit 2024 only

Not a WFAS product or a release. No references to WFAS product DLLs, no Bootstrap, no hot loading, no global exception handlers, no native window manipulation, no model writes. WPF Page implements IDockablePaneProvider directly using Autodesk's documented pattern. New unique IDs isolate persisted custom pane layout. Logging records only probe events and native lookup state.

## Test (only on a saved, disposable local model)
1. Close Revit. Temporarily move the existing WFAS_Tools manifest outside Addins; leave its DLLs, data and settings intact. Other third-party add-ins should remain disabled as in the previous isolation test. Do not remove Autodesk-required components.
2. Copy the file WFAS_DockingProbe.addin and directory WFAS_DockingProbe into %APPDATA%\Autodesk\Revit\Addins\2024. The manifest uses a relative DLL path. Do not install on another Revit year.
3. Start Revit from its shortcut and open a saved sample model. Under Add-Ins, find WFAS Docking Probe and click Панель Probe.
4. Click the counter, move the pane from right to left, then bottom; click the counter at each location. Try floating and docking as a tab beside Project Browser if safe. Close/reopen. Use Статус Probe to capture registered/exists/documentOpen/shown after each move.
5. The probe does not suppress global WPF/native host exceptions; if Revit crashes, do not repeat the failing action in a working model. Save the outcome and the last lines of %LOCALAPPDATA%\WFAS\DockingProbe\probe.log. Keep journals private unless sanitized.
6. Close Revit, remove only the probe manifest and directory, restore the original manifests. Do not delete Update21 or task data.

Interpretation:
- Independent probe fails similarly: reproduction without WFAS architecture; investigate Revit build/profile/docking environment. Not yet proof of an Autodesk defect.
- Probe works: compare WFAS registration/lifetime, bootstrap loading and session-wide hooks; minimal probe alone does not identify the exact cause.
- Only a different dock position fails: record exact transition (left/right/bottom/tab/floating).
- Native Project Browser behavior still should be recorded, but never risk a working project.

CI verifies compilation and package contents only, not actual docking. No product releases.
