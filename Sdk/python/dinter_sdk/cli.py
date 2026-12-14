# SPDX-License-Identifier: MPL-2.0
import argparse
import hashlib
import json
import sys
from pathlib import Path

from . import DinterError, pack, read_package
from .contract import MAX_MANIFEST, MAX_PACKAGE, MAX_RESOURCE, parse_manifest, require


def read_file(path, limit):
    require(path.is_file() and path.stat().st_size <= limit, f"Invalid or oversized file: {path}")
    with path.open("rb") as source:
        data = source.read(limit + 1)
    require(len(data) <= limit, f"Invalid or oversized file: {path}")
    return data


def main(argv=None):
    parser = argparse.ArgumentParser(prog="dinter-py")
    actions = parser.add_subparsers(dest="action", required=True)
    pack_parser = actions.add_parser("pack")
    pack_parser.add_argument("source", type=Path)
    pack_parser.add_argument("destination", type=Path)
    for action in ("inspect", "validate"):
        actions.add_parser(action).add_argument("source", type=Path)
    args = parser.parse_args(argv)
    try:
        if args.action == "pack":
            require(args.destination.suffix.lower() == ".dint", "Output extension must be .dint")
            raw = read_file(args.source, MAX_MANIFEST)
            _, names = parse_manifest(raw)
            root = args.source.resolve().parent
            remaining = MAX_PACKAGE - len(raw)
            resources = {}
            for name in sorted(names):
                path = (root / name).resolve(strict=True)
                require(path.is_relative_to(root), f"Resource escapes the manifest directory: {name}")
                resources[name] = read_file(path, min(MAX_RESOURCE, remaining))
                remaining -= len(resources[name])
            output = pack(raw, resources)
            with args.destination.open("xb") as file:
                try:
                    file.write(output)
                    file.flush()
                except OSError:
                    file.close()
                    args.destination.unlink(missing_ok=True)
                    raise
            print(f"Created: {args.destination}")
        else:
            result = read_package(read_file(args.source, MAX_PACKAGE))
            if args.action == "validate":
                print(f"Valid package: {result.manifest['title']}")
            else:
                print(json.dumps({"manifest": result.manifest, "resources": [
                    {"path": path, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}
                    for path, data in result.resources.items()
                ]}, ensure_ascii=True, indent=2))
        return 0
    except (OSError, DinterError) as error:
        print(error, file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
