"""Synthetic API evidence and real artifact ZIPs. No GitHub or SMB writes."""
import base64
import copy
import io
import tempfile
import sys
from unittest.mock import patch
import zipfile
from pathlib import Path

import unified_publication_evidence as m
from update2_package import sha, produce


def run(verifier=None):
    product, commit, v, run_id, attempt = "WFAS_Tools", "a"*40, "5.0.0", 123, 2
    repo = m.REPOS[product]
    run_path = f"actions/runs/{run_id}"
    raw = (v+"\n").encode("ascii")
    responses = {
        "git/ref/heads/main": {"ref": "refs/heads/main", "object": {"type": "commit", "sha": commit}},
        run_path: {"id": run_id, "run_attempt": attempt, "path": m.WORKFLOW,
                   "head_branch": "main", "head_sha": commit, "event": "push",
                   "status": "completed", "conclusion": "success",
                   "repository": {"full_name": repo}, "head_repository": {"full_name": repo}},
        f"contents/VERSION.txt?ref={commit}": {"type": "file", "encoding": "base64",
                                               "size": len(raw), "content": base64.b64encode(raw).decode()},
    }
    jobs = [{"id": y, "name": f"Update3 / Revit {y}", "status": "completed",
             "conclusion": "success", "head_sha": commit, "run_id": run_id} for y in m.YEARS]
    jobs_path = f"{run_path}/attempts/{attempt}/jobs?per_page=100"
    artifacts_path = f"{run_path}/artifacts?per_page=100"
    responses[jobs_path] = {"total_count": 4, "jobs": jobs}
    artifacts = []
    responses[artifacts_path] = {"total_count": 4, "artifacts": artifacts}

    def get(r, path):
        assert r == repo
        return copy.deepcopy(responses[path])

    def reject(fn, label):
        try:
            fn()
        except (ValueError, OSError):
            print("PASS unified evidence: " + label)
        else:
            raise AssertionError(label)

    with tempfile.TemporaryDirectory() as tmp:
        bundles = {}
        for y in m.YEARS:
            stage = Path(tmp)/f"stage-{y}"
            stage.mkdir()
            layout = ["Bootstrap.dll", "Loader.dll", "Core.dll", "Product.addin"]
            for p in layout:
                (stage/p).write_bytes(b"MZfixture" if p.endswith(".dll") else b"<RevitAddIns/>")
            archive_path, desc_path = produce(stage, Path(tmp)/f"out-{y}", product, y, v,
                                             None, commit, 2, *layout, unified=True)
            archive, desc = archive_path.read_bytes(), desc_path.read_bytes()
            stem = f"{product}-v{v}-Revit{y}"
            out = io.BytesIO()
            with zipfile.ZipFile(out, "w") as z:
                z.writestr(stem+"-release.txt", desc)
                z.writestr(stem+".zip", archive)
            data = out.getvalue()
            path = Path(tmp)/f"{y}.zip"
            path.write_bytes(data)
            bundles[y] = path
            artifacts.append({"id": y+10000, "name": m.artifact_name(product,y,attempt),
                              "size_in_bytes": len(data), "expired": False, "digest": "sha256:"+sha(data),
                              "workflow_run": {"id":run_id, "head_sha":commit, "head_branch":"main"}})
        evidence = m.collect(product, run_id, get)
        approval = {"explicitApproval": True, "liveAccepted": True, "evidence": evidence}
        assert set(m.verify_approved(product, run_id, approval, bundles, get)) == set(m.YEARS)
        print("PASS unified evidence: exact approved four-year artifact set")
        if verifier:
            layouts = {y: ["Bootstrap.dll", "Loader.dll", "Core.dll", "Product.addin"] for y in m.YEARS}
            assert set(m.verify_approved_packages(product, run_id, approval, bundles, layouts, verifier, get)) == set(m.YEARS)
            print("PASS all four provenance-bound inner ZIPs checked by C# PackageVerifier")
            # Capture real subprocess calls; no replacement checker or fake success.
            with patch.object(m.subprocess, "run", wraps=m.subprocess.run) as calls:
                result = m.rehearse_approved_folder(product, run_id, approval, bundles, layouts, verifier, get)
                assert result == {"status": "rehearsed-local-only", "years": list(m.YEARS)}
                modes = ["--rehearse-folder" in c.args[0] for c in calls.call_args_list]
                assert modes == [False]*4 + [True]*4, modes
            print("PASS all four full checks before isolated folder rehearsals")
            wrong = copy.deepcopy(layouts)
            wrong[2027].append("Unexpected.dll")
            reject(lambda: m.verify_approved_packages(product, run_id, approval, bundles, wrong, verifier, get),
                   "last-year wrong layout denies complete approval")
            with patch.object(m.subprocess, "run", wraps=m.subprocess.run) as calls:
                reject(lambda: m.rehearse_approved_folder(product, run_id, approval, bundles, wrong, verifier, get),
                       "last-year wrong layout denies all folder transactions")
                assert len(calls.call_args_list) == 4
                assert all("--rehearse-folder" not in c.args[0] for c in calls.call_args_list)
            # Reject changed evidence at the point between full verification and
            # rehearsal without relying on API network behavior in the fixture.
            with patch.object(m, "collect", side_effect=[evidence, evidence, evidence, dict(evidence, attempt=99)]) as collect_mock:
                with patch.object(m.subprocess, "run", wraps=m.subprocess.run) as calls:
                    reject(lambda: m.rehearse_approved_folder(product, run_id, approval, bundles, layouts, verifier, get),
                           "changed evidence before rehearsal denied")
                    assert collect_mock.call_count == 4
                    assert len(calls.call_args_list) == 4
                    assert all("--rehearse-folder" not in c.args[0] for c in calls.call_args_list)
            # Evidence and outer/inner archive hashes may agree while a package
            # is not even a valid inner ZIP. Rebuild one synthetic outer artifact
            # and approve the new evidence to exercise the actual C# gate.
            path = bundles[2027]
            original = path.read_bytes()
            original_row = copy.deepcopy(artifacts[-1])
            with zipfile.ZipFile(io.BytesIO(original)) as z:
                stem = f"{product}-v{v}-Revit2027"
                rows = z.read(stem+"-release.txt").decode("ascii").split("\n")
            corrupt = b"not an inner ZIP"
            fields = rows[3].split("|")
            fields[3] = sha(corrupt)
            rows[3] = "|".join(fields)
            out = io.BytesIO()
            with zipfile.ZipFile(out, "w") as z:
                z.writestr(stem+"-release.txt", "\n".join(rows).encode("ascii"))
                z.writestr(stem+".zip", corrupt)
            data = out.getvalue()
            path.write_bytes(data)
            artifacts[-1].update(size_in_bytes=len(data), digest="sha256:"+sha(data))
            bad_approval = {"explicitApproval": True, "liveAccepted": True,
                            "evidence": m.collect(product, run_id, get)}
            assert m.verify_approved(product, run_id, bad_approval, bundles, get)[2027][1] == corrupt
            reject(lambda: m.verify_approved_packages(product, run_id, bad_approval, bundles, layouts, verifier, get),
                   "hash-consistent invalid inner ZIP denied")
            path.write_bytes(original)
            artifacts[-1].clear()
            artifacts[-1].update(original_row)

        def mutate(obj, field, bad, label):
            old = obj[field]
            obj[field] = bad
            try:
                reject(lambda: m.verify_approved(product, run_id, approval, bundles, get), label)
            finally:
                obj[field] = old

        mutate(responses[run_path], "head_branch", "dev/unified-development-2.0", "candidate branch denied")
        mutate(responses[run_path], "path", ".github/workflows/unified-candidate.yml", "legacy workflow denied")
        mutate(responses[run_path], "conclusion", "failure", "failed run denied")
        # Model a real rerun endpoint, rather than failing on a missing mock key.
        responses[f"{run_path}/attempts/3/jobs?per_page=100"] = copy.deepcopy(responses[jobs_path])
        mutate(responses[run_path], "run_attempt", 3, "other attempt denied")
        mutate(jobs[0], "conclusion", "failure", "failed year denied")
        mutate(jobs[0], "name", jobs[1]["name"], "duplicate year denied")
        mutate(responses[artifacts_path], "total_count", 101, "partial pagination denied")
        mutate(artifacts[0], "expired", True, "expired artifact denied")
        mutate(artifacts[0], "digest", "sha256:"+"0"*64, "changed artifact approval denied")
        mutate(artifacts[0]["workflow_run"], "id", 999, "foreign run artifact denied")
        mutate(approval, "liveAccepted", False, "no real acceptance denied")
        mutate(approval, "explicitApproval", False, "no explicit approval denied")
        mutate(approval, "explicitApproval", 1, "numeric approval denied")
        mutate(approval, "liveAccepted", 1, "numeric live acceptance denied")
        reject(lambda: m.verify_approved(product, run_id, approval,
                                         {y:bundles[y] for y in m.YEARS[1:]}, get), "missing bundle denied")
        path = bundles[2024]
        original = path.read_bytes()
        path.write_bytes(original[:-1]+bytes([original[-1]^1]))
        reject(lambda: m.verify_approved(product, run_id, approval, bundles, get), "tampered bytes denied")
        path.write_bytes(original)
        reads = [0]
        def moving(r,path):
            result = get(r,path)
            if path == "git/ref/heads/main":
                reads[0] += 1
                if reads[0] >= 2:
                    result["object"]["sha"] = "c"*40
            return result
        reject(lambda: m.collect(product,run_id,moving), "main movement denied")
    print("PASS read-only evidence preflight; mocked API and synthetic artifacts only")


if __name__ == "__main__":
    run(sys.argv[1] if len(sys.argv) == 2 else None)
