# SPDX-License-Identifier: MPL-2.0
"""Create and verify a native Dinter attachment and a single-file chat ZIP."""
import argparse
import hashlib
import io
import sys
import zipfile
from pathlib import Path

if not (Path(__file__).parent / "dinter_sdk").is_dir():
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Sdk/python"))

from dinter_sdk import read_package
from dinter_sdk.cli import main as package_cli


def deliver(source, destination):
    envelope = destination.with_suffix(".zip")
    if envelope.exists():
        raise FileExistsError(envelope)
    if package_cli(["pack", str(source), str(destination)]) != 0:
        return 1
    native = destination.read_bytes()
    document = read_package(native)
    if document.manifest_bytes != source.read_bytes():
        raise ValueError("Manifest did not survive packaging")
    for name, content in document.resources.items():
        path = (source.resolve().parent / name).resolve(strict=True)
        if not path.is_relative_to(source.resolve().parent) or path.read_bytes() != content:
            raise ValueError(f"Resource mismatch: {name}")
    # Native streams already use Brotli. A stored entry preserves their bytes.
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", compression=zipfile.ZIP_STORED) as archive:
        archive.writestr(destination.name, native)
    with envelope.open("xb") as target:
        target.write(buffer.getbuffer())
    with zipfile.ZipFile(envelope) as archive:
        if archive.namelist() != [destination.name] or archive.read(destination.name) != native:
            raise ValueError("Delivery ZIP did not preserve the document")
    print(f"Verified {len(document.manifest['pages'])} pages and {len(document.resources)} resources.")
    print(f"SHA256 {hashlib.sha256(native).hexdigest()}")
    print(f"Attach {destination.name} directly. If blocked, attach {envelope.name} now.")
    return 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    sys.exit(deliver(args.source, args.destination))
