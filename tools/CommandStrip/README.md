# WFAS Command Strip 0.2.1 — Density prototype — Revit 2024

Independent update from 0.2.0 (805d9cdd0d7bb1e3fd382b7ce69c0a169890f624).
All data remains demonstration data. No changes to products, Revit layout, model or DockablePane. Read-only inspection remains available. Overlay still covers a narrow part of the drawing area.

## Display density
Use the named density button at the right of the top row to cycle Standard (60 DIP, two rows, 26 DIP buttons, 12 DIP font), Compact (44 DIP, two rows, 20 DIP buttons, 11 DIP font), Minimal (26 DIP, one row, 22 DIP buttons, 11 DIP font). Compact is the default. Minimal retains task counters and a Visibility menu containing all groups, presets and reset, with individual task deadlines accessible in the task lists. Group selection pins the flyout, and Back returns to all groups. Popup controls retain their original sizes. Density is saved in %APPDATA%\WFAS_CommandStrip\density.txt. Position settings unchanged. Actual device pixels depend on Windows DPI (125%: 75/55/33 rounded up). The previous collapse button is replaced by the density control.

## Test
Close Revit and replace WFAS.CommandStrip.dll and WFAS.CommandStrip.addin under %APPDATA%\Autodesk\Revit\Addins\2024. Same manifest identity. Test with a disposable project. Open the strip, cycle all three modes, inspect both rows for clipping and verify hover/click, deadlines and visibility groups including Minimal. Move top/bottom, close and reopen and verify persistence. Test resizing, switching views/documents and 100/125/150/200% DPI where available. Logs: command-strip-0.2.1.log and optional ui-layout-0.2.1.log in the prototype settings folder.

## Layout research
Four user-supplied 0.2.0 snapshots show Revit 2024 build 24.3.10.22 at 120 DPI, LayoutDocumentPaneControl with internal Grid Auto/star rows and a ModPlus MultiRowDocumentPaneTabPanel; native MFC view hosts and control bar remain present. This supports investigating document-pane layout, but not proof that modifying rows is safe. No native UI changes in this candidate. No user logs committed. Compile/package checks are not live UI tests.
