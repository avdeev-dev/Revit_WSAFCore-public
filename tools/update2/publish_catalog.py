"""Prepare catalog pointers only from explicitly approved, published Update 2.1 releases.

Admin-side tool. No GitHub mutation, no publication, no automatic selection.
Use a reviewed candidate lock. The release publisher must separately publish
the verified pointers in one commit to wfas-update-catalog.
"""
import argparse
import json
from pathlib import Path
import re
import subprocess
import tempfile
from publish_folder import verify, descriptor, require, version
from update2_package import sha

REPOS = {
    "WFAS_Tools": "avdeev-dev/Revit_WSAFTools-public",
    "PBCord": "avdeev-dev/Revit_PBCord-public",
    "WFAS_Calculations": "avdeev-dev/Revit_WSAFCalculations-public",
}

def gh(*args):
    return subprocess.check_output(["gh", *map(str,args)], text=True, encoding="utf-8").strip()

def api(repo, path):
    return json.loads(gh("api", f"repos/{repo}/{path}"))

def tag_commit(repo, tag):
    ref = api(repo, "git/ref/tags/"+tag)
    require(ref["ref"] == "refs/tags/"+tag, "Wrong tag reference")
    obj = ref["object"]
    for _ in range(4):
        require(re.fullmatch(r"[0-9a-f]{40}",obj["sha"]), "Invalid object SHA")
        if obj["type"] == "commit":
            return obj["sha"]
        require(obj["type"] == "tag", "Unsupported tag")
        obj = api(repo, "git/tags/"+obj["sha"])["object"]
    raise ValueError("Tag depth")

def validate_release(release, tag, channel, names):
    require(release["tag_name"]==tag and not release["draft"] and release["prerelease"]==(channel=="Alpha"), "Wrong release/channel or unpublished draft")
    assets = release["assets"]
    require(len(assets)==len(names) and {a["name"] for a in assets}==names, "Unexpected or missing release assets")
    require(all(a["state"]=="uploaded" and a["size"]>0 and re.fullmatch(r"sha256:[0-9a-f]{64}",a.get("digest") or "") for a in assets), "Invalid asset metadata")
    return {a["name"]:(a["size"],a["digest"]) for a in assets}

def collect(p, channel, source, download, output):
    product, repo, v, commit = (p[k] for k in ("product","repository","version","commit"))
    require(REPOS.get(product)==repo and p["bootstrapVersion"]=="2.1.0.0", "Wrong repository or generation")
    require(re.fullmatch(r"[0-9a-f]{40}",commit) and channel in {"Alpha","Stable"}, "Invalid source/channel")
    version(v)
    tag = "v"+v+("-alpha" if channel=="Alpha" else "")
    run=api(repo,f"actions/runs/{p['run']}")
    require(run["status"]=="completed" and run["conclusion"]=="success" and run["head_sha"]==commit and run["head_branch"] in {"dev/update-2.1","Alpha","alpha","Stable","stable"}, "Unverified build run")
    jobs=api(repo,f"actions/runs/{p['run']}/jobs?per_page=100")["jobs"]
    for y in range(2024,2028):
        require(sum(j["name"]==f"Update2 candidate / Revit {y}" and j["conclusion"]=="success" for j in jobs)==1,"Missing successful build")
    stems=[f"{product}-v{v}-Revit{y}" for y in range(2024,2028)]
    names={stem+suffix for stem in stems for suffix in (".zip","-release.txt")}|{"SHA256SUMS.txt"}
    require(tag_commit(repo,tag)==commit,"Release tag does not match CI")
    release=api(repo,"releases/tags/"+tag)
    assets=validate_release(release,tag,channel,names)
    download(repo,tag,source)
    require({x.name for x in source.iterdir()}==names,"Unexpected downloaded files")
    for name,(size,digest) in assets.items():
        path=source/name
        cap=64*1024*1024 if name.endswith(".zip") else 65536
        require(path.is_file() and not path.is_symlink() and 0<size<=cap and path.stat().st_size==size,"Asset size mismatch")
        require("sha256:"+sha(path.read_bytes())==digest,"Asset digest mismatch")
    checksums="".join(assets[n][1][7:]+"  "+n+"\n" for n in sorted(names-{"SHA256SUMS.txt"}))
    require((source/"SHA256SUMS.txt").read_bytes()==checksums.encode("ascii"),"Release checksum file mismatch")
    pointers={}
    for y,stem in zip(range(2024,2028),stems):
        _,_,_,_,data,_=verify(source/(stem+".zip"),source/(stem+"-release.txt"))
        fields=descriptor(data)
        require(fields[:4]==[product,str(y),v,channel] and fields[-1]==str(p["contract"]),"Descriptor target mismatch")
        require(data.decode("ascii").splitlines()[2]==commit,"Descriptor source mismatch")
        pointers[f"catalog/{channel}/Revit{y}/latest.txt"]=data
    require(tag_commit(repo,tag)==commit,"Release tag moved")
    final=api(repo,"releases/tags/"+tag)
    require(final["id"]==release["id"] and validate_release(final,tag,channel,names)==assets,"Release changed during verification")
    require(not output.exists(),"Fresh output required")
    for rel,data in pointers.items():
        path=output/rel
        path.parent.mkdir(parents=True,exist_ok=True)
        path.write_bytes(data)
    print(f"Prepared {product} {tag}: four verified catalog pointers; no GitHub write.")

def download(repo,tag,source):
    gh("release","download",tag,"--repo",repo,"--dir",source)

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--lock",required=True,type=Path)
    ap.add_argument("--product",required=True,choices=sorted(REPOS))
    ap.add_argument("--channel",required=True,choices=["Alpha","Stable"])
    ap.add_argument("--approval",required=True,choices=["REVIT_ACCEPTED"])
    ap.add_argument("--output",required=True,type=Path)
    a=ap.parse_args()
    matches=[p for p in json.loads(a.lock.read_text(encoding="utf-8")) if p["product"]==a.product]
    require(len(matches)==1,"Unique product lock required")
    with tempfile.TemporaryDirectory() as tmp:
        collect(matches[0],a.channel,Path(tmp),download,a.output)

if __name__=="__main__":
    main()
