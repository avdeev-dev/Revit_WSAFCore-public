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

## First live Alpha publication attempt

Owner reported GitHub REST API core quota exhausted (60/60, 0 remaining). The source of HTTP 403 is established. No IP or workstation credentials retained. The candidate CI runs listed above subsequently completed 12/12 successfully, with artifacts for all four years. First prereleases only, owner-approved for live testing; not production-accepted. Separate pinned single-use publication branches `dev/update-2.0-live-alpha-publish-1` check candidate CI identity, artifact IDs, descriptor, internal ZIP digests, exact asset list and lightweight tag commit. Upload draft first, verify GitHub SHA256 and then publish prerelease, never Stable. Do not retry blindly on failure: inspect existing draft/tag and logs. Second versions are withheld until first live activation verified.

| Product | First tag | Publication job |
|---|---|---|
| Tools | v4.5.17-alpha | [47541575402](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47541575402) |
| PBCord | v0.7.4-alpha | [47541586888](https://github.com/avdeev-dev/Revit_PBCord-public/actions/runs/47541586888) |
| Calculations | v0.6.7-alpha | [47541596607](https://github.com/avdeev-dev/Revit_WSAFCalculations-public/actions/runs/47541596607) |

Publication jobs started; successful publication must be confirmed from completed CI and public release evidence. No movement of main/Alpha/Stable branches. Continue live test one product at a time; close the updater and modeless tool windows for safe idle, reopen updater to verify exact version, preserve current Revit session. Follow-up fixes (Tasks docking, unified updater, Tools coordination removal and local/network source) are separate, see UPDATE_2_FOLLOWUP.md. Bootstrap migration deferred until hot-test evidence collected.

## First live Tools activation — 2026-12-05

All three first test prereleases published successfully; final CI logs explicitly report published acceptance prereleases with matching checked assets:
- Tools: https://github.com/avdeev-dev/Revit_WSAFTools-public/releases/tag/v4.5.17-alpha
- PBCord: https://github.com/avdeev-dev/Revit_PBCord-public/releases/tag/v0.7.4-alpha
- Calculations: https://github.com/avdeev-dev/Revit_WSAFCalculations-public/releases/tag/v0.6.7-alpha

Owner reports Tools 10/10 first live hot-update checklist passed: closed Tasks/other windows, selected Alpha, successful check and offered 4.5.17, installed, closed updater, reopened, installed version 4.5.17 without Revit restart, several tools work. This is owner-reported practical evidence of GitHub transport and first core hot activation, not full product regression or rollback acceptance. Revit year/build not explicitly confirmed. PBCord and Calculations first live updates still pending. Keep second releases withheld until first updates complete. Existing docking issue and UI/network-source follow-up remain open. No Stable promotion.

## Tasks docking defect reproduced after restart

Owner reported Tools 4.5.17 remains installed after full restart, Revit starts correctly, task data and WPF interface initially visible, task opening/filtering/resizing work (11/13 checklist). Right/left/bottom docking is possible but moving the pane produces empty content. Closing empty pane and reopening Tasks opens legacy non-dockable WinForms list. Same legacy fallback observed following first live hot activation. This proves defect is not exclusive to hot activation; persistence of activated version and task data is confirmed by owner report. PBCord live update blocked by recurring API 403; Calculations live status not yet reported.

Code inspection of tested commit 4704c7dc9645bca2ef93ec0232f075f52ba9ffe1: Loader TasksPane.cs Creator creates new Grid, invokes AppDomain .Factory and suppresses exceptions; TkApp.cs AttachPane installs factory, CreatePaneView detaches previous view before constructing next, ShowFromCommand/ShowMain fall back to TkMainForm when registered pane unavailable or Show throws. These explain possible empty content and legacy UI, not the exact runtime exception. Need inspect sanitized CrashLog and pane lifetime before repair. Preserve stable pane GUID, one session service, data, fresh WPF content per Revit factory request, reliable re-open, visible error rather than silent legacy fallback. Include repeated docking, close/reopen, hot activation and restart tests in follow-up. No product code modified in this evidence checkpoint.

## Owner decision: conclude current hot-update trial

Owner accepts the current hot-update trial as sufficient to proceed to the agreed follow-up development despite persistent GitHub REST API quota exhaustion. Live Tools first hot activation and version persistence are confirmed by owner report; live PBCord/Calculations activation, sequential second activation, hot rollback, changed-loader full update and remaining host-year acceptance are deferred, not passed. No production release approval or Stable promotion. Preserve the existing Alpha test baseline; implement folder/network transport, lower REST dependence, updater ribbon consolidation, Tasks docking repair and removal of duplicated Tools coordination commands in separate candidate development. See UPDATE_2_FOLLOWUP.md. Resume deferred practical tests on the revised candidate.
