"""Release regressions. All network and write tests run against local fixtures."""

import hashlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from urllib.error import HTTPError

import release_links as links

spec = importlib.util.spec_from_file_location("assets", Path(__file__).with_name("release-assets.py"))
assets = importlib.util.module_from_spec(spec)
spec.loader.exec_module(assets)


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.base = links.RELEASES + "download/v3.1.1/"
        self.name = "Passenger-en.dint"
        self.data = b"example"
        self.digest = hashlib.sha256(self.data).hexdigest()
        self.inventory = json.dumps({
            "version": "3.1.1", "tag": "v3.1.1",
            "assets": [{"name": self.name, "downloadUrl": self.base + self.name,
                        "bytes": len(self.data), "sha256": self.digest}]
        }).encode()
        self.pin = hashlib.sha256(self.inventory).hexdigest()
        self.files = {"assets.json": self.inventory, self.name: self.data,
                      "SHA256SUMS.txt": f"{self.digest}  {self.name}\n{self.pin}  assets.json\n".encode()}
        self.enterContext(patch.object(links.time, "sleep"))
        self.enterContext(patch.object(links, "urlopen", self.open))

    def open(self, url, *, timeout):
        name = url.removeprefix(self.base)
        if name not in self.files:
            raise HTTPError(url, 404, "missing", None, None)
        response = io.BytesIO(self.files[name])
        response.status = 200
        response.geturl = lambda: url
        return response

    def test_only_exact_public_bytes_pass(self):
        links.verify_public("3.1.1", {self.name}, self.pin)
        self.files[self.name] = b"changed"
        with self.assertRaises(RuntimeError):
            links.verify_public("3.1.1", {self.name}, self.pin)
        del self.files[self.name]
        with self.assertRaises(RuntimeError):
            links.verify_public("3.1.1", {self.name}, self.pin)

    def test_wrong_inventory_missing_file_or_changed_checksums_stop_sync(self):
        with self.assertRaises(ValueError):
            links.verify_public("3.1.1", {self.name}, "0" * 64)
        with self.assertRaises(ValueError):
            links.verify_public("3.1.1", {"Encendidas-es.dint"}, self.pin)
        self.files["SHA256SUMS.txt"] = b""
        with self.assertRaises(ValueError):
            links.verify_public("3.1.1", {self.name}, self.pin)

    def test_draft_must_match_local_assets_and_tag(self):
        root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        folder = root / "release"
        folder.mkdir()
        upload = {"tagName": "v3.1.1", "isDraft": True, "isPrerelease": True, "assets": []}
        for name, data in self.files.items():
            (folder / name).write_bytes(data)
            upload["assets"].append({"name": name, "size": len(data),
                                     "digest": "sha256:" + hashlib.sha256(data).hexdigest()})
        result = root / "listing.json"
        result.write_text(json.dumps(upload))
        assets.verify_upload(folder, result)
        for override in ({"tagName": "v3.1.2"}, {"isDraft": False}, {"assets": upload["assets"][1:]}):
            result.write_text(json.dumps(upload | override))
            with self.assertRaises(SystemExit):
                assets.verify_upload(folder, result)
        result.write_text(json.dumps(upload))
        (folder / self.name).write_bytes(b"changed")
        with self.assertRaises(SystemExit):
            assets.verify_upload(folder, result)

    def test_reject_mixed_versions_and_broken_markdown(self):
        guide = self.base + "Dinter-SDK-0.4.1.zip"
        for extra in ("[Download][missing]", self.base.replace("3.1.1", "3.1.2") + self.name,
                      self.base + "../file", "Dinter 3.1.2 Preview"):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                links.advertised({"README.md": guide + "\n" + extra})

    def test_future_build_keeps_live_guides_until_public_verification(self):
        root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        for path in assets.download_guides():
            target = root / path.relative_to(assets.ROOT)
            target.parent.mkdir(exist_ok=True)
            target.write_text(path.read_text(encoding="utf-8"), encoding="utf-8")
        (root / "Sdk/js").mkdir()
        (root / "Sdk/js/package.json").write_text('{"version":"88.0.0"}')
        (root / "Examples/catalog.json").write_bytes((assets.ROOT / "Examples/catalog.json").read_bytes())
        (root / "Examples/SHA256SUMS.txt").write_bytes(b"")
        (root / "Directory.Build.props").write_text(
            "<Project><PropertyGroup><DinterVersion>99.0.0</DinterVersion>"
            "<DinterBuildNumber>55</DinterBuildNumber></PropertyGroup></Project>")
        self.enterContext(patch.object(assets, "ROOT", root))

        def run(mode):
            with patch.object(sys, "argv", ["release-assets.py", mode]):
                assets.main()

        def guides():
            return {p: p.read_text(encoding="utf-8") for p in assets.download_guides()}

        original = guides()
        run("--check-links")
        with self.assertRaises(RuntimeError):
            run("--sync-links")
        self.assertEqual(original, guides())
        with patch.object(assets.subprocess, "check_output", return_value=(root / "Directory.Build.props").read_bytes()):
            with self.assertRaisesRegex(ValueError, "versionCode"):
                run("--check-upgrade")
        with patch.object(assets, "verify_public") as verify:
            run("--sync-links")
            verify.assert_called_once()
        self.assertEqual(links.advertised(guides())[0], "99.0.0")
        for text in guides().values():
            self.assertIn("/download/v99.0.0/", text)
        self.assertIn("Dinter-SDK-88.0.0.zip", guides()[root / "README.md"])
