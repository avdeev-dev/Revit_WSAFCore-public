# WFAS Unified Development & Distribution 2.0 — integration candidate

Status: IMPLEMENTED source integration; compilation and live acceptance are separate gates. Not a release or a main promotion.

## Source integration checkpoint (2026-12-07)

Core 0.1.0 integration commit `87cefdca45fe16d37474b32930d5dc1e0028a7ac`, with exact parents:

- Update 2.1: `bef3202816b43c31f82a132ccd1431ab225ea661`.
- Command Strip 0.3.1: `ee3c1b57ffcf1128c95ad8daca9951f338599a06`.
- Isolated DockingProbe: `8bb1d47d0d3274953e106a42a2a6d9523b064d16`.
- Isolated DockingTest 0.2.0: `ac5b9160b4617af294e25f6eff78c5fb9fcb01f0`.

The 30 added files match original blobs exactly. Update 2.1 documentation contains the earlier probe checkpoint and is retained. Docking diagnostics remain separate developer/test add-ins, not product dependencies. Legacy MetadataWorker and superseded one-off publish workflows are not restored into active distribution. Existing workflow files are retained for history; the new candidate-only CI reuses their policy and component checks with read-only permissions. No release action.

## Product candidates (reference pins; no product source changes here)

- WFAS_Tools 4.7.9: integration branch `dev/unified-development-2.0`, current HEAD `46e34c6d7e90ebfb12dcfd94e73da57bdd0558af`; source merge commit `48b6b767cf5d343770ad97da330b656b8bf7fa97` preserved. Update3 first-install pilot CI 48122929987 passed 5/5 for Revit 2024–2027 and UI audit.
- WFAS_Calculations 0.6.8: integration branch `dev/unified-development-2.0`, `b414cf23517ab2571a1897da8f67924566e56272`.
- PBCord 0.7.24: integration branch `dev/unified-development-2.0`, `648bbbd4c29701a70bf0a72f38a745edb90cf897`. This is the owner-confirmed current baseline; do not revert to 0.7.11.

Revalidate all refs before integration. Product versions, loader and Bootstrap identities and independent installation stores remain unchanged by this Core checkpoint.

## Target contract and migration gates

1. One long-lived source branch (main) per public product and Core after successful integration. Temporary candidate branches remain until review. Preserve immutable existing releases and tags; archive refs are recovery-only and must never be merged or released.
2. Stable and experimental tool states belong in a per-product tool registry, not separate Alpha/Stable source trees. Stable commands must remain independent of experimental commands; new experimental commands are not exposed as stable until accepted. A UI switch is not a security boundary.
3. Decouple package discovery and release publication from Alpha/Stable source branch names. Keep existing update discovery and catalog compatibility during migration; do not remove a live catalog ref until clients have migrated. Never promote a test package automatically. Use official HTTPS releases and administrator-controlled folder sources; retain SHA256, exact product/year/version and package checks, compatible hot activation, idle/queue safety, full next-start activation and rollback. No employee SDK, Git, additional runtime executable or MetadataWorker.
4. Shared WPF updater follows the Fluent design resources, supports light and dark modes, persists the theme setting, and keeps per-product versions and source selection independent.
5. First installation: closed Revit, per-user installation in the established product paths and manifests, approved CMD/BAT only if permitted by local IT, bounded package checks, backup and rollback, no elevated permissions for ordinary per-user install. Do not rename existing add-in identities or copy arbitrary DLLs into a running Revit process.
6. Before promotion: verify integrated CI, package contents, migration from existing installations, real Revit startup, commands, hot/full updates and rollback. Only then retire superseded branches and workflows. No automatic release publication or repository visibility changes.

Existing channel-dependent documents and code describe the previous implementation; this note is the migration target, not evidence that those paths have already been replaced.

## Shared policy checkpoint

Baseline integration CI passed all 20 jobs (Core 47889747900, Tools 47909685035, Calculations 47909602515, PBCord 47909711997). Product versions and vendored pins are unchanged.

- WFAS.ToolsRegistry 0.1.0: opt-in source import (WFASIncludeToolsRegistry), explicit product-local stable/experimental/service/retired IDs. Work/Test presentation is separate from execution. Stable QAT remains available, test execution requires host readiness, unknown/retired IDs fail closed. No global state or Revit dependency; this is not a permission system. Product adapters must normalize aliases, inventory all entrypoints including QAT, and implement existing lifecycle/stop semantics before switching.
- PublicationSourcePolicy: candidate pure gate for the future publisher. A verified build must match current main, exact explicit approval SHA and the four Revit-year checks; stable publication additionally requires real acceptance. Existing Alpha/Stable package channel identifiers are retained for migration and optional prerelease compatibility, not source branches. No live publication workflow was changed; the adapter must verify actual evidence, package hashes, tags and unchanged refs before any release operation.
- New policy regression tests run in the existing four-year CI. Neither policy is wired into the product binaries or live publisher yet. Do not remove branches/catalog or migrate stores on the basis of these tests.

## Clean distribution decision — 2026-12-07

Employee deployment has not begun. The new generation is a clean single-stream installation, not a migration obligation for old experimental clients. Preserve original history and published artifacts; developer/test installations require a deliberate clean-install cutover with Revit closed. Do not erase settings or old stores automatically.

Proposed first production versions after acceptance: Tools 5.0.0, Calculations 1.0.0, PBCord 1.0.0. Keep component versions independent (no reset or reuse of historic tags; no VERSION.txt change until each actual implementation is accepted). Revit-year packages remain separate. The source branch is main; unaccepted builds remain CI artifacts, not a second public release stream. Tool readiness is a product-local registry state, never a channel in a release.

New public format: Update 3, schema WFAS-UPDATE-3-RELEASE-1. Descriptor contains canonical product, year, version, exact source SHA, archive/loader/core/dependency/bootstrap hashes, and independent hot ABI contract; no channel. One tag vM.m.p and one package per product/version/year. New reader rejects old schemas. New producer opt-in --unified shares the existing deterministic ZIP/allowlist/hash pipeline. The transitional private verification bridge reuses proven Update 2 integrity/policy code with a fixed internal sentinel; it is not part of the new wire format. Old producer and readers remain solely for old test clients and regression evidence.

Target (not implemented yet): local %LOCALAPPDATA%/WFAS/Update3/<product>/<year>, folder source <root>/<product>/Revit<year>/latest.txt and immutable version directories; GitHub official releases and a main-hosted channel-free pointer only if required to reduce API traffic, with independent release provenance verification. No separate catalog branch in the new contract. Do not reuse old state keys or auto-downgrade. Preserve atomic staging, locking/pins, rollback, recovery and existing package bounds. UI has no channel selector. Release adapter must enforce AllowsUnified and validate exact main SHA, tags, package bytes and approval. Installer stages new files with Revit closed, preserves previous settings/stores, and avoids duplicate add-in registrations. Old legacy updater remains untouched until these adapters are implemented and tested.

Implemented in this checkpoint: channel-free descriptor codec, producer, verifier adapter, update decision and single-stream publication precondition with interoperability regressions. No transport, persistent state, Bootstrap, UI, product binary, installer or release change yet. The new shared registry and previous integration CI passed (47914579726); new checks require a separate CI run.

## Update 3 transport checkpoint

Update 3 descriptor and package regressions passed CI 47915744070 (7/7 jobs). Shared HTTP and folder I/O have now been extracted from the reviewed Update 2 transports, retaining existing size limits, SHA256 checks, HTTPS redirect allowlist, Git tag resolution, quota cooldown, single-flight folder operations and reparse-point checks. The old clients still use the same shared primitives.

New IUnifiedReleaseClient has only CheckAsync and DownloadAsync. GitHub discovery uses the official product repository's releases/latest endpoint, not an independent catalog branch or a bounded list of historical releases. The publisher must explicitly set each accepted monotonic release as latest (make_latest=true); a draft/prerelease, malformed tag, incomplete latest release or digest mismatch is not a fallback to another version. HTTP 404 at latest means no offer (repository absence is indistinguishable from no published release at that endpoint). Tag commit is checked before and after ZIP transfer. No authentication token on employee clients. Folder source is root/product/RevitYYYY/latest.txt, without channel directory; pointer and immutable version descriptor are rechecked. Same version with changed descriptor is rejected; no automatic downgrade. SHA256 is integrity, not independent publisher authentication.

UnifiedUpdateSource reuses the source settings codec without calling the legacy catalog client. Mock HTTPS and local filesystem regressions are added to all four policy jobs. Persistent Update3 state, folder publisher, release preparation, Revit adapters, UI and clean installer remain to implement; no product pin or binary changed. Real GitHub Update3 publication and SMB/Revit acceptance have not been performed.

## Update 3 storage checkpoint

Unified transport passed CI 47917640845 (7/7). New UnifiedVersionState and UnifiedStateCodec retain exact source commit and canonical release identity without a channel. State schema WFAS-UPDATE-3-STATE-1 rejects legacy state. UnifiedVersionStore uses a separate Update3/product/year root beneath the supplied local WFAS base. It preserves exclusive transaction leases, per-process version pins, staged file validation, atomic pointer replacement, trial/confirmation, rollback, interrupted-trial recovery, bounded storage inventory and deletion only of validated unpinned unprotected versions. Old store remains intact and shares low-level file operations; no legacy state migration. Failed versions cannot be staged again under the same version even if archive digest changes. Existing 50 MiB storage soft limit remains advisory. New tests exercise disk state transitions and isolation using synthetic packages; real Revit startup coordinator and product adapter remain pending. No version bumps or releases.

## Update 3 startup checkpoint

Storage CI 47920326047 passed all seven jobs. Added channel-free startup coordinator and lifetime-pinned session, exact initialization acknowledgement, deferred concurrent trial, interrupted process recovery, verified previous-version recovery and quarantine of missing or damaged pending files. Synthetic tests include a separate killed child process, storage quota and live pins; no Revit assemblies loaded. No product versions or release changes. Actual host wiring, hot activation and publication remain pending.

## Update 3 folder transaction checkpoint

Startup CI 47921708135 passed at c36575e09895aa2ed2b5cc9a16374d11b68549ee. Added an internal channel-free folder transaction using the existing package verifier, bounded reads, exclusive publisher lease, immutable version directories and same-directory atomic latest.txt commit. Exact retries may complete a verified orphan directory; conflicts, downgrades, wrong target and damaged bytes fail closed. No cleanup of existing versions or abandoned staging. Added local filesystem and real reader interoperability regressions to the existing four-year smoke harness. This is not a live publisher entrypoint: independent GitHub provenance/approval adapter, explicit real SMB acceptance, and administrator UI/CLI wiring remain pending. CI for this change is pending; no live publication, version bump, product change or main promotion.

## Update 3 publication evidence checkpoint

Folder transaction CI 47984161944 passed all seven jobs at bf0bdc7b232ba3e53a17fd4905f1de49bde26639. Added an admin-only read-only GitHub evidence collector and original Actions artifact digest preflight; exact current main SHA, VERSION, successful run/attempt, four uniquely identified successful year jobs and four nonexpired artifact IDs/digests, explicit approval plus live acceptance bound to that snapshot, and rechecking evidence after transfer. The planned product build contract is .github/workflows/update3-build.yml, jobs Update3 / Revit YYYY, artifacts Update3-PRODUCT-RevitYYYY-attemptN, each containing exactly canonical Update 3 descriptor and package ZIP. These workflows are NOT yet implemented in the products. The preflight verifies outer artifact bytes and inner archive digest, not the full inner layout/PE contract; the existing full verifier and guarded publisher adapter remain mandatory before any publication. Added synthetic negative regressions to the existing CI matrix. No live GitHub publication, main changes, product pin/version changes or SMB test. New CI pending.

### Evidence CI correction

CI 47984977704 failed in all four policy jobs because the synthetic rerun test omitted the attempt-3 jobs endpoint (KeyError); three unrelated jobs passed. Corrected the mock to return a valid jobs response for attempt 3, leaving the attempt-2 artifact names intact so the production policy must reject the mismatch. No policy relaxation. New CI required.

### Literal approval gate

CI 47987387771 passed at 606f73b32a31b5819e7ac2d1be910e8c964b72b3. Reject numeric 1 in place of literal boolean true for both approval flags; add two negative regressions. No publication enabled. New CI pending; full verifier integration and real SMB acceptance remain pending.

## Update 3 full package gate checkpoint

Core CI 48040543130 passed all seven existing jobs, but review found a coverage gap: the Python publication evidence regression script existed and was not called by unified-core-candidate.yml. Previous green CI must not be treated as proof those regressions executed. The workflow now builds the developer-only Update3PackageCheck tool and explicitly runs the evidence suite with the actual C# verifier in every policy job.

The read-only verify_approved_packages adapter first verifies the four original GitHub artifact ZIPs and the exact approved evidence, then gives private temporary copies of the verified descriptor and ZIP bytes to the existing C# PackageVerifier using an independently reviewed local layout for each Revit year. It returns only after all four checks and a fresh evidence recheck. Regressions cover valid producer packages, a wrong fourth-year layout, and an invalid inner ZIP whose digest agrees with the artifact and approved evidence. The checker is an admin/CI tool only, never an employee dependency. This proves layout and integrity, not full PE metadata compatibility, publisher identity or actual Revit acceptance. It does not yet call UnifiedFolderPublisher or expose a live publication command. Product build workflows, actual publication adapter and real SMB acceptance remain pending. New CI must finish before further promotion. No product/main/release changes.

## Update 3 verified folder transaction rehearsal

CI 48115348078 passed all seven jobs for d873b567a87fa89dc1d906f3640f678ae073deb2. Added a local-only end-to-end administrator rehearsal: all four original approved Actions artifacts must pass the existing full C# package verifier before any transaction is attempted. Recheck evidence, then exercise the actual UnifiedFolderPublisher on the exact private package snapshots, including idempotent retry and pointer/archive read-back. Recheck evidence again afterwards. The admin checker exposes only a destination-free rehearsal mode using its own unique disposable local directory per year. It cannot receive an SMB or employee destination. This is not a four-year atomic live publication or a real acceptance receipt. No production publisher entrypoint or GitHub release writer was enabled. Added real subprocess regression assertions for order, last-year invalid layout and evidence movement before any transaction. New CI pending. Live SMB behavior, product Update3 workflows and real host wiring remain pending.

Updated source pins for later integration, not product modifications: Tools 4.7.9 at 5f4aa96dc29a368d51ad9b2bbc69cb3f55cbb69b (CI 48027017430, 5/5, three commits beyond original baseline); PBCord 0.7.24 at 648bbbd4c29701a70bf0a72f38a745edb90cf897 (CI 48074045762, 4/4). Do not revert newer engineering fixes.

## Update 3 loader lifecycle bridge

The previous CI 48116057392 passed all seven jobs. Added UnifiedLoaderHost as a Revit-independent lifecycle coordinator around UnifiedBootstrapCoordinator/Session. A product adapter supplies a synchronous activation callback. The selected descriptor and path are passed to it; confirmation occurs only after the callback returns. Any exception marks the session failed, retains the version pin, and never attempts a second loader in the same process. The host retains its session for the process lifetime and releases it only through the explicit OnShutdown method, which product adapters must call after Revit shutdown. The bridge does not load assemblies, reference Revit API or claim to be the product .addin bootstrap. Added disk-backed tests for accepted startup, exact acknowledgement, duplicate start rejection, pin lifetime, partial startup failure, no same-process fallback, recovery in the next process and idempotent shutdown. These tests use a synthetic callback and are not live Revit tests. Actual per-product Revit IExternalApplication adapters, manifest path strategy and framework-specific build matrix remain pending. WFAS_Tools 4.7.9 source integration was subsequently completed through PR #1 (merge commit `48b6b767cf5d343770ad97da330b656b8bf7fa97`; CI 48118463440 passed 5/5). This was a controlled source merge, not a channel-free Update3 adapter or employee rollout. No other product source changes, releases or main promotions.

CI 48117058122 failed all four policy builds due to two compile errors in the new test harness only: redundant ObjectDisposedException catch (subclass of InvalidOperationException) and missing LINQ extension import. Production WFAS.Update library and the other three jobs built successfully. Corrected the test harness without relaxing assertions; rerun required.

CI 48117058122 caught two compile-only defects in UnifiedLoaderHostTests across all four target frameworks: duplicate catch hierarchy and missing LINQ import. Corrected the catch helper to recognize ArgumentNullException and removed the redundant ObjectDisposedException clause. No production code or assertions were relaxed. Rerun at 2606b63e3e9e362ce3cd41981cb3f22ccb0d1ab6.

## Revit Bootstrap integration audit

The new Core host lifecycle bridge passed CI 48117640342 (7/7). A product-source audit found that all three primary employee .addin manifests still point directly to Loader; alternate Update2 manifests point to Bootstrap but standard package builders do not include Bootstrap and continue to copy the primary manifests. Product BootstrapApp implementations still use legacy channel-aware Update2 state. This is a hard integration gate: do not switch employee manifests until product-specific Update3 Bootstrap, package inclusion, seed verification and startup/shutdown tests are complete. Detailed decision and source pins: docs/UPDATE3_REVIT_BOOTSTRAP_INTEGRATION.md. No product files changed.

## WFAS_Tools 4.7.9 source merge checkpoint

Merged PR #1 into `dev/unified-development-2.0` with merge commit `48b6b767cf5d343770ad97da330b656b8bf7fa97`. It preserves the unified 4.7.8 integration baseline and the three owner-confirmed 4.7.9 WIP source commits. Integration CI 48118463440 passed all five jobs (Revit 2024, 2025, 2026, 2027 and UI audit). Original `dev/update-2.3-multiribbon-4.7.0` branch remains intact. No employee release or main promotion. The 4.7.9 WIP Revit 2024 BAT full-install path is legacy Alpha/Update2 and only a migration reference.

## WFAS_Tools Update3 first-install pilot — 2026-12-08

Product integration branch HEAD: `46e34c6d7e90ebfb12dcfd94e73da57bdd0558af`, version 4.7.9. CI 48122929987 passed 5/5, including per-year build of the new isolated `VKiPT.Utilities.Bootstrap.Update3` and first-install package for Revit 2024, 2025, 2026 and 2027. Artifacts: `Tools-Update3-FirstInstall-Revit2024` through `Tools-Update3-FirstInstall-Revit2027`. Each package is produced by a channel-free descriptor/seed packer, verified by the vendored C# `PackageVerifier`, wrapped in a PowerShell-free employee-side BAT, and checked by an outer SHA256 inventory verifier. The BAT refuses existing user/global WFAS installs, Update2/Update3 stores and Command Strip prototypes; it does not overwrite or delete existing files. The pilot Bootstrap verifies the seed and initializes the local Update3 store before activating the exact Loader/Core pair. The active root employee `.addin` is unchanged; the pilot manifest lives under `tools/update3`. Update UI is still a placeholder, and no real Revit startup/shutdown/rollback or SMB acceptance has been performed. Not an employee release.

## Channel-free Update 3 Fluent WPF window

Added a separate WFAS.Update.Wpf project and Update3Window. The new view model has no channel or branch properties and the window contains no Alpha/Stable controls. It uses the shared WFAS.UI Fluent palette, a user-selectable light/dark theme, and host-supplied theme persistence callbacks. The window remains presentation-only: update discovery, package verification, install, rollback, source persistence and theme persistence are all supplied by the product adapter. Legacy UpdateWindow remains unchanged for Update 2 clients. The Core candidate CI now builds the new WPF project for net48, net8.0-windows and net10.0-windows through the corresponding Revit target matrix. The WFAS_Tools 4.7.9 Update3 pilot vendors this source into its Bootstrap assembly under product-local namespaces; the Core project remains the source of truth. Build verification is not visual acceptance on Revit or mixed-DPI displays.

## Update 3 source settings boundary

UnifiedUpdateSource now owns its canonical UTF-8 source-settings codec and validates folder paths through the channel-free folder I/O policy. It no longer constructs or decodes the legacy Update 2 UpdateSource, whose constructor traverses channel-aware code. Regression assertions cover GitHub and folder round-trips, rejection of Alpha as a source mode, and rejection of malformed/legacy settings. This keeps the Update 3 bootstrap dependency boundary independent of Update 2 channel state.

The Update3Window now keeps the current theme if theme persistence fails and explicitly explains that the window must be closed before safe-idle hot activation. This avoids presenting a theme change as saved when its settings write failed and makes the activation precondition visible.

## WFAS_Tools Update3 adapter integration — 2026-12-08

Tools branch `dev/unified-development-2.0` HEAD `60126fc9c3ef16168f5f407bd5cbfc3a96fc4f72` now integrates the channel-free Fluent WPF Update3 window with the real product Bootstrap adapter. It uses Core source pin `c34d0d2b8f500842f62bb9fb741ab45b64e2e352`. The adapter connects GitHub latest-release and administrator network-folder clients, canonical source settings, package verification/staging, the Loader's existing safe-idle metadata gate, next-start fallback, rollback, theme persistence and storage diagnostics. The primary employee manifest is deliberately unchanged.

Verification: Core run [48130331789](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/48130331789) passed 7/7; Tools run [48130740633](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/48130740633) passed 5/5. Four first-install pilot artifacts were generated. Revit 2024 package SHA256 entries were independently checked; package contains no EXE. This is build/package evidence only, not live Revit acceptance or employee release approval.
