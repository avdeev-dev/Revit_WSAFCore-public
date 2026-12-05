# Update 2.0 live acceptance checkpoint — 2026-12-05

Owner-reported initial acceptance: 16/16 checklist items passed (startup 5/5, engineering window opening 5/5, updater UI 6/6). Tested all three products together. Tools UI screenshot shows installed 4.5.16 Alpha, 3.09 / 50 MiB, and GitHub HTTP 403. Revit year was planned as 2024 but not independently confirmed. This is initial startup/UI evidence, not proof of actual model calculations, hot activation, rollback or transport.

All three distribution repositories verified public. The cause of HTTP 403 is not established; distinguish rate limiting from network/proxy or HTTP client behavior with a read-only request from the workstation. No credentials in the client or logs, no circumvention of corporate restrictions.

First live Alpha candidates on isolated dev/update-2.0-live-alpha-1 branches:

| Product | Candidate | Source commit | CI |
|---|---|---|---|
| Tools | 4.5.17 | 4704c7dc9645bca2ef93ec0232f075f52ba9ffe1 | 47539986771 |
| PBCord | 0.7.4 | ccf79d728a0b498f0eb44fdf61c350fa4df1e88d | 47539995368 |
| Calculations | 0.6.7 | 6c2d7383ca0359385529dd63443115ec6573c4bd | 47540004196 |

Build only new Core at actual versioned source; preserve exact installed seed Bootstrap, Loader and manifest bytes, verify original CI provenance, archive/descriptor, metadata and rollback compatibility. CI pending at this checkpoint. No release published or Alpha/Stable/main branch moved. Publish the first test prereleases only after package validation and transport preflight; do not expose both successive updates simultaneously (latest release selection would skip first). Stable remains untouched.
