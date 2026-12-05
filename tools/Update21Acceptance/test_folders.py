"""Only synthetic local transport acceptance fixtures, never release assets."""
import json
from pathlib import Path
import sys
import tempfile
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"update2"))
from publish_folder import publish, verify, descriptor, require

def prepare(lock, year, inputs, output):
    stages=[("TEST_ONLY_HOT_1",1),("TEST_ONLY_HOT_2",2),("TEST_ONLY_FULL",3)]
    for folder, increment in stages:
        dest=output/folder
        dest.mkdir()
        for p in lock:
            product=p["product"]
            source=inputs/product
            v=list(map(int,p["version"].split(".")))
            v[-1]+=increment
            v=".".join(map(str,v))
            stem=f"{product}-v{v}-Revit{year}"
            source_channel="Alpha" if product=="WFAS_Tools" else "Stable"
            name=("TEST_PAIR_ONLY" if product=="WFAS_Tools" else "TEST_FULL_ONLY") if increment==3 else "TEST_HOT_ONLY"
            zip_path=source/name/(stem+".zip")
            desc_path=source/name/(stem+"-release.txt")
            _,_,_,_,data,_=verify(zip_path,desc_path)
            fields=descriptor(data)
            require(fields[:4]==[product,str(year),v,source_channel],"Fixture target")
            require(data.decode("ascii").splitlines()[2]==p["commit"],"Fixture build provenance")
            initial=descriptor((output/"Alpha"/p["folder"]/"seed-release.txt").read_bytes())
            require(fields[8]==initial[8] and fields[7]==initial[7] and fields[9]==initial[9] and fields[6]!=initial[6],"Fixture Bootstrap/dependency/Core mismatch")
            require((fields[5]!=initial[5])==(increment==3),"Fixture loader mismatch")
            # Synthetic Stable fixtures from the port's smoke tests may be
            # relabelled Alpha ONLY for isolated local acceptance. Exact
            # verified ZIP bytes and commit remain unchanged. Never release.
            fields[3]="Alpha"
            canonical=("WFAS-UPDATE-2-RELEASE-1\nv"+v+"-alpha\n"+p["commit"]+"\n"+"|".join(fields)+"\n").encode("ascii")
            with tempfile.TemporaryDirectory() as temp:
                d=Path(temp)/desc_path.name
                d.write_bytes(canonical)
                publish(dest.absolute(),zip_path,d)
    (output/"TEST_ONLY_README.txt").write_text(
        "Synthetic acceptance packages ONLY. Do not publish to a real share, GitHub or employees.\n"
        "Use a private local folder and Alpha. TEST_ONLY_HOT_1, then HOT_2, then FULL. "
        "Select each root separately in the updater. Close updater and tool windows for idle activation. "
        "Verify version and command behavior. Roll back before continuing if appropriate. "
        "FULL changes Loader and requires restart. No real Revit test performed by this CI.\n",encoding="utf-8")
