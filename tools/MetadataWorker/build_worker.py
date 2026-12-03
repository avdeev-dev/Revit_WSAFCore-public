#!/usr/bin/env python3
"""Build a review-only worker from one exact Git commit on trusted Windows."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET

import package_worker

SDK = "10.0.404"
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
REL = Path("tools/MetadataWorker")
SOURCES = (
    "tools/MetadataWorker/MetadataWorker.csproj",
    "tools/MetadataWorker/Program.cs",
    "tools/MetadataWorker/IsExternalInit.cs",
    "tools/MetadataWorker/global.json",
    "tools/MetadataWorker/NuGet.Config",
    "platform/optional/Metadata/HotContractPeGate.cs",
    "platform/src/WFAS.HotUpdate/HotContractPolicy.cs",
)
LOCK = REL / "packages.lock.json"


def git(*args):
    return subprocess.check_output(["git", "-C", str(ROOT), *args], timeout=30)


def snapshot(commit, dest):
    for name in SOURCES:
        target = dest / name
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(git("show", commit + ":" + name))


def run(args, cwd, env, log, timeout=600):
    result = subprocess.run([str(x) for x in args], cwd=cwd, env=env,
                            capture_output=True, timeout=timeout, check=False)
    with log.open("ab") as stream:
        stream.write(result.stdout + b"\n" + result.stderr + b"\n")
    if result.returncode:
        raise RuntimeError("Build step failed; see private build log.")
    return result


def lock_target(document):
    if type(document.get("version")) is not int or document["version"] != 1:
        raise ValueError("Unexpected lock format")
    frameworks = document["dependencies"]
    if not isinstance(frameworks, dict):
        raise ValueError("Invalid lock framework set")
    targets = [name for name in frameworks if name in ("net48", ".NETFramework,Version=v4.8")]
    if len(targets) != 1 or len(frameworks) > 2:
        raise ValueError("Expected exactly one net48 dependency group")
    target = targets[0]
    for name, group in frameworks.items():
        if name != target and (name != target + "/win-x64" or not isinstance(group, dict) or group):
            raise ValueError("Unexpected or nonempty runtime dependency group")
    packages = frameworks[target]
    if not isinstance(packages, dict) or not 1 <= len(packages) <= 128:
        raise ValueError("Unexpected dependency count")
    return target, packages


def verify_nuget_package(project, package, expected_hash, env, log):
    # Signed nupkg archive SHA512 is not NuGet's canonical contentHash.
    result = run(["dotnet", "nuget", "verify", str(package), "--all", "--verbosity", "normal",
                  "--configfile", str(project / "NuGet.Config")], project, env, log)
    matches = re.findall(r"^[ \t]*Content Hash:[ \t]*([A-Za-z0-9+/]{86}==)[ \t]*\r?$",
                         result.stdout.decode("utf-8-sig"), re.MULTILINE | re.IGNORECASE)
    if matches != [expected_hash]:
        raise ValueError("NuGet verified content hash differs from lock or is missing")
    with package.open("rb") as stream:
        return base64.b64encode(hashlib.file_digest(stream, "sha512").digest()).decode("ascii")


def dependency_report(lock, cache, env, log):
    document = json.loads(lock.read_text(encoding="utf-8-sig"))
    target, packages = lock_target(document)
    frameworks = document["dependencies"]
    report = []
    for name, info in sorted(packages.items()):
        version = info["resolved"]
        if not re.fullmatch(r"[A-Za-z0-9_.-]+", name) or not re.fullmatch(r"[A-Za-z0-9_.+-]+", version):
            raise ValueError("Unsafe dependency identity")
        if len(base64.b64decode(info["contentHash"], validate=True)) != 64:
            raise ValueError("Unexpected NuGet content hash")
        if name in (".", "..") or version in (".", ".."):
            raise ValueError("Unsafe dependency identity")
        folder = package_worker.ordinary(cache / name.lower() / version.lower(), True)
        nuspec = package_worker.ordinary(folder / (name.lower() + ".nuspec"))
        package = package_worker.ordinary(folder / (name.lower() + "." + version.lower() + ".nupkg"))
        archive_hash = verify_nuget_package(lock.parent, package, info["contentHash"], env, log)
        node = ET.parse(nuspec).getroot().find(".//{*}metadata")
        if node is None:
            raise ValueError("Missing NuGet metadata")
        license_node = node.find("{*}license")
        report.append({"id": name, "version": version, "type": info["type"],
                       "contentHash": info["contentHash"], "archiveSha512": archive_hash,
                       "signatureVerification": "passed",
                       "licenseType": license_node.get("type") if license_node is not None else None,
                       "license": license_node.text if license_node is not None else None,
                       "licenseUrl": node.findtext("{*}licenseUrl")})
    return {"target": target, "runtimeGroup": target + "/win-x64" if target + "/win-x64" in frameworks else None,
            "packages": report, "licenseReview": "required"}


def compile_snapshot(root, cache, lock, output, env, log):
    project = root / REL
    lock_path = project / "packages.lock.json"
    if lock is not None:
        lock_path.write_bytes(lock)
    dotnet = ["dotnet"]
    actual = run(dotnet + ["--version"], project, env, log, 30).stdout.decode().strip()
    if actual != SDK:
        raise ValueError("Unexpected .NET SDK: " + actual)
    restore = dotnet + ["restore", "MetadataWorker.csproj", "--configfile", "NuGet.Config",
                        "--packages", str(cache), "--use-lock-file", "--no-http-cache"]
    if lock is None:
        run(restore, project, env, log)
        lock = lock_path.read_bytes()
    run(restore + ["--locked-mode"], project, env, log)
    if lock_path.read_bytes() != lock:
        raise ValueError("Locked restore changed dependency lock")
    if any(x in str(root) for x in ",=;"):
        raise ValueError("Build path contains MSBuild delimiters")
    # Keep compiler outputs within the mapped source root; the two raw
    # output paths must have the same logical name under PathMap.
    compiled = root / "compiled"
    if compiled.exists():
        raise ValueError("Compiler output directory must be new")
    run(dotnet + ["build", "MetadataWorker.csproj", "-c", "Release", "--no-restore",
                  "--no-incremental", "-o", str(compiled), "-p:ContinuousIntegrationBuild=true",
                  "-p:PathMap=" + str(root) + "=/_/wfas"], project, env, log)
    output.mkdir()
    for entry in compiled.iterdir():
        entry = package_worker.ordinary(entry)
        if package_worker.allowed(entry.name):
            shutil.copyfile(entry, output / entry.name)
        elif entry.suffix.lower() not in (".pdb", ".xml"):
            raise ValueError("Unexpected compiler output")
    pins = package_worker.scan(output)
    result = run([output / package_worker.EXE, "--self-test"], output, env, log, 30)
    if result.stdout.replace(b"\r\n", b"\n") != b"WFASPE1 SELFTEST OK\n" or result.stderr:
        raise ValueError("Unexpected worker self-test response")
    if package_worker.scan(output) != pins:
        raise ValueError("Worker self-test altered runtime files")
    return lock, pins


def build(commit, mode, destination):
    if os.name != "nt":
        raise RuntimeError("Worker evidence requires Windows .NET Framework 4.8")
    if not re.fullmatch(r"[0-9a-f]{40}", commit) or git("rev-parse", "HEAD").decode().strip() != commit:
        raise ValueError("Expected exact checked-out commit")
    if git("status", "--porcelain", "--untracked-files=no").strip():
        raise ValueError("Tracked source checkout is not clean")
    destination = Path(os.path.abspath(destination))
    if destination == ROOT or ROOT in destination.parents:
        raise ValueError("Evidence output must be outside source checkout")
    package_worker.ordinary(destination.parent, True)
    destination.mkdir()
    log = destination / "private-build.log"
    env = os.environ.copy()
    # Do not let an inherited package cache or an HTTP credential provider select dependencies.
    for key in list(env):
        if key.upper().startswith(("NUGET_", "VSS_NUGET_", "ARTIFACTS_CREDENTIALPROVIDER_")):
            env.pop(key)
    env.update(DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
               DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", DOTNET_CLI_UI_LANGUAGE="en-US")
    with tempfile.TemporaryDirectory(prefix="wfas-worker-") as temp:
        temp = Path(temp)
        cache = temp / "packages"
        env["NUGET_PACKAGES"] = str(cache)
        env["DOTNET_CLI_HOME"] = str(temp / "cli")
        first, second = temp / "source-a", temp / "source-b"
        snapshot(commit, first)
        snapshot(commit, second)
        lock = git("show", commit + ":" + LOCK.as_posix()) if mode == "locked" else None
        lock, pins = compile_snapshot(first, cache, lock, temp / "runtime-a", env, log)
        same_lock, same_pins = compile_snapshot(second, cache, lock, temp / "runtime-b", env, log)
        if lock != same_lock or pins != same_pins:
            print("Reproducibility comparison: dependency locks " +
                  ("equal" if lock == same_lock else "different"), flush=True)
            for name in sorted(set(pins) | set(same_pins)):
                left, right = pins.get(name), same_pins.get(name)
                if left != right:
                    # Only filenames, sizes, digests; never raw bytes, paths or private logs.
                    a = (temp / "runtime-a" / name)
                    b = (temp / "runtime-b" / name)
                    print("DIFF " + name + " a=" + str(left) +
                          " (" + str(a.stat().st_size if a.is_file() else 0) + " bytes)" +
                          " b=" + str(right) +
                          " (" + str(b.stat().st_size if b.is_file() else 0) + " bytes)", flush=True)
                    if a.is_file() and b.is_file():
                        data_a, data_b = a.read_bytes(), b.read_bytes()
                        first_diff = next((i for i, (x, y) in enumerate(zip(data_a, data_b))
                                           if x != y), min(len(data_a), len(data_b)))
                        print("First differing byte offset: " + str(first_diff), flush=True)
            raise ValueError("Independent source paths produced different runtime bytes")
        review = dependency_report(first / LOCK, cache, env, log)
        shutil.copytree(temp / "runtime-a", destination / "runtime")
        if package_worker.scan(destination / "runtime") != pins:
            raise ValueError("Evidence copy changed")
        (destination / "candidate-pins.txt").write_bytes(package_worker.canonical(pins))
        (destination / "packages.lock.json").write_bytes(lock)
        (destination / "dependency-review.json").write_text(json.dumps(review, indent=2) + "\n", encoding="utf-8")
    evidence = {"schema": "WFAS-WORKER-BUILD-1", "sourceCommit": commit, "sdk": SDK,
                "mode": mode, "target": "net48/x64", "lockedRestore": True,
                "nugetAudit": "all; warnings are errors", "workerSelfTest": "passed twice",
                "twoPathByteComparison": "equal", "status": "review-only",
                "releaseApproved": False, "runtimeAcceptance": False}
    (destination / "build-evidence.json").write_text(json.dumps(evidence, indent=2) + "\n", encoding="utf-8")
    print("Review-only worker build complete; publisher approval and Revit acceptance still required.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--mode", choices=("review", "locked"), default="locked")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    build(args.commit, args.mode, args.output)


if __name__ == "__main__":
    main()
