"""Offline fixture tests; the fake DLL is only a test stub, never a release."""
import json
import os
import shutil
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path
from prepare_release import PROJECT, ROOT, prepare, validate_archive, read_manifest

class CandidateTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.path = Path(self.tmp.name)
        self.manifest = read_manifest(PROJECT / "AetherWardrobe.json")

    def tearDown(self):
        self.tmp.cleanup()

    def archive(self, manifest=None, entries=None):
        p = self.path / "fixture.zip"
        with zipfile.ZipFile(p, "w") as z:
            z.writestr("AetherWardrobe.json", json.dumps(manifest or self.manifest))
            for name, value in (entries or {"AetherWardrobe.dll": b"MZ fixture only"}).items():
                z.writestr(name, value)
        return p

    def test_candidate_is_versioned_and_index_unchanged(self):
        initial_index = (ROOT / "pluginmaster.json").read_bytes()
        out = self.path / "artifact"
        prepare("BannonCore/Aether-Brew-Boutique", "a"*40, self.archive(), out)
        entry = json.loads((out / "pluginmaster.candidate.json").read_text())[0]
        self.assertEqual(entry["InternalName"], "AetherWardrobe")
        self.assertEqual(entry["IconUrl"], self.manifest["IconUrl"])
        with zipfile.ZipFile(out / "latest.zip") as z:
            packaged = json.loads(z.read("AetherWardrobe.json"))
            self.assertEqual(packaged["IconUrl"], entry["IconUrl"])
        self.assertTrue(entry["DownloadLinkInstall"].endswith(f"/v{self.manifest['AssemblyVersion']}/latest.zip"))
        self.assertEqual(entry["DownloadLinkInstall"], entry["DownloadLinkUpdate"])
        self.assertEqual((ROOT / "pluginmaster.json").read_bytes(), initial_index)
        self.assertTrue((out / "candidate.json").is_file())
        with zipfile.ZipFile(out / "Aether-Brew-Boutique-Companion.zip") as z:
            self.assertIn("Companion/manifest.json", z.namelist())

    def test_missing_icon_url_rejected(self):
        manifest = dict(self.manifest)
        del manifest["IconUrl"]
        with self.assertRaises(ValueError):
            validate_archive(self.archive(manifest), self.manifest)

    def test_wrong_icon_url_rejected(self):
        with self.assertRaises(ValueError):
            validate_archive(self.archive(dict(self.manifest, IconUrl="https://example.invalid/icon.png")), self.manifest)

    def test_wrong_version_rejected(self):
        with self.assertRaises(ValueError):
            validate_archive(self.archive(dict(self.manifest, AssemblyVersion="999.999.999.999")), self.manifest)

    def test_missing_root_dll_rejected(self):
        with self.assertRaises(ValueError):
            validate_archive(self.archive(entries={"folder/AetherWardrobe.dll": b"MZ"}), self.manifest)

    def test_path_traversal_rejected(self):
        with self.assertRaises(ValueError):
            validate_archive(self.archive(entries={"AetherWardrobe.dll": b"MZ", "../x": b"x"}), self.manifest)

    def test_framework_dll_rejected(self):
        with self.assertRaises(ValueError):
            validate_archive(self.archive(entries={"AetherWardrobe.dll": b"MZ", "Dalamud.dll": b"MZ"}), self.manifest)

class StorageTest(unittest.TestCase):
    def test_csharp_storage(self):
        if not shutil.which("dotnet"):
            if os.environ.get("GITHUB_ACTIONS") == "true":
                self.fail("CI must run the .NET storage checks")
            self.skipTest(".NET SDK is not installed locally")
        subprocess.run(["dotnet", "run", "--project", str(ROOT / "scripts/StorageChecks/StorageChecks.csproj"), "-c", "Release"], check=True)


if __name__ == "__main__":
    unittest.main()
