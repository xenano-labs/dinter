import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path
from xml.etree import ElementTree

root = Path(__file__).resolve().parents[2]


def run(packages, examples, files):
    with tempfile.TemporaryDirectory(prefix="dinter-consumer-") as directory:
        work = Path(directory)
        shutil.copyfile(root / "global.json", work / "global.json")
        for name in ("SdkConsumer.csproj", "Program.cs"):
            shutil.copyfile(Path(__file__).parent / name, work / name)
        out = work / "created"
        out.mkdir()
        with zipfile.ZipFile(next(packages.glob('Dinter.Sdk.*.nupkg'))) as archive:
            # Windows worktrees may use CRLF even when the package was built on Linux.
            schema = archive.read("Spec/manifest.schema.json").replace(b"\r\n", b"\n")
            assert schema == (root / "Spec/manifest.schema.json").read_bytes().replace(b"\r\n", b"\n")
            spec = ElementTree.fromstring(archive.read("Dinter.Sdk.nuspec"))
            assert not spec.findall('.//{*}dependency'), "Unexpected external NuGet dependencies"
            assert 'lib/net10.0/es/Dinter.Sdk.resources.dll' in archive.namelist()
        subprocess.run(["dotnet", "restore", "--source", packages, "--packages", work / "cache",
                        "-p:NuGetAudit=false"], cwd=work, check=True)
        subprocess.run(["dotnet", "run", "--no-restore", "-c", "Release", "--",
                        examples, out, root / "Examples/media/ladera-solar.mp4", *files], cwd=work, check=True)
        for file in out.glob("*.dint"):
            subprocess.run(["dotnet", root / "Tool/bin/Release/net10.0/dinter.dll", "validate", file], check=True)


if __name__ == "__main__":
    run(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(), [Path(p).resolve() for p in sys.argv[3:]])
