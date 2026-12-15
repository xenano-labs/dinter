"""Verify anonymous GitHub downloads before changing any public guide."""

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


def advertised(guides):
    """Check links as committed, independently of the version being built."""
    text = "\n".join(guides.values())
    links = re.findall(r"https?://[^\s)<>]*/releases/(?:download|tag)/[^\s)<>]+", text)
    versions, names = set(), set()
    for url in links:
        match = re.fullmatch(re.escape(RELEASES) + rf"(?:download/v({VERSION})/({NAME})|tag/v({VERSION}))", url)
        if not match:
            raise ValueError(f"Invalid release URL: {url}")
        version, name, tag = match.groups()
        versions.add(version or tag)
        if name:
            names.add(name)
    if len(versions) != 1 or not names:
        raise ValueError(f"Expected one public Preview, found {sorted(versions)}")
    version = versions.pop()
    bundles = {m[1] for n in names if (m := re.fullmatch(rf"Dinter-SDK-({VERSION})\.zip", n))}
    if len(bundles) != 1:
        raise ValueError("Expected one public SDK version")
    sdk = bundles.pop()
    for path, content in guides.items():
        references = set(re.findall(r"\]\[([^\]\n]+)\]", content))
        definitions = re.findall(r"^\[([^\]]+)\]:", content, re.MULTILINE)
        if references - set(definitions) or len(set(definitions)) != len(definitions):
            raise ValueError(f"{path}: undefined or duplicate Markdown references")
        if render(content, version, sdk) != content:
            raise ValueError(f"{path}: inconsistent public versions")
    return version, names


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
                    if total > size:
                        raise ValueError("Oversized asset")
                    sha.update(chunk)
                if (total, sha.hexdigest()) != (size, digest):
                    raise ValueError("Unexpected size or SHA-256")
                return
        except (OSError, HTTPException, ValueError) as error:
            if attempt == 4:
                raise RuntimeError(f"Anonymous download failed: {url}") from error
            time.sleep(2 ** attempt)


def verify_public(version, names, inventory_sha256=None):
    if not re.fullmatch(VERSION, version):
        raise ValueError("Expected a Preview version")
    base = f"{RELEASES}download/v{version}/"
    inventory = download(base + "assets.json")
    sums = download(base + "SHA256SUMS.txt")
    if inventory_sha256 is not None and hashlib.sha256(inventory).hexdigest() != inventory_sha256:
        raise ValueError("Public inventory differs from the verified draft")
    listing = json.loads(inventory)
    if listing["tag"] != "v" + version or listing["version"] != version:
        raise ValueError("Wrong public release")
    assets = {}
    for entry in listing["assets"]:
        name = entry["name"]
        if (not re.fullmatch(NAME, name) or name in assets or name in METADATA
                or entry["downloadUrl"] != base + name or entry["bytes"] <= 0
                or not re.fullmatch("[0-9a-f]{64}", entry["sha256"])):
            raise ValueError(f"Invalid public asset: {name}")
        assets[name] = (entry["bytes"], entry["sha256"])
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


def render(text, version, sdk_version):
    """Update release references only. Historical notes and minimum versions stay intact."""
    semver = VERSION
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
