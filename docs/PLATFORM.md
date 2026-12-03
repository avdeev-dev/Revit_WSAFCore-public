# WFAS Platform 1.0 — approved direction

Status: development, not released. Independent product versions and installations remain mandatory. Core is a source platform, not a required installed add-in.

## Modules
Runtime: typed ExternalEvent requests, cancellation, document validation, lifecycle and progress. UI: Fluent WPF controls, DPI, themes and icons. MVVM: binding, commands and scoped services. Revit/Geometry: version adapters, immutable snapshots and pure computation. Diagnostics/Settings: local logs and migrations. Build/HotUpdate: pinned dependencies, manifests, hashes and restart classification.

## Distribution
Initially vendor pinned source into each product; preserve product-specific assembly identities and loader contracts. No floating dependencies or automatic cross-product upgrades. Review MIT notices for reused code. Evaluate binary isolation separately for net48/net8/net10.

## Migration
Build complete platform and sample first; PBCord pilot, then Calculations and Tools in separate PRs. Preserve algorithms, settings and user workflows. Developer Center may import a verified version with diff and rollback; never silently publish Stable.

## Acceptance
Revit 2024/2025/2026/2027 builds; pure unit tests; Windows/Revit integration tests for document switching, queue refusal, cancellation, rollback, disposal, DPI and simultaneous products. Loader changes require restart. No Revit API objects on worker threads. Hot update only after lifecycle quiescence and contract verification.

## Research
Review Nice3point RevitTemplates (SDK included), RevitToolkit, RevitExtensions, related packages and tests at pinned revisions. Inventory public methods and classify adopt/adapt/avoid; verify implementation and version-specific behavior before adoption. No claim of exhaustive review until inventory is complete.
