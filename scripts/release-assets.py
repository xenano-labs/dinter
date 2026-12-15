"""Assemble the draft release from explicitly named build artifacts."""

import argparse
import hashlib
import json
import os
import shutil
from pathlib import Path
from urllib.parse import quote
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[1]


def checksum(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("artifacts", type=Path)
    parser.add_argument("release", type=Path)
    parser.add_argument("--verify-upload", type=Path)
    args = parser.parse_args()
    if args.verify_upload:
        verify_upload(args.release, args.verify_upload)
        return

    version = ElementTree.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/DinterVersion")
    catalog = json.loads((ROOT / "Examples" / "catalog.json").read_text(encoding="utf-8"))
    sdk = json.loads((ROOT / "Sdk" / "js" / "package.json").read_text(encoding="utf-8"))
    sources = {
        f"Dinter-SDK-{sdk['version']}.zip": "dinter-sdk",
        f"Dinter-Windows-x64-Setup-{version}.exe": "windows-x64",
        "Dinter-Windows-x64-portable.zip": "windows-x64",
        "Dinter-Linux-amd64.deb": "desktop-linux-x64",
        "Dinter-Linux-arm64.deb": "desktop-linux-arm64",
        "Dinter-Android-preview.apk": "android-preview-signed",
    }
    beta = args.artifacts / "android-beta-signed"
    if beta.exists():
        sources["Dinter-Android-beta.apk"] = beta.name
    sources.update({entry["asset"]: "release-examples" for entry in catalog})
    for name, artifact in sources.items():
        file = args.artifacts / artifact / name
        if not file.is_file() or file.stat().st_size == 0:
            raise SystemExit(f"Missing required release asset: {file}")

    tag = os.environ["GITHUB_REF_NAME"]
    repo = os.environ["GITHUB_REPOSITORY"]
    args.release.mkdir()
    records = []
    for name, artifact in sorted(sources.items()):
        file = args.release / name
        shutil.copyfile(args.artifacts / artifact / name, file)
        records.append({
            "name": name, "bytes": file.stat().st_size, "sha256": checksum(file),
            "downloadUrl": f"https://github.com/{repo}/releases/download/{quote(tag, safe='')}/{quote(name, safe='')}",
        })
    inventory = args.release / "assets.json"
    inventory.write_text(json.dumps({"tag": tag, "version": version, "assets": records}, indent=2) + "\n",
                         encoding="utf-8")
    sums = "".join(f"{entry['sha256']}  {entry['name']}\n" for entry in records)
    (args.release / "SHA256SUMS.txt").write_text(sums + f"{checksum(inventory)}  {inventory.name}\n", encoding="utf-8")


def verify_upload(release, response):
    listing = json.loads(response.read_text(encoding="utf-8"))
    paths = {file.name: file for file in release.iterdir() if file.is_file()}
    uploaded = {entry["name"]: entry for entry in listing["assets"]}
    if not listing["isDraft"] or uploaded.keys() != paths.keys():
        raise SystemExit("GitHub draft assets differ from the assembled release.")
    for name, file in paths.items():
        asset = uploaded[name]
        if asset["size"] != file.stat().st_size or asset.get("digest") != f"sha256:{checksum(file)}":
            raise SystemExit(f"GitHub size or SHA-256 differs for {name}.")


if __name__ == "__main__":
    main()
