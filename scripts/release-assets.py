"""Assemble the draft release from explicitly named build artifacts."""

import argparse
import hashlib
import json
import os
import re
import shutil
from pathlib import Path
from urllib.parse import quote
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[1]


def checksum(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def download_guides():
    for name in ("README.md", "README.es.md"):
        for folder in ("", "Examples", "Sdk", "Skills"):
            yield ROOT / folder / name
    yield ROOT / "llms.txt"


def current_guide(path, version, sdk_version):
    """Update release references only. Historical notes and minimum versions stay intact."""
    text = path.read_text(encoding="utf-8")
    semver = r"\d+\.\d+\.\d+"
    text = re.sub(r"(?<=/dinter/releases/download/)v" + semver + "/", f"v{version}/", text)
    text = re.sub(r"(?<=/dinter/releases/tag/)v" + semver, f"v{version}", text)
    text = re.sub(r"Dinter-Windows-x64-Setup-" + semver, f"Dinter-Windows-x64-Setup-{version}", text)
    text = re.sub(r"Dinter " + semver + " Preview", f"Dinter {version} Preview", text)
    text = re.sub(r"(?<=dinter-)\d+(?=-preview\))", version.replace(".", ""), text)
    text = re.sub(r"SHA-256 de la versión " + semver, f"SHA-256 de la versión {version}", text)
    text = re.sub(semver + " release SHA-256", f"{version} release SHA-256", text)
    # SDK guides contain install commands as well as package links.
    for prefix in ("SDK ", "SDK de Dinter ", "Dinter-SDK-", "Dinter.Sdk.", "Dinter.Sdk --version ",
                   "xenano-labs-dinter-sdk-", "dinter_sdk-"):
        text = re.sub(re.escape(prefix) + semver, prefix + sdk_version, text)
    return text


def check_downloads(version, catalog, sources, sdk_version, sync=False):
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
    for path in download_guides():
        text = current_guide(path, version, sdk_version)
        if text != path.read_text(encoding="utf-8"):
            if not sync:
                raise ValueError(f"{path}: run scripts/release-assets.py --sync-links")
            path.write_text(text, encoding="utf-8", newline="\n")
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
    mode.add_argument("--verify-upload", type=Path)
    mode.add_argument("--check-links", action="store_true", help="Only verify documentation against expected assets")
    args = parser.parse_args()
    if not (args.check_links or args.sync_links) and (args.artifacts is None or args.release is None):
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
    check_downloads(version, catalog, sources, sdk_version, args.sync_links)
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
    if not listing["isDraft"] or uploaded.keys() != paths.keys():
        raise SystemExit("GitHub draft assets differ from the assembled release.")
    for name, file in paths.items():
        asset = uploaded[name]
        if asset["size"] != file.stat().st_size or asset.get("digest") != f"sha256:{checksum(file)}":
            raise SystemExit(f"GitHub size or SHA-256 differs for {name}.")


if __name__ == "__main__":
    main()
