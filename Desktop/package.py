import argparse
import io
import plistlib
import stat
import tarfile
from xml.etree import ElementTree
from pathlib import Path, PurePosixPath
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
PROPERTIES = ElementTree.parse(ROOT / "Directory.Build.props").getroot()
VERSION = PROPERTIES.findtext("./PropertyGroup/DinterVersion")
BUILD = PROPERTIES.findtext("./PropertyGroup/DinterBuildNumber")
if not VERSION or not BUILD:
    raise ValueError("DinterVersion and DinterBuildNumber are required.")
MIME = "application/vnd.dinter.document"
ICONS = ROOT / "Viewer" / "Assets"


def bundle_metadata():
    return {
        "CFBundleName": "Dinter",
        "CFBundleDisplayName": "Dinter",
        "CFBundleIdentifier": "app.dinter.reader",
        "CFBundleExecutable": "Dinter",
        "CFBundleIconFile": "Dinter.icns",
        "CFBundlePackageType": "APPL",
        "CFBundleShortVersionString": VERSION,
        "CFBundleVersion": BUILD,
        "LSMinimumSystemVersion": "14.0",
        "NSHighResolutionCapable": True,
        "CFBundleDocumentTypes": [{
            "CFBundleTypeName": "Documento Dinter", "CFBundleTypeRole": "Editor",
            "LSHandlerRank": "Owner", "LSItemContentTypes": ["app.dinter.document"],
        }],
        "UTExportedTypeDeclarations": [{
            "UTTypeIdentifier": "app.dinter.document", "UTTypeDescription": "Documento Dinter",
            "UTTypeConformsTo": ["public.data"],
            "UTTypeTagSpecification": {"public.filename-extension": ["dint", "dinter"], "public.mime-type": [MIME]},
        }],
    }


def published_files(publish):
    for path in sorted(publish.rglob("*")):
        if path.is_file():
            native = path.name == "Dinter" or path.suffix in {".so", ".dylib"}
            yield path.relative_to(publish).as_posix(), path.read_bytes(), 0o755 if native else 0o644


def package_mac(publish, destination):
    from PIL import Image

    icon = io.BytesIO()
    with Image.open(ICONS / "Dinter.png") as original:
        original.save(icon, format="ICNS")

    root = "Dinter.app/Contents"
    with ZipFile(destination, "w", compression=ZIP_DEFLATED, compresslevel=6) as archive:
        def add(name, data, mode=0o644):
            entry = ZipInfo(f"{root}/{name}")
            entry.create_system = 3
            entry.external_attr = (stat.S_IFREG | mode) << 16
            archive.writestr(entry, data, compress_type=ZIP_DEFLATED)

        add("Info.plist", plistlib.dumps(bundle_metadata()))
        add("Resources/Dinter.icns", icon.getvalue())
        for name, data, mode in published_files(publish):
            add(f"MacOS/{name}", data, mode)


def tarball(files):
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w:gz", compresslevel=6) as archive:
        directories = set()
        for name, data, mode in files:
            for parent in reversed(PurePosixPath(name).parents):
                if parent == PurePosixPath(".") or parent in directories:
                    continue
                directory = tarfile.TarInfo(f"./{parent}")
                directory.type = tarfile.DIRTYPE
                directory.mode = 0o755
                directory.uname = directory.gname = "root"
                archive.addfile(directory)
                directories.add(parent)
            member = tarfile.TarInfo(f"./{name}")
            member.mode = mode
            member.size = len(data)
            member.uname = member.gname = "root"
            archive.addfile(member, io.BytesIO(data))
    return buffer.getvalue()


def write_deb(destination, members):
    with destination.open("wb") as file:
        file.write(b"!<arch>\n")
        for name, data in members:
            header = f"{name:<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{len(data):<10}`\n"
            file.write(header.encode("ascii"))
            file.write(data)
            if len(data) % 2:
                file.write(b"\n")


def package_deb(publish, destination, architecture):
    control = f"""Package: dinter
Version: {VERSION}
Architecture: {architecture}
Section: graphics
Priority: optional
Maintainer: Dinter
Depends: alsa-utils, libc6, libgcc-s1, libstdc++6, libx11-6, libice6, libsm6, libfontconfig1, libx11-xcb1, libxcb1, libxext6, libxi6, libxrandr2, libxcursor1, libxkbcommon0, zlib1g, libsecret-tools, libicu72 | libicu74 | libicu76 | libicu77 | libicu78 | libicu79
Description: Editor y lector de documentos interactivos Dinter
 Crea y edita documentos en Dinter y abre sus recursos locales sin conexión.
"""
    desktop = f"""[Desktop Entry]
Type=Application
Name=Dinter
Comment=Editor de documentos interactivos
Comment[en]=Edit interactive Dinter documents
Exec=dinter %f
Icon=dinter
Terminal=false
Categories=Office;
MimeType={MIME};
"""
    mime = rf"""<?xml version="1.0" encoding="UTF-8"?>
<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
  <mime-type type="{MIME}">
    <comment>Documento Dinter</comment><glob pattern="*.dint"/><glob pattern="*.dinter"/>
    <magic priority="80"><match type="string" value="DINT\r\n\x1A\n" offset="0"/></magic>
  </mime-type>
</mime-info>
"""
    files = [
        ("usr/bin/dinter", b'#!/bin/sh\nexec /usr/lib/dinter/Dinter "$@"\n', 0o755),
        ("usr/share/applications/app.dinter.reader.desktop", desktop.encode(), 0o644),
        ("usr/share/mime/packages/app.dinter.reader.xml", mime.encode(), 0o644),
        ("usr/share/icons/hicolor/256x256/apps/dinter.png", (ICONS / "Dinter.png").read_bytes(), 0o644),
    ]
    files.extend((f"usr/lib/dinter/{name}", data, mode) for name, data, mode in published_files(publish))
    write_deb(destination, [("debian-binary", b"2.0\n"),
                            ("control.tar.gz", tarball([("control", control.encode(), 0o644)])),
                            ("data.tar.gz", tarball(files))])


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("target", choices=["mac", "amd64", "arm64"])
    parser.add_argument("publish", type=Path)
    parser.add_argument("output", type=Path)
    options = parser.parse_args()
    if not (options.publish / "Dinter").is_file():
        parser.error("Falta el ejecutable publicado de Dinter.")
    options.output.parent.mkdir(parents=True, exist_ok=True)
    if options.target == "mac":
        package_mac(options.publish, options.output)
    else:
        package_deb(options.publish, options.output, options.target)
