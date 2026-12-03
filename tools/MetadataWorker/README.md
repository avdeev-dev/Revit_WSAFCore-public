# WFAS Metadata Worker — Revit 2024 candidate

Separate x64 .NET Framework 4.8 executable. It links the exact common PE reader and contract policy, using System.Reflection.Metadata 10.0.11 (net462 asset compatible with net48) only in the worker process. No Revit API, no candidate assembly execution, no SDK on employee PCs. Build/dependency review on a trusted Windows developer machine:
```cmd
dotnet restore tools\MetadataWorker\MetadataWorker.csproj
dotnet build tools\MetadataWorker\MetadataWorker.csproj -c Release --no-restore
tools\MetadataWorker\bin\Release\net48\WFAS.MetadataWorker.exe --self-test
```
Review generated packages.lock.json, transitive versions, licenses, vulnerability results and output binaries; commit the reviewed lock separately and require --locked-mode for accepted builds. Lock not generated yet. Keep entire accepted executable/config/dependency closure in a product-private subdirectory; never copy worker dependency DLLs into Revit's probing directory. No worker binary or dependency is shipped yet.

## Protocol WFASPE1 (candidate)
One request per process, no command-line file paths. stdin is ASCII WFASPE1 followed by LF, product byte 1=Tools/2=PBCord, mode byte 0=initial/1=strictly newer/2=rollback compatibility, then three frames (signed little-endian Int32 length and exact bytes): loader, baseline, candidate. Each frame 1..64 MiB except empty baseline required only for initial mode. EOF required after candidate. Worker compares unified contract, year 2024, product names, version, legacy Tools fingerprint/PBCord revision and direct references against supplied baseline. Exit 0 and exactly one ASCII line WFASPE1 OK <loader SHA256 uppercase> <baseline SHA256 uppercase or -> <candidate SHA256 uppercase> <four-part version>. Invalid request or rejected evidence returns exit 1 and fixed stderr WFASPE1 REJECT. No trust in caller-provided bytes inferred. No full dependency/ABI/IL validation.

Before integrating into a Revit loader: independently approve and bind every worker executable/config/dependency hash, choose fixed absolute trusted install path, reject reparse points, prevent uncontrolled CLR startup/probing overrides, use no shell, bound stdin/stdout/stderr, enforce one deadline for I/O and process exit, kill on timeout, compare all three output hashes to retained private bytes, and fail closed on missing worker or any disagreement. Capture baseline from exact previously activated bytes (not reread mutable installed core); preserve loader identity evidence and rollback history checks. No execution authorization from the worker or mode 2. Run outside the Revit UI thread or with a reviewed bounded scheduling adapter; do not hold Revit transactions while waiting. Review signed package layout, installer snapshots/rollback, Developer Center, co-installation, memory (up to 192 MiB input plus parser overhead), latency and worker integrity before deploying. Public activation remains disabled; current 2024 loaders unchanged. No claim of hostile local user isolation: separate process isolates library loading, not security privileges. No compilation or self-test executed in current environment.

## Client transport candidate
MetadataWorkerClient (optional shared source) validates an independently supplied exact flat executable/config/DLL closure, rejects additional files and reparse points, holds read-sharing file handles through process execution, requires a fixed local Windows drive and expected product loader directory, launches without a shell or inherited CLR environment variables, transfers bounded binary frames, drains stdout/stderr concurrently with 512-byte limits each, and applies a shared 30-second I/O/exit deadline plus bounded termination cleanup. Response must be canonical, exit 0 with empty stderr, and match all three input hashes and a positive four-part version; input hashes rechecked on return. No trust pins provisioned, no production caller, no queue or install activation. Process launch and local hash reads are not hard real-time bounded, file locks do not prevent arbitrary hostile same-user/administrator modifications, and process termination can fail. The transport must be invoked outside the UI thread; caller must preserve exact private baseline/candidate bytes and recheck current session and activation policy. Offline protocol and closure fixtures linked into MetadataInspection self-test; actual subprocess/Windows tests still needed.

## Candidate package layout and review handoff

The developer-only `package_worker.py` prepares an isolated worker subtree; it never
installs it or changes an existing product package. Python 3.8+ is required only on
the build/review machine. Supported targets:
- Tools 2024: `VKiPT_Utilities/MetadataWorker/`
- PBCord 2024: `PBCord/MetadataWorker/`

No worker for Calculations or 2025–2027. Prepare a clean flat runtime output from the
reviewed, locked net48 x64 build: exact executable, generated .exe.config and all
required runtime DLLs, no PDB/XML/docs/subdirectories. Do not select dependencies
by guessing names; inspect the actual resolved dependency closure and test it on a
clean Windows .NET Framework 4.8 machine. Keep review evidence outside the worker.

```text
python tools/MetadataWorker/package_worker.py self-test
python tools/MetadataWorker/package_worker.py inventory CLEAN_RUNTIME > candidate-pins.txt
python tools/MetadataWorker/package_worker.py stage CLEAN_RUNTIME APPROVED_PINS NEW_STAGE --product WFAS_Tools --year 2024
```

Inventory output is **untrusted evidence**, not a trust root. Review the build
commit, locked NuGet closure, licenses, vulnerability results, Windows self-test,
binary/config content and exact hashes independently before provisioning approved
pins. Do not automatically rename inventory to approved pins or read trust pins
from the installed worker directory. Pin format is uppercase SHA256, pipe, exact
filename, LF; sorted by filename, no BOM. The staging helper checks exact membership,
case collisions, reparse points, count/size limits, and hashes of copied bytes.
It requires a fresh output root and rejects existing destinations. It is not
a security boundary against a hostile process racing filesystem operations.
The synthetic self-tests are not executable/CLR/dependency acceptance.

Future integration requires a coordinated package schema migration: append the
complete worker subtree before computing the recursive product SHA256SUMS.txt,
validate exact membership in product and Developer Center ZIP inspectors,
and include the subtree in full-install staging, verification, backup and rollback.
Worker changes are loader-side changes requiring closed-Revit full installation;
do not include them in a core-only hot queue request. A missing, extra or changed
worker file must prevent new 2024 hot activation. Existing installed worker-free
packages must continue to be treated as legacy and require a closed-Revit migration.
Do not place the worker dependency DLLs next to the Revit loader or copy them
into 2025–2027 packages. Bind approved pins independently into the accepted
loader/installer trust policy, not into a mutable unsigned worker-local file.
The product builders, installers, rollback handlers and public inspectors remain
unchanged pending the real worker build and coordinated acceptance. No public
activation, release, version bump or dependency lock approval is performed here.

## Reproducible build evidence candidate

Use the manually dispatched **MetadataWorker build evidence** workflow on the private development repository, or use a trusted Windows developer machine with Git, Python and exact .NET SDK 10.0.404:
```powershell
python tools/MetadataWorker/build_worker.py --commit (git rev-parse HEAD) --mode review --output C:\Temp\wfas-worker-review
```
Output must be a new directory outside the checkout. The builder copies only fixed tracked source paths from the exact clean checked-out commit, uses a scoped public-only NuGet configuration and isolated package cache, audits direct/transitive dependencies (NU1900–NU1905 fail), creates a candidate lock in review mode and repeats restore in locked mode. It builds and runs the Worker self-test twice in separate source paths, with a fixed compiler and mapped paths; exact runtime hashes must match. A real Windows run is still required. Equal outputs on one machine do not prove cross-machine reproducibility. The review report lists dependency versions and declared licenses; manual verification of licenses/redistribution, security and runtime files remains mandatory.

Review mode never edits the repository or generates an approved pin table. After reviewing actual lock content, commit that lock in a separate reviewed change, then use `--mode locked` (fails if committed lock missing). Artifact inventory is candidate evidence only. Independently accept the exact artifact and pin it in product trust policy before packaging. The workflow has no push/PR trigger, signing secrets, release write permission or auto publication; unreviewed binaries are uploaded only in a private repository. Public locked builds can test without publishing these artifacts. No workflow dispatched by this change.
