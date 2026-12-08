# Update 3.0 — Revit Bootstrap integration decision

Status: Core lifecycle bridge is implemented and CI-verified. Product Revit entry-point migration is NOT yet implemented. Do not change employee-facing .addin manifests until each product package contains and verifies the new Bootstrap.

## Source audit (2026-12-08)

Pinned source revisions inspected:

- WFAS_Tools 4.7.9: merged into `dev/unified-development-2.0` at `48b6b767cf5d343770ad97da330b656b8bf7fa97` from source `dev/update-2.3-multiribbon-4.7.0` / `5f4aa96dc29a368d51ad9b2bbc69cb3f55cbb69b`; source CI 48027017430, 5/5 jobs; integration CI 48118463440 pending at the time of this note.
- PBCord 0.7.24: `avdeev-dev/Revit_PBCord-public`, `dev/unified-development-2.0`, `648bbbd4c29701a70bf0a72f38a745edb90cf897`; CI 48074045762, 4/4 jobs.
- WFAS_Calculations 0.6.8: `avdeev-dev/Revit_WSAFCalculations-public`, `dev/unified-development-2.0`, `b414cf23517ab2571a1897da8f67924566e56272`.

For each inspected product, the root/primary .addin manifest points directly to its Loader assembly and class. A secondary manifest under `tools/update2/` points to BootstrapApp. The normal `tools/ci-build.ps1` path copies the root manifest and builds/packages the product Core and Loader; it does not package the Bootstrap assembly. WFAS_Tools 4.7.9 also has a separate WIP Revit 2024 full-install BAT path under `tools/update2/panehost/`. That special path does include an alternate Bootstrap manifest, a seed descriptor/archive and a Bootstrap DLL borrowed from the 4.7.7 baseline artifact; it has a clean-profile installer smoke test. However, the seed and Bootstrap remain explicitly Alpha/Update2, and the installer supports only Revit 2024. It is migration reference material, not an employee-ready Update3 installer. PBCord and Calculations have alternate Update2 manifests, but their normal package builders still use the primary Loader manifest. Therefore no standard employee package is yet wired to channel-free Update3. All product BootstrapApp sources still implement legacy Update2 channel-aware state.

## Decision

1. Keep the existing primary manifests and employee packages unchanged until a product-specific Update3 Bootstrap is built, included and verified.
2. Port one product at a time, beginning with WFAS_Tools 4.7.9, then PBCord 0.7.24, then WFAS_Calculations 0.6.8. Do not cherry-pick only the version bump; preserve the exact engineering commits and review the complete diff.
3. Each product Bootstrap must be the actual Revit `IExternalApplication` entry point. It validates its Revit year and installed Bootstrap hash, creates the product/year Update3 store, verifies or seeds the initial package, calls `UnifiedBootstrapCoordinator`, and delegates exact selected Loader activation on the Revit startup thread.
4. The selected Loader must be checked against the exact descriptor and expected product assembly identity; its Core identity/hash must be confirmed before successful startup acknowledgement. No fallback to a second Loader in the same process after partial activation.
5. The product host retains `UnifiedLoaderHost` for the whole Revit process. Its `OnShutdown` is called only after product Loader shutdown completes, releasing the pin afterwards.
6. Product build scripts must include Bootstrap and the new .addin manifest, package the exact initial seed descriptor/archive for first installation, and verify all files. Build all target frameworks: Revit 2024 net48, 2025/2026 net8.0-windows, 2027 net10.0-windows.
7. Update UI and source selection must be migrated to channel-free Update3 before replacing the old employee manifest. The existing Update2 Bootstrap UI cannot be shipped unchanged because it still exposes Alpha/Stable and writes legacy state.
8. Add automated manifest/package checks and per-year startup tests first; then conduct real Revit startup, hot update, restart, rollback and shutdown acceptance. CI compilation is not Revit acceptance.

## Core lifecycle component

`UnifiedLoaderHost` is intentionally Revit-independent. It invokes a product-supplied synchronous activation callback, acknowledges only after that callback returns, retains the version pin on success or partial failure, and releases it only through explicit `OnShutdown`. It does not load assemblies or reference Revit API itself.

## Safety boundary

The WFAS_Tools 4.7.9 engineering source was merged into `dev/unified-development-2.0` through PR #1, merge commit `48b6b767cf5d343770ad97da330b656b8bf7fa97`; integration CI 48118463440 passed 5/5 and the original source branch remains intact. No Update3 product adapter or root employee manifest switch has been implemented. No public product release, main promotion, live GitHub release or SMB publication has been performed.
