# WFAS Command Strip 0.1.0 — Revit 2024

Independent UI prototype, not a product update. All tasks, dates, links, categories and visibility states are demonstration data. No model changes, network access, transactions, product libraries, DockablePane, EXE, ModPlus dependency, or hot-update integration. Own assembly/add-in identity, net48 x64. No global exception handler. Revit API used only in commands/Idling to read document presence, owner and DrawingAreaExtents. Win32 SetWindowPos is applied only to the prototype's own window. The strip overlays approximately 70 DIPs of the drawing area (38 in compact mode), not a reserved part of native Revit layout. Project Browser and Properties are intended to remain visible. Exact placement and DPI must be checked on the actual host.

## Installation
Close Revit. Copy WFAS.CommandStrip.dll and WFAS.CommandStrip.addin into %APPDATA%\Autodesk\Revit\Addins\2024. If the relative Assembly path does not resolve, replace it in this manifest with the absolute DLL path. Follow corporate approval rules. The previous WFAS Docking Test can remain installed but does not need to be open. Do not remove any product files. Start Revit, open a blank local project, Add-Ins → WFAS Command Strip → Командная строка. Press the same ribbon button or × to close. Remove only the two prototype files when Revit is closed to uninstall.

## Test
1. Inspect both horizontal rows at the bottom of the drawing area. Scroll the row horizontally with the mouse wheel if there are more chips than available space.
2. Hover tasks / group buttons: open after 180ms; moving onto the menu keeps it open; leaving closes after 350ms. Click a group to keep it open; click again or × / Esc to close. Selecting another group by click switches it.
3. Task dates are relative to the date of window creation. Complete a demo task, see counters change, restore sample tasks in flyout.
4. Toggle items in Visibility, search long lists, all/none and presets. Reopen menu: state is kept in memory until closing the strip. Nothing changes in Revit.
5. ⇅ switches top/bottom (saved in position.txt); − / + hides/restores visibility row. Resize and minimize/restore Revit, switch active view/document, close all documents and reopen, switch other applications. Check that project browser remains visible and the strip does not steal focus or overlap it. Check dropdown positioning and keyboard focus.
6. Close and reopen several times. Log: %APPDATA%\WFAS_CommandStrip\command-strip.log.

## Design references
ModPlus Documentation main commit 7f632923f2cd35443b7abef806f840dd7535edd8, ButtonWithOptionsControl, ComboBoxFilterAssist, margins and user settings (ideas only, no copied implementation). Autodesk Revit 2024 Application Functions: DrawingAreaExtents and MainWindowHandle. WFAS Docking Test 0.2.0 F validated ordinary owned WPF window open/close only. This prototype adds new WPF popups and positioning: requires live acceptance. CI only compiles and verifies package identity/contents; not a Revit runtime test. No native UI injection or subclassing.
