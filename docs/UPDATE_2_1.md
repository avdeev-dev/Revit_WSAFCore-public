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
