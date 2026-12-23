"""Use a tiny synthetic candidate so later game edits do not silently refresh the baseline."""
from hashlib import sha256
from io import BytesIO
import json
import unittest
from zipfile import ZipFile

from tools.release_review import RELEASE, SETTINGS, archive, verify


class SourceReviewTests(unittest.TestCase):
    def setUp(self):
        self.files = {
            SETTINGS: b"""PlayerSettings:
  productName: Pulse Arena AR
  bundleVersion: 0.1.0
  applicationIdentifier:
    Android: com.gamingworld.pulsearena
  AndroidBundleVersionCode: 1
  AndroidMinSdkVersion: 26
  AndroidTargetSdkVersion: 36
""",
            "unity/Assets/Game.cs": b"// sample\n"
        }
        self.record = json.loads((RELEASE / "candidate.json").read_text(encoding="utf-8"))
        self.record["sourceZipSha256"] = sha256(archive(self.files)).hexdigest()
        self.listing = dict(title="Pulse Arena AR", short="Play solo", full="Play as a guest")

    def test_reproduces_original_files_in_any_order(self):
        data = verify(self.record, dict(reversed(self.files.items())), self.listing)
        with ZipFile(BytesIO(data)) as bundle:
            self.assertEqual(sorted(self.files), bundle.namelist())
            for name, value in self.files.items():
                self.assertEqual(value, bundle.read(name))

    def test_package_policy_is_included_only_at_its_unity_path(self):
        path = "unity/ProjectSettings/PackageManager.policy"
        with ZipFile(BytesIO(archive({path: b"policy"}))) as bundle:
            self.assertEqual(bundle.read(path), b"policy")
        for unexpected in ["unity/Packages/manifest.json.backup", "unity/Assets/PackageManager.policy",
                           "unity/ProjectSettings/Other.policy"]:
            with self.subTest(path=unexpected), self.assertRaises(ValueError):
                archive({unexpected: b"unexpected"})

    def test_changed_source_rejected(self):
        self.files["unity/Assets/Game.cs"] += b"// changed"
        with self.assertRaisesRegex(ValueError, "differs"):
            verify(self.record, self.files, self.listing)

    def test_non_source_and_unsafe_paths_rejected(self):
        for path in ["unity/upload.jks", "unity/../file.cs", "/unity/file.cs",
                     "unity/game.aab", "other/file.cs", "unity/a\\b.cs"]:
            with self.subTest(path=path), self.assertRaises(ValueError):
                archive({path: b""})

    def test_candidate_identity_and_targets(self):
        for field in ("package", "candidate", "bundleVersion", "AndroidBundleVersionCode",
                      "AndroidMinSdkVersion", "AndroidTargetSdkVersion", "productName"):
            with self.subTest(field=field), self.assertRaises(ValueError):
                verify(dict(self.record, **{field: "wrong"}), self.files, self.listing)

    def test_cannot_grant_signoff(self):
        for change in (dict(scope="signed"), dict(g5="ACCEPTED"), dict(authorizedActions=["ci"])):
            with self.subTest(change=change), self.assertRaises(ValueError):
                verify(self.record | change, self.files, self.listing)

    def test_listing_missing_mismatched_or_too_long(self):
        for change in (dict(short=" "), dict(title="Other"), dict(short="x" * 81),
                       dict(full="x" * 4001), dict(short="line\nbreak")):
            with self.subTest(field=list(change)), self.assertRaises(ValueError):
                verify(self.record, self.files, self.listing | change)
