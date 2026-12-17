"""Build the portable agent skills from reviewed sources, or check the public downloads."""
import argparse
import hashlib
import io
import re
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
SOURCES = {
    "dinter-documents": ROOT / ".agents/skills/dinter-documents",
    "dinter-relatos": HERE / "dinter-relatos",
    "dinter-direccion-creativa": HERE / "dinter-direccion-creativa",
}


def portable(name, source):
    files = {"LICENSE": ROOT / "LICENSE", "references/Spec/LICENSE.md": ROOT / "Spec/LICENSE.md"}
    # Preserve the relative links in the format and licence documents.
    for relative in ("Spec/ESPECIFICACION.md", "LICENSE", "TRADEMARKS.md",
                     "Examples/inputs/manifest.en.json", "Examples/inputs/manifest.es.json",
                     "Examples/inputs/recursos/dinter.png"):
        files["references/" + relative] = ROOT / relative
    files["scripts/deliver.py"] = HERE / "deliver.py"
    for module in ("__init__.py", "cli.py", "contract.py", "live.py"):
        files["scripts/dinter_sdk/" + module] = ROOT / "Sdk/python/dinter_sdk" / module
    files["scripts/dinter_sdk/manifest.schema.json"] = ROOT / "Spec/manifest.schema.json"
    if (source / "agents/openai.yaml").exists():
        files["agents/openai.yaml"] = source / "agents/openai.yaml"

    def link(match):
        path = (source / match[1]).resolve(strict=True)
        relative = path.relative_to(ROOT).as_posix()
        if relative == "Skills/authoring.md":
            return "](references/authoring.md)"
        if not relative.startswith(("Spec/", "Examples/")):
            raise ValueError(f"Unexpected reference {relative}")
        files["references/" + relative] = path
        return f"](references/{relative})"

    guide = (source / "SKILL.md").read_text(encoding="utf-8")
    guide = re.sub(r"\]\((\.\./[^)]+)\)", link, guide)
    technical = (HERE / "authoring.md").read_text(encoding="utf-8")
    technical = technical.replace("python deliver.py", "python ../scripts/deliver.py")
    technical = technical.replace("`../Sdk/python/`", "`../scripts/`")
    for match in re.finditer(r"\]\(([^)]+)\)", technical):
        path = (HERE / match[1]).resolve(strict=True)
        relative = path.relative_to(ROOT).as_posix()
        target = "start.json" if relative == "Skills/start.json" else relative
        files["references/" + target] = path
        technical = technical.replace(match[0], f"]({target})")
    if name == "dinter-direccion-creativa":
        files["references/direction.json"] = source / "references/direction.json"
        for asset in ("night.jpg", "platform.wav", "melody.wav"):
            files["references/recursos/" + asset] = ROOT / "Examples/collection/recursos" / asset
    elif name == "dinter-relatos":
        for asset in ("night.jpg", "platform.wav"):
            relative = "Examples/collection/recursos/" + asset
            files["references/" + relative] = ROOT / relative
    output = io.BytesIO()
    with zipfile.ZipFile(output, "w") as archive:
        def add(key, data):
            entry = zipfile.ZipInfo(f"{name}/{key}")
            entry.create_system = 3
            entry.external_attr = 0o100644 << 16
            archive.writestr(entry, data)

        add("SKILL.md", guide.encode("utf-8"))
        add("references/authoring.md", technical.encode("utf-8"))
        # The repository catalogue links to online downloads. Index only the bundled examples.
        examples = [key.removeprefix("references/Examples/") for key in sorted(files)
                    if key.startswith("references/Examples/") and key.endswith(".json")]
        catalogue = "# Included examples\n\n" + "".join(f"- [{path}]({path})\n" for path in examples)
        add("references/Examples/README.md", catalogue.encode("utf-8"))
        for key, path in sorted(files.items()):
            data = path.read_bytes() if path.suffix in {".jpg", ".png", ".wav"} else path.read_text(encoding="utf-8").encode("utf-8")
            add(key, data)
    return output.getvalue()


def build(check):
    hashes = []
    for name, source in SOURCES.items():
        data = portable(name, source)
        dest = HERE / f"{name}.zip"
        if check:
            if dest.read_bytes() != data:
                raise ValueError(f"Regenerate {dest.name} with python Skills/build.py")
        else:
            dest.write_bytes(data)
        hashes.append(f"{hashlib.sha256(data).hexdigest()}  {dest.name}\n")
    sums = HERE / "SHA256SUMS.txt"
    if check:
        if sums.read_text(encoding="utf-8") != "".join(hashes):
            raise ValueError("Skill checksums differ")
    else:
        sums.write_bytes("".join(hashes).encode())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    build(parser.parse_args().check)
