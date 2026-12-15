"""Assemble the draft release from explicitly named build artifacts."""

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
from pathlib import Path
from urllib.parse import quote
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[1]


def checksum(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def check_downloads(version, catalog, sources, sdk_name):
    """Keep the public links in both languages in sync with the release inventory."""
    base = f"https://github.com/xenano-labs/dinter/releases/download/v{version}/"
    examples = {entry["asset"] for entry in catalog}
    packages = set(sources) - examples - {"Dinter-Android-beta.apk"}
    # Examples added between releases link to a fixed revision of the tracked package.
    tracked = {entry["tracked"]: entry["asset"] for entry in catalog if "tracked" in entry}
    pinned = {}
    for line in (ROOT / "Examples" / "SHA256SUMS.txt").read_text(encoding="utf-8").splitlines():
        digest, relative = line.split("  ", 1)
        if relative not in tracked or checksum(ROOT / "Examples" / relative) != digest:
            raise ValueError(f"Invalid example checksum: {relative}")
        pinned[relative] = (tracked[relative], digest)
    raw = re.escape("https://raw.githubusercontent.com/xenano-labs/dinter/") + r"[^\s)<>]+"
    sdk_release = "https://github.com/xenano-labs/dinter/releases/download/sdk-v0.3.0/Dinter-SDK-0.3.0.zip"
    checked = set()
    linked = set()
    for lang, filename in (("en", "README.md"), ("es", "README.es.md")):
        for folder, required in (("", packages | {"SHA256SUMS.txt"}),
                                 ("Examples", examples | {"SHA256SUMS.txt"}),
                                 ("Sdk", {sdk_name})):
            path = ROOT / folder / filename
            text = path.read_text(encoding="utf-8")
            if version == "3.0.0" and sdk_release not in text:
                raise ValueError(f"{path}: missing standalone SDK download")
            links = set(re.findall(re.escape(base) + r"([\w.-]+)", text))
            for url in re.findall(raw, text):
                target = url.removeprefix("https://raw.githubusercontent.com/xenano-labs/dinter/")
                match = re.fullmatch(r"([0-9a-f]{40})/Examples/([\w./-]+\.dint)", target)
                if not match:
                    raise ValueError(f"{path}: invalid example URL {url}")
                revision, relative = match.groups()
                if relative not in pinned:
                    raise ValueError(f"{path}: missing checksum for {relative}")
                asset, digest = pinned[relative]
                if url not in checked:
                    blob = subprocess.run(["git", "cat-file", "blob", f"{revision}:Examples/{relative}"],
                                          cwd=ROOT, capture_output=True)
                    if blob.returncode or hashlib.sha256(blob.stdout).hexdigest() != digest:
                        raise ValueError(f"{path}: missing or mismatched example at {url}. Check Git history.")
                    checked.add(url)
                links.add(asset)
            missing = required - links
            unknown = links - set(sources) - {"SHA256SUMS.txt", "assets.json"}
            if missing or unknown:
                raise ValueError(f"{path}: missing {sorted(missing)}, unknown {sorted(unknown)}")
            if not folder:
                linked.update(links & examples)
                localized = {name for name in examples if name.endswith(f"-{lang}.dint")}
                if f"/releases/tag/v{version}" not in text or not localized <= links:
                    raise ValueError(f"{path}: missing release or localized demo")
    if linked != examples:
        raise ValueError(f"Examples missing from project READMEs: {sorted(examples - linked)}")
    index = (ROOT / "llms.txt").read_text(encoding="utf-8")
    if version == "3.0.0" and sdk_release not in index:
        raise ValueError("llms.txt needs the standalone SDK download")
    if base + sdk_name not in index:
        raise ValueError("llms.txt needs the current SDK download")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("artifacts", type=Path)
    parser.add_argument("release", type=Path)
    parser.add_argument("--verify-upload", type=Path)
    parser.add_argument("--check-links", action="store_true", help="Only verify documentation against expected assets")
    args = parser.parse_args()
    if args.verify_upload:
        verify_upload(args.release, args.verify_upload)
        return

    version = ElementTree.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/DinterVersion")
    catalog = json.loads((ROOT / "Examples" / "catalog.json").read_text(encoding="utf-8"))
    sdk = json.loads((ROOT / "Sdk" / "js" / "package.json").read_text(encoding="utf-8"))
    sdk_name = f"Dinter-SDK-{sdk['version']}.zip"
    sources = {
        sdk_name: "dinter-sdk",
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
    # The shipped Preview predates the .NET package. Check the real public URL
    # independently of the SDK being built. Subsequent tags must match the new bundle.
    public_sdk = "Dinter-SDK-0.2.0.zip" if version == "3.0.0" else sdk_name
    public_sources = sources.copy()
    public_sources[public_sdk] = public_sources.pop(sdk_name)
    check_downloads(version, catalog, public_sources, public_sdk)
    if args.check_links:
        return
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
