# SPDX-License-Identifier: MPL-2.0
"""Build installable NuGet, npm and Python packages with the repository's schema."""

import argparse
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path
from xml.etree import ElementTree

SDK = Path(__file__).resolve().parent
REPO = SDK.parent
sys.path.insert(0, str(REPO / "scripts"))
from release_links import render


def build(output, *, no_isolation=False):
    output.mkdir(parents=True, exist_ok=True)
    version = json.loads((SDK / "js/package.json").read_text(encoding="utf-8"))["version"]
    expected = {f"Dinter.Sdk.{version}.nupkg", f"xenano-labs-dinter-sdk-{version}.tgz",
                f"dinter_sdk-{version}-py3-none-any.whl", f"dinter_sdk-{version}.tar.gz"}
    subprocess.run([sys.executable, str(REPO / "Skills" / "build.py"), "--check"], check=True)
    npm = shutil.which("npm")
    if npm is None:
        raise SystemExit("npm was not found on PATH")
    with tempfile.TemporaryDirectory(prefix="dinter-sdk-build-") as directory:
        staging = Path(directory)
        product = ElementTree.parse(REPO / "Directory.Build.props").findtext("./PropertyGroup/DinterVersion")
        for name in ("README.md", "README.es.md"):
            guide = render((SDK / name).read_text(encoding="utf-8"), product, version)
            (staging / name).write_text(guide, encoding="utf-8", newline="\n")
        packages = staging / "packages"
        packages.mkdir()
        shutil.copytree(SDK / "js", staging / "js", ignore=shutil.ignore_patterns("node_modules"))
        shutil.copytree(SDK / "python", staging / "python", ignore=shutil.ignore_patterns(
            "__pycache__", "build", "dist", "*.egg-info", ".venv"
        ))
        subprocess.run(["dotnet", "pack", str(SDK / "dotnet"), "-c", "Release", "--output", str(packages),
                        f"-p:DinterSdkReadme={staging / 'README.md'}"],
                       cwd=REPO, check=True)
        for package in ("js", "python"):
            shutil.copyfile(REPO / "LICENSE", staging / package / "LICENSE")
            shutil.copyfile(staging / "README.md", staging / package / "README.md")
        for location in ("js", "python/dinter_sdk"):
            shutil.copyfile(REPO / "Spec" / "manifest.schema.json", staging / location / "manifest.schema.json")
        subprocess.run([npm, "pack", "--ignore-scripts", "--pack-destination", str(packages)],
                       cwd=staging / "js", check=True)
        command = [sys.executable, "-m", "build", "--sdist", "--wheel", "--outdir", str(packages)]
        if no_isolation:
            command.append("--no-isolation")
        subprocess.run(command, cwd=staging / "python", check=True)
        if {path.name for path in packages.iterdir()} != expected:
            raise ValueError(f"Expected matching SDK distributions: {sorted(expected)}")
        bundle = packages / f"Dinter-SDK-{version}.zip"
        with zipfile.ZipFile(bundle, "x", compression=zipfile.ZIP_DEFLATED) as archive:
            for package in sorted(packages.iterdir()):
                if package != bundle:
                    archive.write(package, package.name)
            for name in ("README.md", "README.es.md"):
                archive.write(staging / name, name)
            archive.write(REPO / "LICENSE", "LICENSE")
            for name in ("dinter-documents.zip", "dinter-relatos.zip", "dinter-direccion-creativa.zip", "SHA256SUMS.txt"):
                archive.write(REPO / "Skills" / name, "Skills/" + name)
            for name in ("manifest.schema.json", "FORMAT.en.md", "ESPECIFICACION.md", "LICENSE.md"):
                archive.write(REPO / "Spec" / name, f"Spec/{name}")
            for file in sorted((REPO / "Examples" / "v3").glob("*")):
                if file.is_file():
                    archive.write(file, "ejemplos/v3/" + file.name)
            example = REPO / "Examples" / "ladera"
            for file in sorted(example.rglob("*")):
                if file.is_file():
                    archive.write(file, (Path("ejemplos/ladera") / file.relative_to(example)).as_posix())
        hashes = "".join(f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}\n"
                         for p in sorted(packages.iterdir()))
        (packages / "SHA256SUMS.txt").write_bytes(hashes.encode())
        for package in packages.iterdir():
            shutil.copyfile(package, output / package.name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out-dir", type=Path, default=REPO / "artifacts" / "sdk")
    parser.add_argument("--no-isolation", action="store_true", help="use locally installed Python build tools")
    args = parser.parse_args()
    build(args.out_dir.resolve(), no_isolation=args.no_isolation)
