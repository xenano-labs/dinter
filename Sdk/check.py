# SPDX-License-Identifier: MPL-2.0
"""Verify interoperable reading and writing with the .NET reference CLI."""

import argparse
import hashlib
import json
import os
import shutil
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

from contract_cases import cases

SDK = Path(__file__).resolve().parent
REPO = SDK.parent


def run(command, *args, valid=True, env=None):
    result = subprocess.run([*command, *map(str, args)], cwd=REPO, env=env,
                            capture_output=True, encoding="utf-8", errors="replace")
    if (result.returncode == 0) != valid:
        raise RuntimeError(f"Unexpected result for {command} {args}\n{result.stdout}\n{result.stderr}")
    return result.stdout


def file_hash(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def check(dotnet, node):
    env = os.environ.copy()
    env["PYTHONPATH"] = os.pathsep.join(filter(None, (str(SDK / "python"), env.get("PYTHONPATH"))))
    env["PYTHONIOENCODING"] = "utf-8"
    commands = {
        "js": [node, str(SDK / "js" / "cli.mjs")],
        "py": [sys.executable, "-m", "dinter_sdk.cli"],
        "dotnet": [str(dotnet)],
    }

    def invoke(implementation, *args, valid=True):
        return run(commands[implementation], *args, valid=valid, env=env)

    def round_trip(work, source, version, resources):
        expected = json.loads(source.read_text(encoding="utf-8"))
        for writer in commands:
            output = work / f"{writer}-v{version}.dint"
            invoke(writer, "pack", source, output)
            for reader in commands:
                invoke(reader, "validate", output)
            for reader in ("js", "py"):
                inspected = json.loads(invoke(reader, "inspect", output))
                assert inspected["manifest"] == expected
                assert {item["path"]: item["sha256"] for item in inspected["resources"]} == resources
            digest = file_hash(output)
            invoke(writer, "pack", source, output, valid=False)
            assert file_hash(output) == digest
        return work / f"dotnet-v{version}.dint"

    with tempfile.TemporaryDirectory(prefix="dinter-sdk-check-") as directory:
        work = Path(directory)
        from jsonschema import Draft202012Validator
        sys.path.insert(0, str(SDK / "python"))
        from dinter_sdk import DinterError, pack, read_package

        import brotli

        suite = list(cases())
        # Construct independent one-entry archives so even rejected manifests
        # reach each reader, and preserve decimal tokens across the Node bridge.
        for item in suite:
            if not item["name"].startswith("decimal-"):
                continue
            raw = json.dumps(item["manifest"]).encode()
            item["raw"] = raw.decode()
            stream = brotli.compress(raw)
            index = struct.pack("<IH13sII", 1, 13, b"manifest.json", len(raw), len(stream))
            archive = struct.pack("<8sBQI", b"DINT\r\n\x1a\n", 1, 21 + len(stream), len(index)) + stream + brotli.compress(index)
            path = work / (item["name"] + "-input.dint")
            path.write_bytes(archive)
            item["archive"] = str(path)
            invoke("dotnet", "validate", path, valid=item["valid"])
            try:
                read_package(archive)
            except DinterError:
                assert not item["valid"], item["name"]
            else:
                assert item["valid"], item["name"]
        schema = Draft202012Validator(json.loads((REPO / "Spec/manifest.schema.json").read_text(encoding="utf-8")))
        samples = sorted((REPO / "Examples").rglob("*.dint"))
        for path in samples:
            read_package(path.read_bytes())
        matrix = work / "matrix.json"
        matrix.write_text(json.dumps(suite), encoding="utf-8")
        run([node, str(SDK / "check-contract.mjs")], matrix, *samples, env=env)
        assets = work / "recursos"
        assets.mkdir()
        for case in suite:
            name, manifest, valid = case["name"], case["manifest"], case["valid"]
            if case["structural"] or valid:
                assert schema.is_valid(manifest) == valid, name
            files = {}
            if "pdf" in case:
                files["recursos/source.pdf"] = case["pdf"].encode()
                (assets / "source.pdf").write_bytes(case["pdf"].encode())
            try:
                payload = pack(manifest, files)
            except DinterError:
                assert not valid, name
            else:
                assert valid and read_package(payload).manifest == manifest, name
            source, output = work / f"{name}.json", work / f"{name}.dint"
            source.write_text(json.dumps(manifest), encoding="utf-8")
            invoke("dotnet", "pack", source, output, valid=valid)
            assert output.exists() == valid, name
        print(f"OK: {len(suite)} contract cases and {len(samples)} example packages.", flush=True)

        ladera = REPO / "Examples" / "ladera"
        source = ladera / "manifest.json"
        original_resources = {f"recursos/{file.name}": file_hash(file) for file in (ladera / "recursos").iterdir()
                              if file.suffix in {".png", ".wav"}}
        native = round_trip(work, source, 1, original_resources)

        video = assets / "visit.mp4"
        shutil.copyfile(REPO / "Examples" / "media" / "ladera-solar.mp4", video)
        modern = {"format": "interactive-document", "version": 2, "title": "Visita",
                  "pages": [{"id": "visita", "title": "Visita", "blocks": [
                      {"type": "video", "title": "Demostración", "resource": "recursos/visit.mp4"},
                  ]}]}
        version2 = work / "manifest.json"
        version2.write_text(json.dumps(modern, ensure_ascii=False), encoding="utf-8")
        round_trip(work, version2, 2, {"recursos/visit.mp4": file_hash(video)})

        def malformed(name, contents):
            entry = work / name
            entry.write_bytes(contents)
            for reader in commands:
                invoke(reader, "validate", entry, valid=False)

        good = native.read_bytes()
        malformed("truncated.dint", good[:-1])
        malformed("trailing-data.dint", good + b"\0")
        malformed("bad-version.dint", good[:8] + b"\xff" + good[9:])
        malformed("bad-offset.dint", good[:9] + b"\xff" * 8 + good[17:])
        round_trip(work, REPO / "Examples" / "v3" / "Decision-es.json", 3, {})

        malformed("corrupt-resource.dint", good[:21] + b"\xff" * 10 + good[31:])

        missing = work / "missing.json"
        missing.write_text('{"format":"interactive-document","version":1,"title":"", "pages":[]}', encoding="utf-8")
        duplicate = work / "duplicate.json"
        duplicate.write_bytes(version2.read_bytes().replace(b'{"format":', b'{"title":"duplicate","format":', 1))
        modern["pages"][0]["blocks"][0]["resource"] = "recursos/../visit.mp4"
        unsafe = work / "unsafe.json"
        unsafe.write_text(json.dumps(modern), encoding="utf-8")
        cycle = work / "cycle.json"
        live = json.loads((REPO / "Examples" / "v3" / "Decision-es.json").read_text(encoding="utf-8"))
        live["live"]["rules"]["volume"]["expr"] = ["rule", "volume"]
        cycle.write_text(json.dumps(live), encoding="utf-8")
        direction = work / "direction"
        folder = direction / "recursos"
        folder.mkdir(parents=True)
        for name in ("melody.wav", "platform.wav", "night.jpg"):
            shutil.copyfile(REPO / "Examples/collection/recursos" / name, folder / name)
        sample = direction / "direction.json"
        shutil.copyfile(REPO / "Skills/dinter-direccion-creativa/references/direction.json", sample)
        round_trip(direction, sample, 3, {"recursos/" + f.name: file_hash(f) for f in folder.iterdir()})
        notes = work / "notes.json"
        for index, (note, valid) in enumerate((("\u0085", False), ("\ufeff", True), ("🌘" * 1001, False))):
            notes.write_text(json.dumps({"format": "interactive-document", "version": 3, "title": "Notes",
                "pages": [{"id": "p", "title": "Note", "blocks": [{"type": "text", "text": "a",
                    "spans": [{"text": "a", "note": note}]}]}]}), encoding="utf-8")
            for writer in commands:
                invoke(writer, "pack", notes, work / f"note-{index}-{writer}.dint", valid=valid)
        bad_visit = direction / "unknown-page.json"
        bad_sound = direction / "invalid-sound.json"
        test = json.loads(sample.read_text(encoding="utf-8"))
        test["live"]["rules"]["found"]["expr"] = ["visited", "unknown"]
        bad_visit.write_text(json.dumps(test), encoding="utf-8")
        test["live"]["rules"]["found"]["expr"] = ["visited", "archive"]
        test["live"]["bindings"]["key"]["sound"] = "loop"
        bad_sound.write_text(json.dumps(test), encoding="utf-8")
        for bad in (missing, duplicate, unsafe, cycle, bad_visit, bad_sound):
            for writer in commands:
                invoke(writer, "pack", bad, work / "never-created.dint", valid=False)
            assert not (work / "never-created.dint").exists()
    print("OK: interoperable v1/v2/v3 packages, resource hashes, exclusive output and invalid packages.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet-cli", type=Path, required=True)
    parser.add_argument("--node", default="node")
    args = parser.parse_args()
    check(args.dotnet_cli.resolve(), args.node)
