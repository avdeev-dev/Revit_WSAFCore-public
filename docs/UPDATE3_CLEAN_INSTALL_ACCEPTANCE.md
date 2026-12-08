# Update 3.0 — clean-install acceptance checkpoint (2026-12-08)

Owner decision: do not migrate Update 2 installed state, channels, queues or old version stores. First adoption is a deliberate clean installation, with Revit closed, on a clean Windows profile or test workstation. Preserve previous source history and do not automatically delete existing installations, user settings or stores. The Update3 first-install BAT remains fail-closed when existing installations are detected. No compatibility shim, old store conversion, branch promotion or employee deployment is authorized by this checkpoint.

## Exact Revit 2024 pilot inputs

All sources are the public candidate repositories, branch dev/unified-development-2.0. Core vendored pin: 7723fbf9fe2647bdcb2a82df57a24b160a7dba92.

| Product | Version | Exact product commit | Actions run | Artifact ID | Original Actions ZIP SHA256 |
|---|---|---|---|---|---|
| WFAS_Tools | 4.7.9 | 42fbc50f76a71640d6535ae62b9993b940c031d5 | 48149354569 | 16210242888 | fff41944618168bd30cf016504385acf13ecd0416f54c4a3ce8abde81d8ff6df |
| PBCord | 0.7.24 | 87839a9d24c8625b39a916a40ade32f77d7fc9a9 | 48149428315 | 16209092442 | 163eaa0909611fa9d5635fd03e103948615f752da3b1d110516a0512ae852b74 |
| WFAS_Calculations | 0.6.8 | 9599bc08f7e9ba330278386855d37877d8780c7d | 48149451613 | 16209423499 | 007a43bd7a50a6f0c1529aa289e0004030a8991a8b9c75d2164b3b1bc51a4537 |

## Actual offline verification and assembly

The three original Actions archives were downloaded and independently hashed. The eight-file installer inventory for each product, nested first-install ZIP digest, equality of nested installer and outer artifact file bytes, exact descriptor schema/product/year/version/commit/hot contract, four-file seed inventory, archive/Bootstrap/Loader/Core/non-hot digest, manifest identity and PE signatures passed an independent Python acceptance-kit verifier. The existing CI C# package/PE checks and Windows BAT smoke remain separate evidence; this Python check is not a substitute for them.

36/36 negative cases (12 per product) were rejected: original artifact mutation, wrong product/year/schema/commit, mutated seed ZIP, wrong dependency digest, extra EXE, traversal entry, missing DLL, changed DLL with recalculated archive digest, and case-insensitive duplicate name. Both new output ZIPs passed readback.

Produced in the acceptance session (not GitHub Releases, not employee-ready):
- WFAS_Update3_Revit2024_CleanInstall_PILOT.zip: SHA256 827d0714e448377779ce6f1238327b40374c8416604bfd970f24cc0a3c87b723. Contains all three original unchanged installers, separately scoped product folders, Russian instructions, VERIFY_REPORT.json and bundle checksums.
- WFAS_Update3_Revit2024_LOCAL_UPDATE_BASELINE.zip: SHA256 3c22ada3394686990a4767feb0f90feb3420938fac99a19c3ad10d99e30be223. Contains exact original seed archives and descriptors, arranged as LOCAL_UPDATE/<product>/Revit2024/<version>/<product>-v<version>-Revit2024.zip and -release.txt, with matching latest.txt. No version, digest, source commit or DLL modification. Intended only for isolated baseline folder-source acceptance. An already installed identical version correctly offers no newer version.

The output archives are conversation artifacts, not committed binary files. Product branches and product VERSION files remain unchanged. No live SMB folder or release was written.

## Acceptance gates

1. Install the three original BATs on a clean Windows profile with Revit closed; stop on any installation failure. Confirm one manifest per product and all three ribbons and update windows in Revit 2024. Exercise engineering commands only on a model copy.
2. Select the common LOCAL_UPDATE folder in each window. Validate identical baseline detection, inaccessible folder and source-switch handling.
3. Prepare a separate, newer, genuinely compiled test version for each product. Preserve exact Bootstrap and Loader bytes plus non-hot digest for a hot-only test. Do not forge versions or change hashes to simulate an upgrade. Test actual hot command activation, rollback, next-start update and failure recovery.
4. Bootstrap 3-to-3 replacement, when a future incompatible Bootstrap changes, is a separate closed-Revit full-install/repair feature, not a legacy Update2 migration. Never overwrite loaded assemblies. Test interruption, backup restoration, and stale installer lock handling before employee release. For current first adoption no legacy upgrade/repair path is required.
5. Joint host acceptance, memory pressure/repeated updates, Windows path/permission failures, real SMB and publication approval remain open. Do not claim these passed on the basis of offline checks or CI compilation.

No live Revit execution, new .NET build, GitHub Release publication or employee rollout took place in this checkpoint.
