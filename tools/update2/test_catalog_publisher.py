"""Mocked GitHub metadata, real canonical package validation, no remote writes."""
import tempfile
from pathlib import Path
import shutil
import publish_catalog as m
from update2_package import produce, sha
from publish_folder import LAYOUTS

def reject(fn,label):
    try:
        fn()
    except (ValueError,OSError):
        print("PASS "+label)
    else:
        raise AssertionError(label)

with tempfile.TemporaryDirectory() as tmp:
    root=Path(tmp)
    source=root/"source"
    source.mkdir()
    p={"product":"WFAS_Tools","repository":m.REPOS["WFAS_Tools"],"version":"4.5.18","commit":"a"*40,"run":1,"bootstrapVersion":"2.1.0.0","contract":1}
    stage=root/"stage"
    b,l,c,a=LAYOUTS[p["product"]]
    layout=["bootstrap/"+b+".dll","version/"+l+".dll","version/"+c+".dll",a]
    for i,name in enumerate(layout):
        f=stage/name
        f.parent.mkdir(parents=True,exist_ok=True)
        f.write_bytes(b"<RevitAddIns/>" if name.endswith(".addin") else b"MZ"+bytes([i]))
    for year in range(2024,2028):
        produce(stage,source,p["product"],year,p["version"],"Alpha",p["commit"],1,*layout)
    files=sorted(source.iterdir())
    (source/"SHA256SUMS.txt").write_bytes("".join(sha(f.read_bytes())+"  "+f.name+"\n" for f in files).encode("ascii"))
    assets=[{"name":f.name,"size":f.stat().st_size,"digest":"sha256:"+sha(f.read_bytes()),"state":"uploaded"} for f in source.iterdir()]
    release={"id":123,"tag_name":"v4.5.18-alpha","draft":False,"prerelease":True,"assets":assets}
    def api(repo,path):
        assert repo==p["repository"]
        if path.startswith("git/ref/"):
            return {"ref":"refs/tags/v4.5.18-alpha","object":{"type":"commit","sha":p["commit"]}}
        if path.startswith("releases/"):
            return release
        if path.endswith("jobs?per_page=100"):
            return {"jobs":[{"name":f"Update2 candidate / Revit {y}","conclusion":"success"} for y in range(2024,2028)]}
        if path.startswith("actions/runs/"):
            return {"status":"completed","conclusion":"success","head_sha":p["commit"],"head_branch":"dev/update-2.1"}
        raise AssertionError(path)
    m.api=api
    def run(name):
        d=root/("download-"+name)
        d.mkdir()
        def download(repo,tag,dest):
            for f in source.iterdir():
                shutil.copyfile(f,dest/f.name)
        output=root/("output-"+name)
        m.collect(p,"Alpha",d,download,output)
        return output
    out=run("good")
    assert len(list(out.rglob("latest.txt")))==4
    assert (out/"catalog/Alpha/Revit2024/latest.txt").read_bytes()==(source/"WFAS_Tools-v4.5.18-Revit2024-release.txt").read_bytes()
    release["draft"]=True
    reject(lambda:run("draft"),"draft denied")
    release["draft"]=False
    release["prerelease"]=False
    reject(lambda:run("channel"),"wrong release channel denied")
    release["prerelease"]=True
    asset=assets[0]
    old=asset["digest"]
    asset["digest"]="sha256:"+"0"*64
    reject(lambda:run("hash"),"asset digest mismatch denied")
    asset["digest"]=old
    missing=assets.pop()
    reject(lambda:run("missing"),"missing release asset denied")
    assets.append(missing)
    print("PASS verified catalog preparation; no live GitHub publication")

# Run the new read-only evidence regressions in the existing policy matrix.
from test_unified_publication_evidence import run as run_unified_evidence
run_unified_evidence()
