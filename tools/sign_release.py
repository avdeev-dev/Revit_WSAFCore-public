#!/usr/bin/env python3
"""Offline WFAS detached signature preparation; never publishes a release."""
import argparse
import hashlib
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest

PRODUCTS = {"WFAS_Tools": ("Revit_WSAFTools-public", "VKiPT_Utilities"),
            "WFAS_Calculations": ("Revit_WSAFCalculations-public", "WFAS_Calculations"),
            "PBCord": ("Revit_PBCord-public", "PBCord")}
MAX_ZIP = 100 * 1024 * 1024


def canonical(product, year, channel, tag, commit, asset, size, digest):
    if product not in PRODUCTS or year not in {"2024", "2025", "2026", "2027"} or channel not in {"Stable", "Alpha"}:
        raise ValueError("Invalid product/year/channel")
    m = re.fullmatch(r"v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-alpha)?", tag)
    if not m or len(tag) > 64 or bool(m[4]) != (channel == "Alpha") or any(int(n) > 2147483647 for n in m.groups()[:3]):
        raise ValueError("Invalid tag")
    repo, prefix = PRODUCTS[product]
    expected = prefix + "_v" + ".".join(m.groups()[:3]) + "_Revit" + year + ".zip"
    if asset != expected or not re.fullmatch(r"[0-9a-f]{40}", commit) or commit == "0" * 40:
        raise ValueError("Invalid asset or approved commit")
    if not 0 < size <= MAX_ZIP or not re.fullmatch(r"sha256:[0-9a-f]{64}", digest):
        raise ValueError("Invalid asset size/digest")
    return (f"WFAS-RELEASE-1\nrepo=avdeev-dev/{repo}\ntag={tag}\nchannel={channel}\nyear={year}\n"
            f"commit={commit}\nasset={asset}\nsize={size}\ndigest={digest}\n").encode("ascii")


def openssl(*args):
    subprocess.run(["openssl", *map(str, args)], check=True, timeout=120)


def prepare(source, output, product, year, channel, tag, commit, private_key, public_key):
    source, output, private_key, public_key = map(lambda p: Path(p).absolute(), (source, output, private_key, public_key))
    if output.exists() or output.is_symlink():
        raise ValueError("Output must not exist")
    if not all(p.is_file() and not p.is_symlink() for p in (source, private_key, public_key)):
        raise ValueError("Ordinary ZIP and separate key files required")
    if private_key.resolve() == public_key.resolve():
        raise ValueError("Separate public verification key required")
    # Real signer must run on an isolated trusted machine. No secrets in source or CI.
    output.mkdir()
    try:
        zip_path = output / source.name
        h = hashlib.sha256()
        size = 0
        with source.open("rb") as reader, zip_path.open("xb") as writer:
            while chunk := reader.read(1024 * 1024):
                size += len(chunk)
                if size > MAX_ZIP:
                    raise ValueError("ZIP limit")
                h.update(chunk)
                writer.write(chunk)
        manifest = output / (source.name + ".manifest")
        sig = output / (source.name + ".sig")
        manifest.write_bytes(canonical(product, year, channel, tag, commit, source.name, size, "sha256:" + h.hexdigest()))
        openssl("dgst", "-sha256", "-sign", private_key, "-sigopt", "rsa_padding_mode:pkcs1", "-out", sig, manifest)
        if not 256 <= sig.stat().st_size <= 1024:
            raise ValueError("RSA signature size outside accepted range")
        openssl("dgst", "-sha256", "-verify", public_key, "-sigopt", "rsa_padding_mode:pkcs1", "-signature", sig, manifest)
        # The independently supplied public key must verify the exact sidecar.
        with zip_path.open("rb") as reader:
            if hashlib.file_digest(reader, "sha256").hexdigest() != h.hexdigest():
                raise ValueError("Prepared ZIP changed")
    except BaseException:
        shutil.rmtree(output)
        raise


class Fixtures(unittest.TestCase):
    def test_canonical(self):
        data = canonical("PBCord", "2024", "Stable", "v0.7.2", "b" * 40, "PBCord_v0.7.2_Revit2024.zip", 5, "sha256:" + "a" * 64)
        self.assertEqual(data, ("WFAS-RELEASE-1\nrepo=avdeev-dev/Revit_PBCord-public\ntag=v0.7.2\nchannel=Stable\nyear=2024\ncommit=" + "b" * 40 + "\nasset=PBCord_v0.7.2_Revit2024.zip\nsize=5\ndigest=sha256:" + "a" * 64 + "\n").encode("ascii"))

    def test_reject_identity(self):
        args = ["PBCord", "2024", "Stable", "v0.7.2", "b" * 40, "PBCord_v0.7.2_Revit2024.zip", 5, "sha256:" + "a" * 64]
        for i, value in [(0, "WFAS_Tools"), (1, "2025"), (2, "Alpha"), (3, "v00.7.2"), (4, "0" * 40), (5, "../x.zip"), (6, 0), (7, "bad")]:
            bad = args.copy()
            bad[i] = value
            with self.assertRaises(ValueError):
                canonical(*bad)

    def test_sign_verify_and_wrong_key(self):
        # Ephemeral fixture keys only; never retain or provision these keys.
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            private, public, wrong, wrong_pub = [root / name for name in ("fixture.pem", "fixture.pub", "wrong.pem", "wrong.pub")]
            for key, pub in [(private, public), (wrong, wrong_pub)]:
                openssl("genpkey", "-algorithm", "RSA", "-pkeyopt", "rsa_keygen_bits:2048", "-out", key)
                openssl("pkey", "-in", key, "-pubout", "-out", pub)
            source = root / "PBCord_v0.7.2_Revit2024.zip"
            source.write_bytes(b"fixture bytes, not a deployable ZIP")
            out = root / "signed"
            args = ("PBCord", "2024", "Stable", "v0.7.2", "b" * 40)
            prepare(source, out, *args, private, public)
            self.assertEqual((out / source.name).read_bytes(), source.read_bytes())
            self.assertEqual(len(list(out.iterdir())), 3)
            manifest = out / (source.name + ".manifest")
            sig = out / (source.name + ".sig")
            manifest.write_bytes(manifest.read_bytes() + b"tampered")
            with self.assertRaises(subprocess.CalledProcessError):
                openssl("dgst", "-sha256", "-verify", public, "-sigopt", "rsa_padding_mode:pkcs1", "-signature", sig, manifest)
            with self.assertRaises(subprocess.CalledProcessError):
                prepare(source, root / "rejected", *args, private, wrong_pub)
            self.assertFalse((root / "rejected").exists())


def main():
    p = argparse.ArgumentParser(description=__doc__)
    sub = p.add_subparsers(dest="command", required=True)
    sub.add_parser("self-test")
    sign = sub.add_parser("prepare")
    for name in ("source", "output", "private-key", "public-key", "product", "year", "channel", "tag", "commit"):
        sign.add_argument("--" + name, required=True)
    args = p.parse_args()
    if args.command == "self-test":
        result = unittest.TextTestRunner(verbosity=2).run(unittest.defaultTestLoader.loadTestsFromTestCase(Fixtures))
        return 0 if result.wasSuccessful() else 1
    prepare(args.source, args.output, args.product, args.year, args.channel, args.tag, args.commit, args.private_key, args.public_key)
    print("Prepared detached proof only. Release acceptance and publication are separate.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
