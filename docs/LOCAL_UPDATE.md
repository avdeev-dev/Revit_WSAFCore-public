# LOCAL_UPDATE candidate export

For each product and Revit year, the candidate build produces a separate
GitHub Actions artifact named <product>-LOCAL_UPDATE-CANDIDATE-Revit<year>-attempt<n>.
The archive expands to LOCAL_UPDATE/<product>/Revit<year>/latest.txt and a
version directory with the two canonical release files.

The existing verified first-install seed archive is reused byte-for-byte; no
recompression or DLL mutation. LocalUpdateExport.cs is the shared CI-only
export source, vendored into each product's Verify project. It checks the
folder through the actual Update3 client, checks that the identical installed
version is not offered again, and checks all downloaded package files.
It writes only into a fresh build output and cannot select a server destination.
CI must complete before candidate artifacts are used.

Candidates are NOT production releases. Do not copy their pointer into the
employee share. Existing version numbers are retained for these packaging
tests; different bytes under the same installed version are intentionally
rejected by Update3. Before an actual update, increment each affected product
version, build all required years, and obtain live acceptance.

Production publication remains guarded by exact main SHA, independently
verified GitHub evidence, reviewed layouts, explicit approval and live
acceptance. A future Developer Center adapter must enforce these checks,
not use the old Alpha/Stable publication commands. The local export is not
that adapter. Employee computers require no Python, PowerShell, SDK or EXE.
