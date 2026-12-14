# SPDX-License-Identifier: MPL-2.0
"""Build installable Node.js and Python packages with the repository's schema."""

import argparse
import json
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

SDK = Path(__file__).resolve().parent
REPO = SDK.parent


def build(output, *, no_isolation=False):
    output.mkdir(parents=True, exist_ok=True)
    npm = shutil.which("npm")
    if npm is None:
        raise SystemExit("npm was not found on PATH")
    with tempfile.TemporaryDirectory(prefix="dinter-sdk-build-") as directory:
        staging = Path(directory)
        packages = staging / "packages"
        packages.mkdir()
        shutil.copytree(SDK / "js", staging / "js", ignore=shutil.ignore_patterns("node_modules"))
        shutil.copytree(SDK / "python", staging / "python", ignore=shutil.ignore_patterns(
            "__pycache__", "build", "dist", "*.egg-info", ".venv"
        ))
        for package in ("js", "python"):
            shutil.copyfile(REPO / "LICENSE", staging / package / "LICENSE")
            shutil.copyfile(SDK / "README.md", staging / package / "README.md")
        for location in ("js", "python/dinter_sdk"):
            shutil.copyfile(REPO / "Spec" / "manifest.schema.json", staging / location / "manifest.schema.json")
        subprocess.run([npm, "pack", "--ignore-scripts", "--pack-destination", str(packages)],
                       cwd=staging / "js", check=True)
        command = [sys.executable, "-m", "build", "--wheel", "--outdir", str(packages)]
        if no_isolation:
            command.append("--no-isolation")
        subprocess.run(command, cwd=staging / "python", check=True)
        version = json.loads((staging / "js" / "package.json").read_text(encoding="utf-8"))["version"]
        if not (packages / f"dinter_sdk-{version}-py3-none-any.whl").is_file():
            raise ValueError("Both SDK packages must declare the same version.")
        bundle = packages / f"Dinter-SDK-{version}.zip"
        with zipfile.ZipFile(bundle, "x", compression=zipfile.ZIP_DEFLATED) as archive:
            for package in sorted(packages.iterdir()):
                if package != bundle:
                    archive.write(package, package.name)
            for name in ("README.md", "README.es.md"):
                archive.write(SDK / name, name)
            archive.write(REPO / "LICENSE", "LICENSE")
            for name in ("manifest.schema.json", "FORMAT.en.md", "ESPECIFICACION.md", "LICENSE.md"):
                archive.write(REPO / "Spec" / name, f"Spec/{name}")
            for file in sorted((REPO / "Examples" / "v3").glob("*")):
                if file.is_file():
                    archive.write(file, "ejemplos/v3/" + file.name)
            example = REPO / "Examples" / "ladera"
            for file in sorted(example.rglob("*")):
                if file.is_file():
                    archive.write(file, (Path("ejemplos/ladera") / file.relative_to(example)).as_posix())
        for package in packages.iterdir():
            shutil.copyfile(package, output / package.name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out-dir", type=Path, default=REPO / "artifacts" / "sdk")
    parser.add_argument("--no-isolation", action="store_true", help="use locally installed Python build tools")
    args = parser.parse_args()
    build(args.out_dir.resolve(), no_isolation=args.no_isolation)
