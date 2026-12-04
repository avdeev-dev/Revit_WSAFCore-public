# WFAS Update 2.0: practical acceptance

Only on test workstation/profile, test models, approved corporate GitHub access. The ecosystem artifacts are package-level evidence only. Each year has separate Stable and Alpha initial folders. Do not merge channels or install over an existing Update2 store. No publishing or promotion until owner approval.

| Test | Pass criterion |
|---|---|
| Initial setup, all 3 products | All tabs load with distinct IDs; no duplicate loader; all commands open; no startup errors |
| Revit 2024 isolated gate | Sequential compatible hot update and rollback; no metadata dependency leak or binding exception |
| Revit 2025–2027 | Same compatible activation, no changed loader/dependencies accepted hot |
| Command/transaction/window busy | Update waits; no reentrancy, model state unchanged |
| Full update | Staged during session, selected on next launch; previous retained |
| Channel switch | Stable initial default, Alpha explicit; opposite channel never silently activated; restart switch |
| Recovery | Interrupt trial on test profile; previous verified version recovered next startup |
| Storage | 50 MiB soft target, protected/unknown files retained, incomplete measurement disclosed |
| Release transport | Approved test release in fixed repository, tag commit and hashes verified, offline/failure nonfatal |
| WPF | Revit owner, resizing, DPI 100/125/150/200, two monitors, close and reopen |
| Combined lifecycle | All three plugins loaded, independent update/rollback, restart and shutdown without failure |

Record product, version, channel, Revit build, OS, commit/run, test, expected, actual, result and sanitized evidence. Run all rows per Revit year. Synthetic versions in candidate artifacts are not releasable. Live GitHub transport requires a separately approved test release; never publish Stable to test the transport. No live Revit runner is available in GitHub Actions.
