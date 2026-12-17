"""Exercise release numbering without pushing a tag or writing to the source tree."""

import hashlib
import json
import shutil
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import release_version as versions


class ReleaseVersionTests(unittest.TestCase):
    def test_two_releases_without_editing_main(self):
        base = ("3.1.4", 25, "0.4.3")
        first = versions.plan(base, base)
        self.assertEqual(first, {"tag": "v3.1.5", "previous": "v3.1.4", "version": "3.1.5",
                                 "sdkVersion": "0.4.4", "build": 26})
        second = versions.plan(("3.1.5", 26, "0.4.4"), base)
        self.assertEqual((second["tag"], second["build"], second["sdkVersion"]), ("v3.1.6", 27, "0.4.5"))

    def test_explicit_floors_and_manual_tags(self):
        old = ("3.9.9", 99, "0.4.10")
        floor = ("3.10.0", 120, "1.0.0")
        result = versions.plan(old, floor)
        self.assertEqual((result["version"], result["build"], result["sdkVersion"]), floor)
        self.assertEqual(versions.plan(old, old)["sdkVersion"], "0.4.11")
        self.assertEqual(versions.plan(old, floor, "v4.0.0-beta.1")["version"], "4.0.0")
        for tag in ("v3.9.9", "v3.9.10", "v4.0.0-rc", "main", "v4.0.0\n"):
            with self.subTest(tag=tag), self.assertRaises(ValueError):
                versions.plan(old, floor, tag)

    def test_read_only_pinned_inventory_with_matching_sdk(self):
        name = "Dinter-SDK-0.4.4.zip"
        listing = {"tag": "v3.1.5", "version": "3.1.5", "build": 26, "sdkVersion": "0.4.4",
                   "assets": [{"name": name, "bytes": 1, "sha256": "0" * 64,
                               "downloadUrl": versions.RELEASES + "download/v3.1.5/" + name}]}
        release = {"tag_name": "v3.1.5", "assets": [{"name": "assets.json"}]}
        with patch.object(versions, "download") as fetch:
            def pin():
                fetch.return_value = json.dumps(listing).encode()
                release["assets"][0]["digest"] = "sha256:" + hashlib.sha256(fetch.return_value).hexdigest()

            pin()
            self.assertEqual(versions.published(release), ("3.1.5", 26, "0.4.4"))
            fetch.return_value += b" "
            with self.assertRaises(ValueError):
                versions.published(release)
            listing["sdkVersion"] = "0.4.5"
            pin()
            with self.assertRaises(ValueError):
                versions.published(release)

    def test_actual_build_inputs_move_together_and_reapply_safely(self):
        root = Path(self.enterContext(tempfile.TemporaryDirectory()))
        paths = ["Directory.Build.props", "Sdk/dotnet/Dinter.Sdk.csproj", "Sdk/js/package.json",
                 "Sdk/python/pyproject.toml", "Tests/SdkConsumer/SdkConsumer.csproj"]
        for name in paths:
            (root / name).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(versions.ROOT / name, root / name)
        base = versions.baseline(root)
        result = versions.plan(base, base)
        for _ in range(2):
            versions.apply(result, root)
            self.assertEqual(versions.baseline(root), (result["version"], result["build"], result["sdkVersion"]))
            for name in paths[1:]:
                self.assertIn(result["sdkVersion"], (root / name).read_text(encoding="utf-8"))
        (root / paths[-1]).write_text("mismatched SDK")
        with self.assertRaises(ValueError):
            versions.apply(versions.plan(versions.baseline(root), base), root)
        self.assertEqual(versions.baseline(root)[1], result["build"])
