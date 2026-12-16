"""Verify anonymous tagged downloads and permanent URLs for Dinter releases."""

import hashlib
import json
import re
import time
from concurrent.futures import ThreadPoolExecutor
from http.client import HTTPException
from pathlib import Path
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
RELEASES = "https://github.com/xenano-labs/dinter/releases/"
VERSION = r"\d+\.\d+\.\d+"
NAME = r"[A-Za-z0-9][A-Za-z0-9._-]*"
METADATA = {"assets.json", "SHA256SUMS.txt"}
LATEST = RELEASES + "latest"
DIRECT = LATEST + "/download/"
SUMS = "Dinter-SHA256.txt"


def check_upgrade(previous, version, old_build, new_build):
    if not all(re.fullmatch(VERSION, v) for v in (previous, version)):
        raise ValueError("Invalid release version")
    if tuple(map(int, previous.split("."))) >= tuple(map(int, version.split("."))) or new_build <= old_build:
        raise ValueError(f"Increment both DinterVersion and Android versionCode (previously {previous}, {old_build})")


def aliases(version, sdk):
    """Fixed download name -> original build output. Preserve package filenames inside ZIPs."""
    return {
        "Dinter-Windows-x64-Setup.exe": f"Dinter-Windows-x64-Setup-{version}.exe",
        "Dinter-SDK.zip": f"Dinter-SDK-{sdk}.zip",
        "Dinter-NuGet.zip": f"Dinter.Sdk.{sdk}.nupkg",
        "Dinter-Node.tgz": f"xenano-labs-dinter-sdk-{sdk}.tgz",
        "Dinter-Python.zip": f"dinter_sdk-{sdk}-py3-none-any.whl",
        "Dinter-Python-source.tar.gz": f"dinter_sdk-{sdk}.tar.gz",
    }


def advertised(guides):
    names = set()
    for path, content in guides.items():
        urls = re.findall(r"https?://[^\s)<>]*/releases/[^\s)<>]+", content)
        for url in urls:
            if url == LATEST:
                continue
            if not url.startswith(DIRECT) or not re.fullmatch(NAME, url[len(DIRECT):]):
                raise ValueError(f"{path}: invalid download URL {url}")
            names.add(url[len(DIRECT):])
        references = set(re.findall(r"\]\[([^\]\n]+)\]", content))
        definitions = re.findall(r"^\[([^\]]+)\]:", content, re.MULTILINE)
        if references - set(definitions) or len(set(definitions)) != len(definitions):
            raise ValueError(f"{path}: undefined or duplicate Markdown references")
        if re.search(r"(?:SDK|SDK de Dinter) \d+\.\d+\.\d+|dinter-\d+-preview|<!-- download:", content):
            raise ValueError(f"{path}: stale version or unpublished link")
    if not names:
        raise ValueError("No direct downloads")
    return names


def download(url, expected=None):
    """Never use a GitHub token. Only small metadata files are kept in memory."""
    for attempt in range(5):
        try:
            with urlopen(url, timeout=90) as response:
                if response.status != 200 or not response.geturl().startswith("https://"):
                    raise ValueError("Unexpected HTTP response")
                if expected is None:
                    body = response.read(2_000_001)
                    if len(body) > 2_000_000:
                        raise ValueError("Oversized metadata")
                    return body
                size, digest = expected
                total = 0
                sha = hashlib.sha256()
                while chunk := response.read(1024 * 1024):
                    total += len(chunk)
                    if total > (size if size is not None else 150_000_000):
                        raise ValueError("Oversized asset")
                    sha.update(chunk)
                if (size is not None and total != size) or sha.hexdigest() != digest:
                    raise ValueError("Unexpected size or SHA-256")
                return
        except (OSError, HTTPException, ValueError) as error:
            if attempt == 4:
                raise RuntimeError(f"Anonymous download failed: {url}") from error
            time.sleep(2 ** attempt)


def validate_inventory(listing, version):
    if not re.fullmatch(VERSION, version) or listing["tag"] != "v" + version or listing["version"] != version:
        raise ValueError("Wrong public release")
    base = f"{RELEASES}download/v{version}/"
    assets = {}
    for entry in listing["assets"]:
        name = entry["name"]
        if (not re.fullmatch(NAME, name) or name in assets or name in METADATA
                or entry["downloadUrl"] != base + name or entry["bytes"] <= 0
                or not re.fullmatch("[0-9a-f]{64}", entry["sha256"])):
            raise ValueError(f"Invalid public asset: {name}")
        assets[name] = (entry["bytes"], entry["sha256"])
    if not assets:
        raise ValueError("Empty inventory")
    return assets


def validate_sums(sums, assets):
    expected = [f"{digest}  {name}" for name, (_, digest) in assets.items() if name != SUMS]
    if sums.decode().splitlines() != expected:
        raise ValueError("Permanent checksums differ from the inventory")


def verify_public(version, names, inventory_sha256=None):
    if not re.fullmatch(VERSION, version):
        raise ValueError("Expected a release version")
    base = f"{RELEASES}download/v{version}/"
    inventory = download(base + "assets.json")
    sums = download(base + "SHA256SUMS.txt")
    if inventory_sha256 is not None and hashlib.sha256(inventory).hexdigest() != inventory_sha256:
        raise ValueError("Public inventory differs from the verified draft")
    assets = validate_inventory(json.loads(inventory), version)
    if SUMS in names:
        validate_sums(download(base + SUMS), assets)
    missing = names - assets.keys() - METADATA
    if missing:
        raise ValueError(f"Missing public downloads: {sorted(missing)}")
    expected = [f"{digest}  {name}" for name, (_, digest) in assets.items()]
    expected.append(f"{hashlib.sha256(inventory).hexdigest()}  assets.json")
    if sums.decode().splitlines() != expected:
        raise ValueError("SHA256SUMS.txt differs from assets.json")
    with ThreadPoolExecutor(max_workers=5) as pool:
        list(pool.map(lambda name: download(base + name, assets[name]), assets))
    print(f"Verified {len(assets) + 2} public files for v{version} without credentials.")


def latest_version():
    listing = json.loads(download(DIRECT + "assets.json"))
    version = listing["version"]
    if not re.fullmatch(VERSION, version) or listing["tag"] != "v" + version:
        raise ValueError("Invalid Latest inventory")
    return version


def verify_latest(names, version=None, pin=None):
    """Follow the actual permanent URLs. Reject a stale redirect or a mixed release."""
    inventory = download(DIRECT + "assets.json")
    listing = json.loads(inventory)
    if not re.fullmatch(VERSION, listing["version"]) or listing["tag"] != "v" + listing["version"]:
        raise ValueError("Invalid Latest inventory")
    if version and listing["version"] != version:
        raise ValueError("Latest does not point at the verified release")
    if pin and hashlib.sha256(inventory).hexdigest() != pin:
        raise ValueError("Latest inventory differs from the verified draft")
    sums = download(DIRECT + SUMS)
    assets = validate_inventory(listing, listing["version"])
    if SUMS in assets:
        validate_sums(sums, assets)
        if (len(sums), hashlib.sha256(sums).hexdigest()) != assets[SUMS]:
            raise ValueError("Latest checksums differ from the inventory")
    elif listing["version"] != "3.1.2" or hashlib.sha256(sums).hexdigest() != BOOTSTRAP_SUMS:
        raise ValueError("Missing or unexpected download checksums")
    checks = {}
    for line in sums.decode().splitlines():
        digest, name = line.split("  ", 1)
        if name in checks or not re.fullmatch(NAME, name) or not re.fullmatch("[0-9a-f]{64}", digest):
            raise ValueError("Invalid checksum entry")
        if name in assets and assets[name][1] != digest:
            raise ValueError(f"Different inventory hash for {name}")
        checks[name] = digest
    missing = names - checks.keys() - {SUMS}
    if missing:
        raise ValueError(f"Missing permanent links: {sorted(missing)}")

    def verify(name):
        size = assets.get(name, (None,))[0]
        download(DIRECT + name, (size, checks[name]))

    with ThreadPoolExecutor(max_workers=5) as pool:
        list(pool.map(verify, names - {SUMS}))
    print(f"Verified {len(names)} permanent download URLs for {listing['tag']} without credentials.")


# 3.1.2 was published before permanent filenames. Its original inventory stays intact.
BOOTSTRAP_SUMS = "c5d680b527b3dafca8d100e805a0c7f8dae08a2645128972142133488dd11980"


def render(text, version, sdk_version):
    """Pin the SDK guides shipped inside the packages to their own original artifacts."""
    for stable, original in aliases(version, sdk_version).items():
        text = text.replace(DIRECT + stable, f"{RELEASES}download/v{version}/{original}")
    text = text.replace(DIRECT + SUMS, f"{RELEASES}download/v{version}/SHA256SUMS.txt")
    return (text.replace(".NET (ZIP)", ".NET").replace("Python (ZIP)", "Python")
            .replace("xenano-labs-dinter-sdk-*.tgz", f"xenano-labs-dinter-sdk-{sdk_version}.tgz")
            .replace("dinter_sdk-*.whl", f"dinter_sdk-{sdk_version}-py3-none-any.whl")
            .replace("Dinter.Sdk --source", f"Dinter.Sdk --version {sdk_version} --source"))
