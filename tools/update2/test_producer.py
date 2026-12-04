"""CI fixture: exercise the production packer, then let C# verify its actual ZIP."""
from pathlib import Path
import sys
import tempfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
from update2_package import produce, sha

out = Path(sys.argv[1]).absolute()
with tempfile.TemporaryDirectory() as temp:
    stage = Path(temp) / "stage"
    layout = ["bootstrap/Tools.Bootstrap.dll", "version/Tools.Loader.dll",
              "version/Tools.Core.dll", "Tools.addin", "version/Dependency.dll"]
    for index, name in enumerate(layout):
        p = stage / name
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(b"<RevitAddIns/>" if name.endswith(".addin") else b"MZ" + bytes([index]))
    kwargs = dict(stage=stage, out=out, product="WFAS_Tools", year=2024, version="2.0.2",
                  channel="Alpha", commit="a"*40, contract=1, bootstrap=layout[0], loader=layout[1],
                  core=layout[2], addin=layout[3], extra=[layout[4]])
    def reject(label, **changes):
        try:
            produce(**dict(kwargs, **changes))
        except (ValueError, FileExistsError):
            print("PASS " + label)
        else:
            raise AssertionError(label)
    reject("producer rejects invalid version", version="02.0.2")
    reject("producer rejects reserved path", extra=["version/CON.dll"])
    reject("producer rejects script alias", extra=["version/script.exe.dll"])
    reject("producer rejects case alias", extra=["version/tools.core.dll"])
    rogue=stage/"rogue.exe"
    rogue.write_bytes(b"test")
    reject("producer rejects unexpected staged EXE")
    rogue.unlink()
    archive, descriptor=produce(**kwargs)
    print("PASS canonical producer output", sha(archive.read_bytes()), sha(descriptor.read_bytes()))
    reject("producer refuses overwrite")
    # Rebuild elsewhere and require identical bytes.
    with tempfile.TemporaryDirectory() as other:
        a,b=produce(**dict(kwargs,out=Path(other)/"out"))
        if a.read_bytes()!=archive.read_bytes() or b.read_bytes()!=descriptor.read_bytes():
            raise AssertionError("determinism")
        print("PASS deterministic package producer")
