# Practical Hot Update Simple acceptance — 2026-12-04

This is a test-only candidate; no Stable publication, tags or release.

| Product | Baseline core | Candidate core | Loader in BOTH paired ZIPs | Source commit |
|---|---|---|---|---|
| WFAS_Tools | 4.5.13 | 4.5.14 | 4.5.13 | 46f245073000dd57ac7d157f65872b0c3af27f0b (Alpha) |
| PBCord | 0.7.2 | 0.7.3 | 0.7.2 | d19065ec030d559a206fa81d165f409d60ff4b95 (isolated acceptance branch) |
| WFAS_Calculations | 0.6.6 | full-install only | unchanged | 52fdf1ca018e9848a4527445117f70b2f2aa5ce0 |

PBCord actual extracted lifecycle tests found a prior loader regression: Poll persisted the pointer and wrote activated without assigning active or pushing History. Loader 0.7.2 restores the in-session transition after successful persistence. The original 0.7.2 core/loader 0.7.1 archive is NOT a valid baseline for this pair. Do not install it for the hot-update acceptance. Baseline and candidate packages are built from identical engineering source (different product version) in one runner; exact non-core bytes and loader SHA256 are required. No changes to engineering algorithms.

Developer Center 0.6.7 build run 47384475363 artifact 15866780578: accepts both report layouts and matches version, year and workflow-run commit, rejects acceptance-only baseline as official artifact, checks candidate-loader SHA256 for Tools before publishing.

WFAS_Tools Alpha official build: https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47383935142. Install the baseline artifact locally with Revit closed; download the matching candidate from the Alpha workflow through Developer Center. PBCord branch build: https://github.com/avdeev-dev/Revit_PBCord-public/actions/runs/47385172817. Draft PR https://github.com/avdeev-dev/Revit_PBCord-public/pull/1 is intentionally not merged. A successful official main run after owner approval is still required for PBCord hot queue; candidate branch packages are not main provenance. Use the paired baseline from the same official main run when accepting live hot activation.

The dedicated practical acceptance workflow compiles the actual source pair and checks both full packages with Developer Center, then uses MetadataApproval and exact receipt verification on the paired baseline and candidate. Its builds are host-side diagnostic evidence, not official product-channel artifacts. Real Revit and clean Windows workstation acceptance remain open.

## Practical acceptance package audit — 2026-12-04

- Developer Center 0.6.7: successful run [47384475363](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47384475363), artifact 15866780578.
- WFAS_Tools Alpha: successful run [47383935142](https://github.com/avdeev-dev/Revit_WSAFTools-public/actions/runs/47383935142), 4/4 exact paired loader checks.
- PBCord isolated candidate: successful run [47385172817](https://github.com/avdeev-dev/Revit_PBCord-public/actions/runs/47385172817), 4/4 lifecycle and paired-package jobs. Corrected independent loader 0.7.2. Main untouched, draft PR [#1](https://github.com/avdeev-dev/Revit_PBCord-public/pull/1).
- Unchanged Calculations 0.6.6: four previously verified archives from run 47362546408.
- Locally assembled practical acceptance ZIP, 20 product archives, 8 identical-loader pairs, 527 internal hash rows and 82 bundle hash rows verified. SHA256: `F20B825E15F85EA5EED40439C6D3A5FD847E5A8C7DA2709DC902211669C0953E`. The ZIP is assembled from the linked CI artifacts; it is not a GitHub release artifact.
- Dedicated actual-pair package-validator and PEReader workflow [47386002091](https://github.com/avdeev-dev/Revit_WSAFCore-public/actions/runs/47386002091) in progress at this checkpoint (2024/2025 cases passed, 2026/2027 pending).
- Live Revit and clean-workstation acceptance not yet performed. No Stable releases or tags.
