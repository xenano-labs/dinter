"""Verify the standalone downloads without relying on the repository layout for skill assets."""
import json
import re
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

cli = Path(__file__).resolve().parents[2] / "Tool/bin/Release/net10.0/dinter.dll"
folder = Path(sys.argv[1])
with tempfile.TemporaryDirectory() as work:
    for name, example in (("dinter-documents", "v3/Decision-en.json"),
                          ("dinter-relatos", "collection/Passenger-es.json"),
                          ("dinter-direccion-creativa", "direction.json")):
        with zipfile.ZipFile(folder / (name + ".zip")) as archive:
            assert all(p.startswith(name + "/") and ".." not in p.split("/") for p in archive.namelist())
            archive.extractall(work)
        skill = Path(work) / name
        guide = (skill / "SKILL.md").read_text(encoding="utf-8")
        assert guide.startswith("---\nname: " + name + "\ndescription: ")
        for link in re.findall(r"\]\(([^)]+)\)", guide):
            if not link.startswith("https://"):
                target = (skill / link).resolve(strict=True)
                assert target.is_relative_to(skill.resolve())
        manifest = skill / ("references" if name == "dinter-direccion-creativa" else "references/Examples") / example
        output = skill / "sample.dint"
        subprocess.run(["dotnet", cli, "pack", manifest, output], cwd=skill, check=True)
        subprocess.run(["dotnet", cli, "validate", output], cwd=skill, check=True)
        # Act as an external agent with only the downloaded skill, dependencies and source files.
        attachment = skill / "delivery.dint"
        command = [sys.executable, "-E", skill / "scripts/deliver.py", manifest, attachment]
        subprocess.run(command, cwd=skill, check=True)
        subprocess.run(["dotnet", cli, "validate", attachment], cwd=skill, check=True)
        with zipfile.ZipFile(attachment.with_suffix(".zip")) as delivery:
            assert delivery.namelist() == [attachment.name]
            assert delivery.read(attachment.name) == attachment.read_bytes()
        if name == "dinter-direccion-creativa":
            def evaluate(*steps):
                return json.loads(subprocess.check_output(["dotnet", cli, "evaluate", output, *steps], cwd=skill))
            assert "key" not in evaluate("--visit=hall")["visible"]
            assert "key" in evaluate("--visit=hall", "--visit=archive", "--visit=hall")["visible"]
            assert "chime" in evaluate("--visit=box", "lift=true")["visible"]
