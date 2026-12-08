# Update 3.0 — Revit Bootstrap integration decision

Status: Core lifecycle bridge is implemented and CI-verified. WFAS_Tools has a separate Update3 Bootstrap and first-install pilot package, built for Revit 2024–2027 and CI-verified. PBCord and Calculations still need product-specific ports. No employee-facing root .addin manifest has been switched; real Revit acceptance remains open.

## Source audit (2026-12-08)

Pinned source revisions inspected:

- WFAS_Tools 4.7.9: current integration HEAD `46e34c6d7e90ebfb12dcfd94e73da57bdd0558af`; source merged through PR #1 at `48b6b767cf5d343770ad97da330b656b8bf7fa97`; source CI 48027017430 and integration CI 48118463440 both passed; Update3 first-install pilot CI 48122929987 passed 5/5.
- PBCord 0.7.24: `avdeev-dev/Revit_PBCord-public`, `dev/unified-development-2.0`, `648bbbd4c29701a70bf0a72f38a745edb90cf897`; CI 48074045762, 4/4 jobs.
- WFAS_Calculations 0.6.8: `avdeev-dev/Revit_WSAFCalculations-public`, `dev/unified-development-2.0`, `b414cf23517ab2571a1897da8f67924566e56272`.

For each inspected product, the root/primary .addin manifest points directly to its Loader assembly and class. A secondary manifest under `tools/update2/` points to BootstrapApp. The normal `tools/ci-build.ps1` path copies the root manifest and builds/packages the product Core and Loader; it does not package the Bootstrap assembly. WFAS_Tools 4.7.9 also has a separate WIP Revit 2024 full-install BAT path under `tools/update2/panehost/`. That special path does include an alternate Bootstrap manifest, a seed descriptor/archive and a Bootstrap DLL borrowed from the 4.7.7 baseline artifact; it has a clean-profile installer smoke test. However, the seed and Bootstrap remain explicitly Alpha/Update2, and the installer supports only Revit 2024. It is migration reference material, not an employee-ready Update3 installer. PBCord and Calculations have alternate Update2 manifests, but their normal package builders still use the primary Loader manifest. Therefore no standard employee package is yet wired to channel-free Update3. All product BootstrapApp sources still implement legacy Update2 channel-aware state.

## Decision

1. Keep the existing primary manifests and employee packages unchanged until a product-specific Update3 Bootstrap is built, included and verified.
2. WFAS_Tools 4.7.9 now has the first isolated Update3 Bootstrap/package pilot. Next port one product at a time: PBCord 0.7.24, then WFAS_Calculations 0.6.8. Preserve each exact engineering source and review the complete diff.
3. Each product Bootstrap must be the actual Revit `IExternalApplication` entry point. It validates its Revit year and installed Bootstrap hash, creates the product/year Update3 store, verifies or seeds the initial package, calls `UnifiedBootstrapCoordinator`, and delegates exact selected Loader activation on the Revit startup thread.
4. The selected Loader must be checked against the exact descriptor and expected product assembly identity; its Core identity/hash must be confirmed before successful startup acknowledgement. No fallback to a second Loader in the same process after partial activation.
5. The product host retains `UnifiedLoaderHost` for the whole Revit process. Its `OnShutdown` is called only after product Loader shutdown completes, releasing the pin afterwards.
6. Product build scripts must include Bootstrap and the new .addin manifest, package the exact initial seed descriptor/archive for first installation, and verify all files. Build all target frameworks: Revit 2024 net48, 2025/2026 net8.0-windows, 2027 net10.0-windows.
7. A channel-free Update3 UI and source selection are now integrated in the WFAS_Tools 4.7.9 pilot. PBCord and WFAS_Calculations must receive their own product-specific adapters before any product manifest is changed. Existing Update2 Bootstrap UI must not be shipped unchanged because it exposes Alpha/Stable and writes legacy state.
8. Add automated manifest/package checks and per-year startup tests first; then conduct real Revit startup, hot update, restart, rollback and shutdown acceptance. CI compilation is not Revit acceptance.

## Core lifecycle component

`UnifiedLoaderHost` is intentionally Revit-independent. It invokes a product-supplied synchronous activation callback, acknowledges only after that callback returns, retains the version pin on success or partial failure, and releases it only through explicit `OnShutdown`. It does not load assemblies or reference Revit API itself.

## Safety boundary

The WFAS_Tools 4.7.9 engineering source was merged into `dev/unified-development-2.0` through PR #1, merge commit `48b6b767cf5d343770ad97da330b656b8bf7fa97`; integration CI 48118463440 passed 5/5 and the original source branch remains intact. A product-specific Update3 adapter and first-install pilot now exist in the same development branch. The active root employee manifest remains unchanged. No public product release, main promotion, live GitHub release or SMB publication has been performed.

## WFAS_Tools Update3 adapter checkpoint — 2026-12-08

Current Tools branch: `dev/unified-development-2.0`, HEAD `60126fc9c3ef16168f5f407bd5cbfc3a96fc4f72`, product version 4.7.9. The product pins Core source `c34d0d2b8f500842f62bb9fb741ab45b64e2e352` and vendors the shared source into a separate `WFAS.Update3` namespace. The primary employee `.addin` remains unchanged; the pilot uses `tools/update3/VKiPT_Utilities.addin`.

The Bootstrap now:
- owns the Revit entry point for the pilot manifest and validates the Revit year;
- verifies the initial seed package, Bootstrap hash, exact Loader/Core identities and installed manifest;
- calls `UnifiedBootstrapCoordinator` and acknowledges startup only after Loader startup and Update3 hot-contract registration succeed;
- retains the host version pin for the Revit process and releases it only after successful Loader shutdown;
- loads the Update3 Fluent WPF window with persistent light/dark theme, GitHub or folder source selection, status, storage and rollback controls;
- checks the single latest GitHub release or the administrator's network-folder pointer, verifies descriptor/archive/tag commit and stages the exact package;
- uses the existing Loader metadata gate for safe-idle core hot activation, defers incompatible Loader/dependency changes to next Revit start, and supports previous-version rollback;
- reports a 50 MiB soft storage target without deleting active, previous, pending or trial-protected versions.

Core CI `48128814200` passed the source-settings codec regression suite; Core CI `48130331789` passed 7/7 jobs (four Revit target policy builds, Command Strip and Docking checks). Tools CI `48130740633` passed 5/5 jobs (Revit 2024–2027 first-install builds plus UI audit) and produced four artifacts: `Tools-Update3-FirstInstall-Revit2024` through `Revit2027`. The Revit 2024 package was downloaded and independently checked: all eight inner package SHA256 entries match; no EXE is included.

This remains a clean-profile first-install pilot, not an update/repair path for an existing installation. The BAT intentionally refuses to overwrite an existing WFAS install, legacy store, global install or Command Strip prototype. No live Revit startup, ribbon command invocation, network release download, hot activation, next-start update, rollback, shutdown or mixed-DPI visual acceptance has been performed. Do not distribute to employees or switch the primary manifest until those tests pass.

## In-window hot-update help

At the owner's request, the common Update3 window explains hot command activation, manual installation confirmation, safe idle after closing the window, deferred restart and full Bootstrap installation. The help participates in both theme palettes and scrolls with the existing window. Automatic discovery is not automatic installation. Product runtime acceptance remains pending; the owner plans a joint three-product test rather than separate pilot acceptance.

## Cross-product integration audit: independent Loader identity

The common UnifiedAssemblyIdentity policy distinguishes product Core version from the independently versioned Loader. The package descriptor still binds the exact Loader bytes. A core-only update must remain startable after restarting Revit with the older Loader; matching the Loader version to the product release was an incorrect Tools-specific condition. Regression assertions cover all three product identities, mismatched Core versions, wrong-product Loader and invalid Loader version. The product adapters and actual package verifier must use the same policy. This is not proof of live Revit hot activation.
