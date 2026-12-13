"""Reproduce the example packages using the official Dinter tool."""

import argparse
import json
import shutil
import subprocess
from pathlib import Path
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[1]
EXAMPLES = ROOT / "Examples"
TOOL = ROOT / "Tool" / "bin" / "Release" / "net10.0" / "dinter.dll"


def dinter(*arguments, capture=False):
    return subprocess.run(
        ["dotnet", str(TOOL), *map(str, arguments)], cwd=ROOT, check=True,
        capture_output=capture, encoding="utf-8",
    ).stdout


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT / "artifacts" / "examples")
    parser.add_argument("--update-v2", action="store_true", help="Refresh tracked v2 packages")
    args = parser.parse_args()
    catalog = json.loads((EXAMPLES / "catalog.json").read_text(encoding="utf-8"))
    manifests = {entry["manifest"] for entry in catalog}
    tracked = {entry["tracked"] for entry in catalog if "tracked" in entry}
    assert manifests == {path.relative_to(EXAMPLES).as_posix() for path in EXAMPLES.rglob("*.json")
                         if path.name != "catalog.json"}, "Example source inventory differs from the catalogue"
    if not args.update_v2:
        assert tracked == {path.relative_to(EXAMPLES).as_posix() for path in EXAMPLES.rglob("*.dint")}, +            "Tracked packages differ from the catalogue"
    assert len({entry["asset"] for entry in catalog}) == len(catalog), "Duplicate example output names"
    subprocess.run(["dotnet", "build", "Tool", "-c", "Release", "--nologo"], cwd=ROOT, check=True)
    args.output.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix="dinter-examples-", dir=args.output) as stage:
        for entry in catalog:
            output = Path(stage).resolve() / entry["asset"]
            dinter("pack", EXAMPLES / entry["manifest"], output)
            dinter("validate", output)
            generated = json.loads(dinter("inspect", output, "--canonical", capture=True))
            if generated["manifest"]["version"] != entry["format"]:
                raise ValueError(f"{output.name}: wrong format version in catalogue")
            if "tracked" in entry:
                source = EXAMPLES / entry["tracked"]
                if args.update_v2 and entry["format"] == 2:
                    shutil.copyfile(output, source)
                dinter("validate", source)
                if json.loads(dinter("inspect", source, "--canonical", capture=True)) != generated:
                    raise ValueError(f"{source.name}: checked-in package differs from the reproducible output")
        for entry in catalog:
            (Path(stage) / entry["asset"]).replace(args.output / entry["asset"])


if __name__ == "__main__":
    main()
