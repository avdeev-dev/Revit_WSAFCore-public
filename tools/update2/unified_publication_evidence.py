"""Read-only Update 3 administrator evidence preflight. Never publishes.

The named workflow/jobs/artifacts are a contract for future product integration.
Candidate or legacy builds cannot satisfy it. Full inner ZIP verification and
the guarded publication transaction remain separate mandatory steps.
"""
import argparse
import base64
import io
import json
import re
import stat
import subprocess
import tempfile
import zipfile
from pathlib import Path

from update2_package import MAX_FILE, sha
from publish_folder import read, require, version

REPOS = {
    "WFAS_Tools": "avdeev-dev/Revit_WSAFTools-public",
    "WFAS_Calculations": "avdeev-dev/Revit_WSAFCalculations-public",
    "PBCord": "avdeev-dev/Revit_PBCord-public",
}
YEARS = (2024, 2025, 2026, 2027)
WORKFLOW = ".github/workflows/update3-build.yml"
MAX_ARTIFACT = MAX_FILE + 1024 * 1024


def api(repo, path):
    require(repo in REPOS.values(), "Unknown repository")
    return json.loads(subprocess.check_output(
        ["gh", "api", "--method", "GET", f"repos/{repo}/{path}"],
        text=True, encoding="utf-8", timeout=60))


def sha_ok(value):
    return isinstance(value, str) and re.fullmatch(r"[0-9a-f]{40}", value) is not None


def positive_int(value):
    return type(value) is int and value > 0


def complete_page(result, key):
    rows = result[key]
    require(isinstance(rows, list) and result["total_count"] == len(rows)
            and len(rows) <= 100, "Incomplete or oversized evidence page")
    return rows


def main_sha(repo, get):
    ref = get(repo, "git/ref/heads/main")
    obj = ref["object"]
    require(ref["ref"] == "refs/heads/main" and obj["type"] == "commit"
            and sha_ok(obj["sha"]), "Invalid main reference")
    return obj["sha"]


def artifact_name(product, year, attempt):
    return f"Update3-{product}-Revit{year}-attempt{attempt}"


def collect(product, run_id, get=api):
    require(product in REPOS and positive_int(run_id), "Invalid product or run ID")
    repo = REPOS[product]
    head = main_sha(repo, get)
    run_path = f"actions/runs/{run_id}"
    run = get(repo, run_path)
    attempt = run["run_attempt"]
    require(run["id"] == run_id and positive_int(attempt)
            and run["path"] == WORKFLOW and run["head_branch"] == "main"
            and run["head_sha"] == head and run["event"] in {"push", "workflow_dispatch"}
            and run["status"] == "completed" and run["conclusion"] == "success"
            and run["repository"]["full_name"] == repo
            and run["head_repository"]["full_name"] == repo, "Unverified Update 3 main run")
    content = get(repo, f"contents/VERSION.txt?ref={head}")
    require(content["type"] == "file" and content["encoding"] == "base64"
            and 0 < content["size"] <= 64, "Invalid source version file")
    raw = base64.b64decode("".join(content["content"].split()), validate=True)
    require(len(raw) == content["size"], "Version file size mismatch")
    v = raw.decode("ascii").rstrip("\r\n")
    version(v)
    require(raw in (v.encode("ascii"), (v+"\n").encode("ascii"),
                    (v+"\r\n").encode("ascii")), "Noncanonical source version")

    jobs = complete_page(get(repo, f"{run_path}/attempts/{attempt}/jobs?per_page=100"), "jobs")
    require(jobs and all(j["status"] == "completed" and j["conclusion"] == "success"
                         and j["head_sha"] == head and j["run_id"] == run_id
                         for j in jobs), "Unsuccessful or foreign job")
    artifacts = complete_page(get(repo, f"{run_path}/artifacts?per_page=100"), "artifacts")
    evidence = []
    for y in YEARS:
        matched_jobs = [j for j in jobs if j["name"] == f"Update3 / Revit {y}"]
        require(len(matched_jobs) == 1 and positive_int(matched_jobs[0]["id"]),
                "Missing or duplicate year job")
        matches = [a for a in artifacts if a["name"] == artifact_name(product, y, attempt)]
        require(len(matches) == 1, "Missing or duplicate year artifact")
        a = matches[0]
        digest = a.get("digest")
        require(positive_int(a["id"]) and positive_int(a["size_in_bytes"])
                and a["size_in_bytes"] <= MAX_ARTIFACT and a["expired"] is False
                and isinstance(digest, str) and re.fullmatch(r"sha256:[0-9a-f]{64}", digest),
                "Invalid artifact metadata")
        owner = a["workflow_run"]
        require(owner["id"] == run_id and owner["head_sha"] == head
                and owner["head_branch"] == "main", "Foreign artifact")
        evidence.append({"year": y, "job": matched_jobs[0]["id"], "artifact": a["id"],
                         "size": a["size_in_bytes"], "digest": digest})
    require(len({a["artifact"] for a in evidence}) == 4
            and len({a["job"] for a in evidence}) == 4, "Repeated artifact or job identity")
    require(main_sha(repo, get) == head and get(repo, run_path) == run,
            "Source or run changed while collecting evidence")
    return {"product": product, "repository": repo, "version": v, "commit": head,
            "run": run_id, "attempt": attempt, "artifacts": evidence}


def verify_bundle(path, evidence, row):
    # The caller supplies the original downloaded Actions artifact ZIP, not a
    # re-zipped directory. The API's digest binds the exact outer bytes.
    data = read(Path(path), MAX_ARTIFACT)
    require(len(data) == row["size"] and "sha256:" + sha(data) == row["digest"],
            "Actions artifact bytes do not match GitHub evidence")
    product, v, y = evidence["product"], evidence["version"], row["year"]
    stem = f"{product}-v{v}-Revit{y}"
    descriptor_name, archive_name = stem + "-release.txt", stem + ".zip"
    with zipfile.ZipFile(io.BytesIO(data)) as bundle:
        infos = bundle.infolist()
        require(len(infos) == 2 and {i.filename for i in infos} == {descriptor_name, archive_name},
                "Unexpected artifact contents")
        for i in infos:
            kind = stat.S_IFMT(i.external_attr >> 16)
            cap = 4096 if i.filename == descriptor_name else MAX_FILE
            require(kind in (0, stat.S_IFREG) and not i.is_dir()
                    and not (i.external_attr & 0x410) and not (i.flag_bits & 1)
                    and 0 < i.file_size <= cap, "Invalid artifact entry")
        descriptor = bundle.read(descriptor_name)
        archive = bundle.read(archive_name)
    rows = descriptor.decode("ascii").split("\n")
    require(len(rows) == 5 and rows[0] == "WFAS-UPDATE-3-RELEASE-1"
            and rows[1] == "v"+v and rows[2] == evidence["commit"] and rows[4] == "",
            "Wrong Update 3 descriptor source")
    fields = rows[3].split("|")
    require(len(fields) == 9 and fields[:3] == [product, str(y), v]
            and all(re.fullmatch(r"[0-9a-f]{64}", h) for h in fields[3:8])
            and re.fullmatch(r"[1-9][0-9]*", fields[8]) and int(fields[8]) <= 2147483647
            and sha(archive) == fields[3], "Wrong descriptor identity or inner archive hash")
    # The full PackageVerifier (layout, internal hashes, PE restrictions)
    # must still run before publication. These are provenance-bound bytes.
    return descriptor, archive


def verify_approved(product, run_id, approval, bundles, get=api):
    evidence = collect(product, run_id, get)
    require(isinstance(approval, dict) and approval.get("explicitApproval") is True
            and approval.get("liveAccepted") is True
            and approval == {"explicitApproval": True, "liveAccepted": True, "evidence": evidence},
            "Approval must bind exact current evidence and real acceptance")
    require(set(bundles) == set(YEARS), "Exactly four original artifact ZIPs required")
    result = {row["year"]: verify_bundle(bundles[row["year"]], evidence, row)
              for row in evidence["artifacts"]}
    require(collect(product, run_id, get) == evidence, "Evidence changed during verification")
    return result


def _run_package_checks(packages, layouts, verifier, rehearse=False):
    # Stage private snapshots of provenance-bound bytes; no input path comes
    # from an archive. Rehearsal has no destination argument.
    with tempfile.TemporaryDirectory(prefix="wfas-update3-check-") as temporary:
        for y in YEARS:
            layout = layouts[y]
            require(isinstance(layout, (list, tuple)) and 4 <= len(layout) <= 127
                    and all(isinstance(p, str) and p and len(p) <= 200 for p in layout),
                    "Invalid reviewed package layout")
            manifest, archive = packages[y]
            desc_path, zip_path = Path(temporary)/f"{y}.txt", Path(temporary)/f"{y}.zip"
            desc_path.write_bytes(manifest)
            zip_path.write_bytes(archive)
            mode = ["--rehearse-folder"] if rehearse else []
            completed = subprocess.run(
                ["dotnet", str(verifier), *mode, str(desc_path), str(zip_path), *layout],
                check=False, timeout=120)
            require(completed.returncode == 0, f"Package {'rehearsal' if rehearse else 'check'} failed for Revit {y}")


def verify_approved_packages(product, run_id, approval, bundles, layouts, verifier_dll, get=api):
    """Read-only admin gate for all four provenance-bound packages.

    layouts and verifier_dll are trusted local admin inputs, selected from
    reviewed pinned source, NOT from a downloaded artifact or its manifest.
    No destination writes, no publication, and no claim of Revit/PE acceptance.
    """
    require(isinstance(layouts, dict) and set(layouts) == set(YEARS),
            "Four independently reviewed layouts required")
    verifier = Path(verifier_dll).resolve(strict=True)
    require(verifier.is_file() and verifier.name == "Update3PackageCheck.dll",
            "Trusted package verifier DLL required")
    expected = approval.get("evidence") if isinstance(approval, dict) else None
    packages = verify_approved(product, run_id, approval, bundles, get)
    _run_package_checks(packages, layouts, verifier)
    require(collect(product, run_id, get) == expected,
            "Evidence changed during full package verification")
    return packages


def rehearse_approved_folder(product, run_id, approval, bundles, layouts, verifier_dll, get=api):
    """Exercise the real folder transaction only in disposable local directories.

    All four full checks must succeed BEFORE the first rehearsal. No SMB or
    employee destination can be supplied. Never a real publication receipt.
    """
    require(isinstance(layouts, dict) and set(layouts) == set(YEARS)
            and all(isinstance(layouts[y], (list, tuple)) for y in YEARS),
            "Four independently reviewed layouts required")
    frozen = {y: tuple(layouts[y]) for y in YEARS}
    verifier = Path(verifier_dll).resolve(strict=True)
    packages = verify_approved_packages(product, run_id, approval, bundles, frozen, verifier, get)
    expected = approval["evidence"]
    require(collect(product, run_id, get) == expected, "Evidence changed before rehearsal")
    _run_package_checks(packages, frozen, verifier, rehearse=True)
    require(collect(product, run_id, get) == expected, "Evidence changed during rehearsal")
    return {"status": "rehearsed-local-only", "years": list(YEARS)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--product", choices=sorted(REPOS), required=True)
    parser.add_argument("--run", type=int, required=True)
    args = parser.parse_args()
    print(json.dumps(collect(args.product, args.run), indent=2, sort_keys=True))
