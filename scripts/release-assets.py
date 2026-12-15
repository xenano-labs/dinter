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

from release_links import NAME, RELEASES, ROOT, advertised, render, verify_public


def checksum(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def download_guides():
    for name in ("README.md", "README.es.md"):
        for folder in ("", "Examples", "Sdk", "Skills"):
            yield ROOT / folder / name
    yield ROOT / "llms.txt"


def check_downloads(version, catalog, sources, sdk_version, guides):
    base = f"https://github.com/xenano-labs/dinter/releases/download/v{version}/"
    examples = {entry["asset"] for entry in catalog}
    packages = {name for name, artifact in sources.items() if artifact == "dinter-sdk"}
    bundle = f"Dinter-SDK-{sdk_version}.zip"
    skills = {name for name, artifact in sources.items() if artifact == ROOT / "Skills"}
    installers = set(sources) - examples - packages - skills - {"Dinter-Android-beta.apk",
                                                        "Marea-Norte.es.pdf", "Marea-Norte.en.pdf"}
    tracked = {entry["tracked"] for entry in catalog if "tracked" in entry}
    for line in (ROOT / "Examples" / "SHA256SUMS.txt").read_text(encoding="utf-8").splitlines():
        digest, relative = line.split("  ", 1)
        if relative not in tracked or checksum(ROOT / "Examples" / relative) != digest:
            raise ValueError(f"Invalid example checksum: {relative}")

    linked = set()
    for path, text in guides.items():
        urls = set(re.findall(r"https://github\.com/xenano-labs/dinter/releases/download/[^\s)<>]+", text))
        stale = {url for url in urls if not url.startswith(base)}
        if stale or re.search(r"raw\.githubusercontent\.com/xenano-labs/dinter/\S+\.dint", text):
            raise ValueError(f"{path}: stale or unversioned download {sorted(stale)}")
        links = {url.removeprefix(base) for url in urls}
        required = skills.copy() if path.parent.name == "Skills" else {bundle}
        if path.name == "llms.txt":
            required.update(skills)
        if path.name != "llms.txt":
            required.add("SHA256SUMS.txt")
            if path.parent == ROOT:
                lang = "es" if path.name == "README.es.md" else "en"
                required.update(installers | packages | skills)
                required.add(f"Marea-Norte.{lang}.pdf")
                required.update(name for name in examples if name.endswith((f"-{lang}.dint", f".{lang}.dint")))
                linked.update(links & examples)
                if f"/releases/tag/v{version}" not in text or f"Dinter {version} Preview" not in text:
                    raise ValueError(f"{path}: missing release or version heading")
            elif path.parent.name == "Examples":
                required.update(examples)
            elif path.parent.name == "Sdk":
                required.update(packages)
        missing = required - links
        unknown = links - set(sources) - {"SHA256SUMS.txt", "assets.json"}
        if missing or unknown:
            raise ValueError(f"{path}: missing {sorted(missing)}, unknown {sorted(unknown)}")
    if linked != examples:
        raise ValueError(f"Examples missing from project READMEs: {sorted(examples - linked)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("artifacts", type=Path, nargs="?")
    parser.add_argument("release", type=Path, nargs="?")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--sync-links", action="store_true", help="Update and validate both languages")
    parser.add_argument("--inventory-sha256", help="Pin the verified draft inventory during sync")
    mode.add_argument("--check-upgrade", action="store_true", help="Require a new version and Android versionCode")
    mode.add_argument("--check-live", action="store_true", help="Download and verify the advertised Preview")
    mode.add_argument("--verify-upload", type=Path)
    mode.add_argument("--check-links", action="store_true", help="Only verify documentation against expected assets")
    args = parser.parse_args()
    if args.inventory_sha256 and not args.sync_links:
        parser.error("--inventory-sha256 requires --sync-links")
    if args.check_live:
        verify_public(*advertised({p: p.read_text(encoding="utf-8") for p in download_guides()}))
        return
    if not (args.check_links or args.sync_links or args.check_upgrade) and (args.artifacts is None or args.release is None):
        parser.error("artifacts and release paths are required to assemble or verify a release")
    if args.verify_upload:
        verify_upload(args.release, args.verify_upload)
        return

    version = ElementTree.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/DinterVersion")
    catalog = json.loads((ROOT / "Examples" / "catalog.json").read_text(encoding="utf-8"))
    sdk = json.loads((ROOT / "Sdk" / "js" / "package.json").read_text(encoding="utf-8"))
    sdk_version = sdk["version"]
    sdk_name = f"Dinter-SDK-{sdk_version}.zip"
    sources = {
        sdk_name: "dinter-sdk",
        f"Dinter.Sdk.{sdk_version}.nupkg": "dinter-sdk",
        f"xenano-labs-dinter-sdk-{sdk_version}.tgz": "dinter-sdk",
        f"dinter_sdk-{sdk_version}-py3-none-any.whl": "dinter-sdk",
        f"dinter_sdk-{sdk_version}.tar.gz": "dinter-sdk",
        "Marea-Norte.en.pdf": ROOT / "Examples/marea/en",
        "Marea-Norte.es.pdf": ROOT / "Examples/marea/es",
        f"Dinter-Windows-x64-Setup-{version}.exe": "windows-x64",
        "Dinter-Windows-x64-portable.zip": "windows-x64",
        "Dinter-Linux-amd64.deb": "desktop-linux-x64",
        "Dinter-Linux-arm64.deb": "desktop-linux-arm64",
        "Dinter-Android-preview.apk": "android-preview-signed",
    }
    for skill in ("dinter-documents.zip", "dinter-relatos.zip", "dinter-direccion-creativa.zip"):
        sources[skill] = ROOT / "Skills"
    sources.update({entry["asset"]: "release-examples" for entry in catalog})
    live = {p: p.read_text(encoding="utf-8") for p in download_guides()}
    previous, _ = advertised(live)
    if tuple(map(int, previous.split("."))) > tuple(map(int, version.split("."))):
        raise ValueError("Refusing to roll back public downloads")
    candidate = {}
    for path, text in live.items():
        # A new example can be staged before its first download exists.
        candidate[path] = re.sub(rf"<!-- download:({NAME}) -->",
                                 rf"[\1]({RELEASES}download/v{version}/\1)",
                                 render(text, version, sdk_version))
    advertised(candidate)
    check_downloads(version, catalog, sources, sdk_version, candidate)
    if args.check_upgrade:
        old = subprocess.check_output(["git", "show", f"v{previous}:Directory.Build.props"])
        field = "./PropertyGroup/DinterBuildNumber"
        before = int(ElementTree.fromstring(old).findtext(field))
        after = int(ElementTree.parse(ROOT / "Directory.Build.props").findtext(field))
        if version == previous or after <= before:
            raise ValueError(f"Increment both DinterVersion and Android versionCode (previously {previous}, {before})")
        return
    if args.sync_links:
        verify_public(version, set(sources), args.inventory_sha256)
        for path, text in candidate.items():
            if live[path] != text:
                path.write_text(text, encoding="utf-8", newline="\n")
    if args.check_links or args.sync_links:
        return
    beta = args.artifacts / "android-beta-signed"
    if beta.exists():
        sources["Dinter-Android-beta.apk"] = beta.name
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
    tag = json.loads(paths["assets.json"].read_bytes())["tag"]
    if (not listing["isDraft"] or not listing["isPrerelease"] or listing["tagName"] != tag
            or len(uploaded) != len(listing["assets"]) or uploaded.keys() != paths.keys()):
        raise SystemExit("GitHub draft assets differ from the assembled release.")
    for name, file in paths.items():
        asset = uploaded[name]
        if asset["size"] != file.stat().st_size or asset.get("digest") != f"sha256:{checksum(file)}":
            raise SystemExit(f"GitHub size or SHA-256 differs for {name}.")


if __name__ == "__main__":
    main()
