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
        example_path = Path("references" if name == "dinter-direccion-creativa" else "references/Examples") / example
        with zipfile.ZipFile(folder / (name + ".zip")) as archive:
            assert all(p.startswith(name + "/") and ".." not in p.split("/") for p in archive.namelist())
            # Exercise each documented install layout. These are filesystem checks, not agent runs.
            for parent in (".agents/skills", ".opencode/skills", ".claude/skills", ".hermes/skills", "skills"):
                root = Path(work) / parent
                archive.extractall(root)
                skill = root / name
                assert (skill / "SKILL.md").is_file()
                assert (skill / "scripts/deliver.py").is_file()
                assert (skill / "scripts/dinter_sdk/manifest.schema.json").is_file()
                # Exercise the installed packer from a separate working directory in every layout.
                workspace = Path(work) / "output folder" / parent / name
                workspace.mkdir(parents=True)
                manifest = skill / example_path
                attachment = workspace / "delivery.dint"
                command = [sys.executable, "-E", skill / "scripts/deliver.py", manifest, attachment]
                subprocess.run(command, cwd=workspace, check=True)
                subprocess.run(["dotnet", cli, "validate", attachment], cwd=workspace, check=True)
                with zipfile.ZipFile(attachment.with_suffix(".zip")) as delivery:
                    assert delivery.namelist() == [attachment.name]
                    assert delivery.read(attachment.name) == attachment.read_bytes()
        # The archive contents are identical. Check the references and reader once per skill.
        skill = Path(work) / ".agents/skills" / name
        guide = (skill / "SKILL.md").read_text(encoding="utf-8")
        assert guide.startswith("---\nname: " + name + "\ndescription: ")
        for source in skill.rglob("*.md"):
            for link in re.findall(r"\]\(([^)]+)\)", source.read_text(encoding="utf-8")):
                if link.startswith(("https://", "http://", "#")):
                    continue
                target = (source.parent / link.partition("#")[0]).resolve()
                assert target.is_relative_to(skill.resolve()) and target.is_file(), (source, link)
        for language in ("en", "es"):
            inputs = skill / "references/Examples/inputs" / f"manifest.{language}.json"
            subprocess.run(["dotnet", cli, "pack", inputs, skill / f"inputs-{language}.dint"], cwd=skill, check=True)
        manifest = skill / example_path
        output = skill / "sample.dint"
        subprocess.run(["dotnet", cli, "pack", manifest, output], cwd=skill, check=True)
        subprocess.run(["dotnet", cli, "validate", output], cwd=skill, check=True)
        workspace = Path(work) / "output folder" / name
        workspace.mkdir(parents=True)
        starter = workspace / "start.dint"
        subprocess.run([sys.executable, "-E", skill / "scripts/deliver.py",
                        skill / "references/start.json", starter], cwd=workspace, check=True)
        subprocess.run(["dotnet", cli, "validate", starter], cwd=workspace, check=True)
        if name == "dinter-direccion-creativa":
            def evaluate(*steps):
                return json.loads(subprocess.check_output(["dotnet", cli, "evaluate", output, *steps], cwd=skill))
            assert "key" not in evaluate("--visit=hall")["visible"]
            assert "key" in evaluate("--visit=hall", "--visit=archive", "--visit=hall")["visible"]
            assert "chime" in evaluate("--visit=box", "lift=true")["visible"]
