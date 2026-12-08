"""Synthetic API evidence and real artifact ZIPs. No GitHub or SMB writes."""
import base64
import copy
import io
import tempfile
import zipfile
from pathlib import Path

import unified_publication_evidence as m
from update2_package import sha


def run():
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
            archive = b"synthetic inner bytes; full package verifier is separate"
            desc = ("WFAS-UPDATE-3-RELEASE-1\nv"+v+"\n"+commit+"\n"+
                    "|".join([product, str(y), v, sha(archive), *["b"*64]*4, "2"])+"\n").encode()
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
    run()
