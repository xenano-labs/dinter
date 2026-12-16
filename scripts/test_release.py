"""Release regressions. All network and write tests run against local fixtures."""

import hashlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
import zipfile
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

    def test_upgrade_requires_both_counters_to_advance(self):
        links.check_upgrade("3.9.9", "3.10.0", 21, 22)
        for version, build in (("3.9.9", 22), ("3.9.8", 23), ("4.0.0", 21), ("3.10.0", 20)):
            with self.subTest(version=version, build=build), self.assertRaises(ValueError):
                links.check_upgrade("3.9.9", version, 21, build)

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

    def test_wrong_permanent_checksums_stop_promotion_even_with_valid_draft_hashes(self):
        listing = json.loads(self.inventory)
        sums = ("0" * 64 + "  " + self.name + "\n").encode()
        digest = hashlib.sha256(sums).hexdigest()
        listing["assets"].append({"name": links.SUMS, "bytes": len(sums), "sha256": digest,
                                  "downloadUrl": self.base + links.SUMS})
        self.files[links.SUMS] = sums
        self.files["assets.json"] = json.dumps(listing).encode()
        pin = hashlib.sha256(self.files["assets.json"]).hexdigest()
        self.files["SHA256SUMS.txt"] = (
            f"{self.digest}  {self.name}\n{digest}  {links.SUMS}\n{pin}  assets.json\n").encode()
        with self.assertRaisesRegex(ValueError, "Permanent checksums"):
            links.verify_public("3.1.1", {self.name, links.SUMS}, pin)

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

    def test_reject_pinned_versions_and_broken_markdown(self):
        guide = links.DIRECT + "Dinter-SDK.zip"
        for extra in ("[Download][missing]", self.base + self.name, links.DIRECT + "../file",
                      links.RELEASES + "tag/v3.1.1", "SDK 0.4.2"):
            with self.subTest(extra=extra), self.assertRaises(ValueError):
                links.advertised({"README.md": guide + "\n" + extra})

    def test_permanent_urls_require_consistent_files_and_inventory(self):
        self.base = links.DIRECT
        self.files[links.SUMS] = f"{self.digest}  {self.name}\n".encode()
        record = json.loads(self.inventory)
        sums = self.files[links.SUMS]
        record["assets"].append({"name": links.SUMS, "bytes": len(sums),
                                 "downloadUrl": links.RELEASES + "download/v3.1.1/" + links.SUMS,
                                 "sha256": hashlib.sha256(sums).hexdigest()})
        self.files["assets.json"] = json.dumps(record).encode()
        pin = hashlib.sha256(self.files["assets.json"]).hexdigest()
        names = {self.name, links.SUMS}
        links.verify_latest(names, "3.1.1", pin)
        for version, digest in (("3.1.0", pin), ("3.1.1", "0" * 64)):
            with self.assertRaises(ValueError):
                links.verify_latest(names, version, digest)
        with self.assertRaises(ValueError):
            links.verify_latest(names | {"missing.zip"})
        self.files[self.name] = b"wrong bytes"
        with self.assertRaises(RuntimeError):
            links.verify_latest(names)
        del self.files[self.name]
        with self.assertRaises(RuntimeError):
            links.verify_latest(names)
        self.files[links.SUMS] = b""
        with self.assertRaises(ValueError):
            links.verify_latest(names)

    def test_future_build_requires_no_guide_edits(self):
        root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        original = {p: p.read_bytes() for p in assets.download_guides()}
        sdk = "88.0.0"
        version = "99.0.0"
        for path, data in original.items():
            target = root / path.relative_to(assets.ROOT)
            target.parent.mkdir(exist_ok=True)
            target.write_bytes(data)
        (root / "Sdk/js").mkdir()
        (root / "Sdk/js/package.json").write_text(json.dumps({"version": sdk}))
        (root / "Examples/catalog.json").write_bytes((assets.ROOT / "Examples/catalog.json").read_bytes())
        (root / "Examples/SHA256SUMS.txt").write_bytes(b"")
        (root / "Directory.Build.props").write_text(
            "<Project><PropertyGroup><DinterVersion>99.0.0</DinterVersion>"
            "<DinterBuildNumber>55</DinterBuildNumber></PropertyGroup></Project>")
        self.enterContext(patch.object(assets, "ROOT", root))

        def run(*args):
            with patch.object(sys, "argv", ["release-assets.py", *args]):
                assets.main()

        run("--check-links")
        with patch.object(assets, "verify_public") as verify:
            run("--verify-public", "--inventory-sha256", self.pin)
            self.assertEqual(verify.call_args.args[0], version)
            self.assertIn("Dinter-Windows-x64-Setup.exe", verify.call_args.args[1])
            self.assertIn("Dinter-Windows-x64-Setup-99.0.0.exe", verify.call_args.args[1])
        self.assertEqual([p.read_bytes() for p in assets.download_guides()], list(original.values()))
        for lang in ("README.md", "README.es.md"):
            path = root / lang
            guide = path.read_text(encoding="utf-8")
            path.write_text(guide.replace("Dinter-Android.apk", "Dinter-missing.apk"), encoding="utf-8")
            with self.assertRaises(ValueError):
                run("--check-links")
            path.write_text(guide, encoding="utf-8")
            packaged = links.render((root / "Sdk" / lang).read_text(encoding="utf-8"), version, sdk)
            self.assertNotIn(links.DIRECT, packaged)
            self.assertIn("/download/v99.0.0/Dinter-SDK-88.0.0.zip", packaged)
            self.assertIn("dinter_sdk-88.0.0-py3-none-any.whl", packaged)

    def test_stable_names_keep_the_original_bytes_and_installable_package_names(self):
        folder = Path(self.enterContext(tempfile.TemporaryDirectory()))
        names = links.aliases("3.10.0", "0.5.0")
        for original in names.values():
            (folder / original).write_bytes(original.encode())
        assets.add_downloads(folder, "3.10.0", "0.5.0")
        checks = (folder / links.SUMS).read_text().splitlines()
        for alias, original in names.items():
            file = folder / alias
            self.assertIn(f"{assets.checksum(file)}  {alias}", checks)
            if original.endswith((".whl", ".nupkg")):
                with zipfile.ZipFile(file) as package:
                    self.assertEqual(package.namelist(), [original])
                    self.assertEqual(package.read(original), original.encode())
            else:
                self.assertEqual(file.read_bytes(), original.encode())
