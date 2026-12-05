# WFAS Update 2.1 — candidate transport and UI contract

Separate branch dev/update-2.1; no production promotion. New Bootstrap needs one closed-Revit migration and a separate store; retain old state rather than mixing incompatible Bootstrap identities.

Folder: configured trusted admin-controlled root / product / Alpha or Stable / RevitYYYY / version / original ZIP and descriptor. latest.txt contains exact canonical descriptor bytes. Copy immutable version package first, verify, atomically replace pointer last. Never execute from share. Current check/download validates pointer, target, descriptor, byte sizes, package SHA256, allowlist and unchanged pointer before staging. Existing metadata, version, manifest and rollback gates remain. No automatic fallback between sources. Windows SMB can block a worker until OS timeout; cancellation is cooperative, single-flight retained.

GitHub: fixed raw branch wfas-update-catalog, catalog/<channel>/Revit<year>/latest.txt, exact canonical descriptor. Routine discovery uses raw HTTPS only. Explicit install still verifies published release, asset digests and tag commit with existing REST client. Therefore GitHub installation can still be quota-limited; Folder avoids REST entirely. Catalog publication must follow verified release publication, no manual pointer to unapproved artifacts. Missing catalog produces explicit status, not silent REST fallback. No embedded tokens.

Source settings: UTF-8 canonical source.txt per product/year, GitHub default when no configured source. Folder selected explicitly; admin supplies actual path. Channel independent. Source changes forbidden during pending/trial. UI shows source, channel, installed/available/previous versions and Bootstrap/Loader/Core. Do not overwrite in-progress edits on timer refresh.

Status: shared components implemented; product integration, catalog publication workflow, folder publisher and live testing remain separate gates. No production release.

## Administrative folder publication

Use the original validated pair ZIP + -release.txt, not the enclosing Actions artifact and not individual DLLs. Optional administrator-only Python 3 command:

`python tools/update2/publish_folder.py --root "D:\\WFAS_Updates" --zip "<original package.zip>" --descriptor "<original package-release.txt>"`

The root must exist, with restricted write ACLs and read access for employees. Tool checks descriptor, archive and inner hashes, rejects downgrade and same-version mutation, retains immutable old versions and replaces latest.txt last. An interrupted publisher can leave .publish.lock; inspect the target before removing an abandoned lock. It never downloads, executes a DLL, changes an installed plugin, or publishes to GitHub. It is a helper for the administrator, not an employee runtime dependency. Manual equivalent: copy exact files into immutable version directory, verify, then atomically replace latest.txt with exact descriptor bytes. Real SMB atomicity and access checks still require practical testing.

## Integration checkpoint

Shared production source pin dbb69812ce3eddf9030c56841343245510717673; policy CI 47543587091 passed 4/4. Product candidate branches dev/update-2.1, Bootstrap 2.1.0, separate Update21 store. Tools 4.5.18 / a90f3d97e19857e370a2421299a89573ed43b625 / 47549340606, PBCord 0.7.5 / a738fea155a06f89abf40385f898e814f547f595 / 47548993185, Calculations 0.6.8 / 14fe90597cd43397b9e599b823b194209090e025 / 47549045452. All 12 product CI jobs passed after correction of Tools PowerShell syntax. Tools task pane deferred WPF factory and legacy fallback removal require live Revit acceptance; duplicate coordination ribbon retired, legacy classes kept. New combined kit workflow audits exact CI artifacts and provides isolated local test roots (Alpha-only relabel of synthetic port fixtures, never release assets). New publisher/catalog tests added, latest CI 47549567775 still running at this checkpoint. Actual GitHub catalog publication workflow and real releases remain deferred. No production publication or changes to prior candidate lines.

## Combined kits and catalog preparation

All four ecosystem audits succeeded in CI 47549735656. Artifact IDs: 2024 15945820081, 2025 15945830178, 2026 15943944762, 2027 15945420744. Local publisher and catalog client tests 47549567775 passed 4/4. Revit acceptance still required. Use Alpha and isolated TEST_ONLY roots, not production shares.

Optional administrator command (after explicit Revit acceptance AND publication of the exact approved release):

`python tools/update2/publish_catalog.py --lock tools/Update21Acceptance/products.json --product WFAS_Tools --channel Alpha --approval REVIT_ACCEPTED --output catalog-review`

This verifies the pinned successful build, published release and tag, every asset digest, inner ZIP manifests and target descriptors, then rechecks release identity and writes four review-only pointers. It makes no remote mutation. Publishing requires a separate reviewed commit of these exact files to the product's wfas-update-catalog branch, preserving the other channel and rejecting downgrades/altered same-version pointers. The branch and live release are intentionally not created before acceptance. GitHub install remains REST-dependent; Folder mode is independent. The script is limited to this generation and the reviewed lock; do not use synthetic local test packages. Mocked CI tests do not exercise actual publication.

## First Update 2.1 live acceptance — 16/18

Owner reports clean startup, all three tabs without duplicates, retired Tools checks absent, existing tasks preserved and initial WPF pane visible/dockable, consolidated update button and source/channel/rollback/version fields present. Moving Tasks still makes contents disappear. Closing/reopening now throws Autodesk.Revit.Exceptions.ArgumentException: The requested dockable pane has not been created yet. Parameter name: id. Stack: UIApplication.GetDockablePane -> TkApp.ShowFromCommand -> TasksCommand.Execute. This confirms native pane lookup failure, not a confirmed WPF rendering exception. Prior fallback removal exposes the underlying failure; exact cause (native host lifecycle vs active document context) remains unconfirmed. Current Tools candidate a90f3d97e19857e370a2421299a89573ed43b625 (4.5.18). No product code change in this checkpoint. Check with an open test document; avoid repeated registration, forcing a WPF reparent, resetting profile, or modifying task data. Local update tests may proceed separately if user agrees; pane issue remains a release blocker. The two failed criteria are not accepted. No Stable promotion.

## Tasks docking follow-up: document open confirmed

Owner confirms an open model throughout the failure: move the docked Tasks pane, content disappears, close the empty pane, then reopen and native GetDockablePane throws. No-document scenario excluded for this reproduction. Official Autodesk Dockable Dialog Panes guidance uses FrameworkElement with WPF Page; PaneIsRegistered and PaneExists distinguish registration from current native instance. Dynamic creator is not required for ordinary WPF controls. Repair candidate Tools 4.5.22, dev/update-2.1-tasks-docking, source e0f6bb4491a6d64d1b8252a7a1730691d6515bc1, CI 47555449026 launched. One persistent Page/host owned by Revit, no manual reparenting, native lookup guarded, deferred view mutation and stale async result rejection when unloaded/hidden. WPF smoke covers content identity and factory failure; native host cause and repair still need practical confirmation. Exact installed Bootstrap 2.1.0 and manifest are reused from locked 4.5.18 CI, Loader and Core change; test local package via Update21 next-start, no manual DLL replacement. 4.5.22 avoids synthetic fixture versions 4.5.19–21. Other products and existing test kits unchanged. No release publication. Do not mix the 4.5.22 repair and Tools synthetic fixtures until the test sequence is settled.
