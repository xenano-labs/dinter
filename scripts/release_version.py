"""Compute one immutable release plan and apply it in each clean build checkout."""

import hashlib
import json
import os
import re
import subprocess
import sys
from pathlib import Path
from xml.etree import ElementTree

from release_links import RELEASES, ROOT, VERSION, check_upgrade, download, validate_inventory


def number(value):
    if not re.fullmatch(VERSION, value, re.ASCII):
        raise ValueError(f"Invalid version: {value}")
    return tuple(map(int, value.split(".")))


def next_version(previous, floor):
    major, minor, patch = number(previous)
    return ".".join(map(str, max((major, minor, patch + 1), number(floor))))


def product(xml):
    props = ElementTree.fromstring(xml).find("PropertyGroup")
    return props.findtext("DinterVersion"), int(props.findtext("DinterBuildNumber"))


def published(release):
    tag = release["tag_name"]
    if not re.fullmatch("v" + VERSION, tag, re.ASCII):
        raise ValueError("Expected a stable Latest tag")
    digest, = (a["digest"] for a in release["assets"] if a["name"] == "assets.json")
    data = download(f"{RELEASES}download/{tag}/assets.json")
    if digest != "sha256:" + hashlib.sha256(data).hexdigest():
        raise ValueError("Latest inventory differs from GitHub's digest")
    listing = json.loads(data)
    return inventory_versions(listing, tag[1:])


def inventory_versions(listing, version):
    tag = "v" + version
    assets = validate_inventory(listing, version)
    sdk, = (m[1] for name in assets if (m := re.fullmatch(rf"Dinter-SDK-({VERSION})\.zip", name)))
    if tag == "v3.1.4":
        # Last manually versioned release, before the inventory included the mobile counter.
        version, build = product(subprocess.check_output(["git", "show", f"refs/tags/{tag}:Directory.Build.props"]))
        if version != tag[1:]:
            raise ValueError("Unexpected bootstrap version")
    else:
        build = listing["build"]
        if sdk != listing["sdkVersion"]:
            raise ValueError("SDK version differs from the published bundle")
    if type(build) is not int or build <= 0:
        raise ValueError("Invalid Android versionCode")
    return tag[1:], build, sdk


def plan(previous, baseline, requested=None):
    old, counter, sdk = previous
    floor, build, sdk_floor = baseline
    version = next_version(old, floor)
    if requested is not None:
        match = re.fullmatch(rf"v({VERSION})(-beta\.[0-9]+)?", requested, re.ASCII)
        if not match or number(match[1]) < number(version):
            raise ValueError(f"Expected a tag at or above v{version}")
        version = match[1]
    build = max(build, counter + 1)
    check_upgrade(old, version, counter, build)
    return {"previous": "v" + old, "tag": requested or "v" + version,
            "version": version, "build": build, "sdkVersion": next_version(sdk, sdk_floor)}


def baseline(root):
    return (*product((root / "Directory.Build.props").read_bytes()),
            json.loads((root / "Sdk/js/package.json").read_bytes())["version"])


def apply(values, root=ROOT):
    version, build, sdk = (values[key] for key in ("version", "build", "sdkVersion"))
    original, counter, old_sdk = baseline(root)
    if (number(version) < number(original) or number(sdk) < number(old_sdk)
            or type(build) is not int or not counter <= build <= 2_100_000_000
            or not re.fullmatch(rf"v{re.escape(version)}(-beta\.[0-9]+)?", values["tag"])):
        raise ValueError("Invalid release plan")

    changes = {}
    for path, before, after in (
        ("Directory.Build.props", f"<DinterVersion>{original}</DinterVersion>", f"<DinterVersion>{version}</DinterVersion>"),
        ("Directory.Build.props", f"<DinterBuildNumber>{counter}</DinterBuildNumber>", f"<DinterBuildNumber>{build}</DinterBuildNumber>"),
        ("Sdk/dotnet/Dinter.Sdk.csproj", f"<Version>{old_sdk}</Version>", f"<Version>{sdk}</Version>"),
        ("Sdk/js/package.json", f'"version": "{old_sdk}"', f'"version": "{sdk}"'),
        ("Sdk/python/pyproject.toml", f'version = "{old_sdk}"', f'version = "{sdk}"'),
        ("Tests/SdkConsumer/SdkConsumer.csproj", f'Include="Dinter.Sdk" Version="{old_sdk}"',
         f'Include="Dinter.Sdk" Version="{sdk}"'),
    ):
        file = root / path
        content = changes[file] if file in changes else file.read_bytes()
        if content.count(before.encode()) != 1:
            raise ValueError(f"Expected exactly one {before} in {path}")
        changes[file] = content.replace(before.encode(), after.encode())
    for file, content in changes.items():
        file.write_bytes(content)
    print(f"Building Dinter {version}, Android {build}, SDK {sdk}")


def main():
    if sys.argv[1:] == ["apply"]:
        apply(json.loads(os.environ["DINTER_RELEASE_PLAN"]))
        return
    if sys.argv[1:] != ["plan"]:
        raise SystemExit("Use plan or apply")
    repo = os.environ["GITHUB_REPOSITORY"]
    latest = json.loads(subprocess.check_output(["gh", "api", f"repos/{repo}/releases/latest"]))
    requested = os.environ["GITHUB_REF_NAME"] if os.environ["GITHUB_REF_TYPE"] == "tag" else None
    values = plan(published(latest), baseline(ROOT), requested)
    previous = "refs/tags/" + values["previous"]
    subprocess.run(["git", "merge-base", "--is-ancestor", previous, "HEAD"], check=True)
    if subprocess.check_output(["git", "rev-list", "--count", previous + "..HEAD"]).strip() == b"0":
        raise ValueError("This commit is already Latest")
    payload = json.dumps(values, separators=(",", ":"))
    print(payload)
    with Path(os.environ["GITHUB_OUTPUT"]).open("a", encoding="utf-8") as output:
        print("plan=" + payload, "tag=" + values["tag"], "previous=" + values["previous"], sep="\n", file=output)


if __name__ == "__main__":
    main()
