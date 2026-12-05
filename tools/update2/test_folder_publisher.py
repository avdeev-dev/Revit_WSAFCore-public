from pathlib import Path
import tempfile
from publish_folder import LAYOUTS, publish, verify
from update2_package import produce

def reject(fn, message):
    try:
        fn()
    except (ValueError, OSError):
        print("PASS " + message)
    else:
        raise AssertionError(message)

with tempfile.TemporaryDirectory() as tmp:
    root = Path(tmp) / "share"
    root.mkdir()
    stage = Path(tmp) / "stage"
    b, l, c, a = LAYOUTS["WFAS_Tools"]
    layout = ["bootstrap/" + b + ".dll", "version/" + l + ".dll", "version/" + c + ".dll", a]
    for i, name in enumerate(layout):
        path = stage / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(b"<RevitAddIns/>" if name.endswith(".addin") else b"MZ" + bytes([i]))
    def make(v, channel="Stable", tag="a", out="out"):
        return produce(stage, Path(tmp)/out, "WFAS_Tools", 2024, v, channel, tag*40, 1, *layout)
    z1, d1 = make("4.5.18")
    z2, d2 = make("4.5.19")
    publish(root,z1,d1)
    target=root/"WFAS_Tools"/"Stable"/"Revit2024"
    assert (target/"latest.txt").read_bytes()==d1.read_bytes()
    publish(root,z1,d1)
    publish(root,z2,d2)
    assert (target/"latest.txt").read_bytes()==d2.read_bytes()
    assert (target/"4.5.18"/z1.name).read_bytes()==z1.read_bytes()
    reject(lambda:publish(root,z1,d1),"downgrade rejected")
    other_z,other_d=make("4.5.19",tag="b",out="conflict")
    reject(lambda:publish(root,other_z,other_d),"same-version publication conflict")
    alpha_z,alpha_d=make("4.5.19","Alpha",out="alpha")
    publish(root,alpha_z,alpha_d)
    assert (root/"WFAS_Tools"/"Alpha"/"Revit2024"/"latest.txt").read_bytes()==alpha_d.read_bytes()
    z3,d3=make("4.5.20")
    z3.write_bytes(b"broken")
    reject(lambda:publish(root,z3,d3),"corrupt source refused")
    assert (target/"latest.txt").read_bytes()==d2.read_bytes()
    (target/".publish.lock").mkdir()
    reject(lambda:publish(root,z2,d2),"concurrent publisher refused")
    print("PASS folder publication, immutable history, separate channels and pointer safety; local filesystem only")
