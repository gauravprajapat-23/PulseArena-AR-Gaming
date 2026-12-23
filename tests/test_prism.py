import tempfile
import unittest
from pathlib import Path
from shutil import copytree

from tools.verify_baseline import ROOT, check_prism, read


class PrismPackagingTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.assets = Path(temp.name)
        self.resources = self.assets / 'PulseArena/Runtime/Resources'
        copytree(ROOT / 'unity/Assets/PulseArena/Runtime/Resources', self.resources)
        self.settings = read('unity/ProjectSettings/GraphicsSettings.asset')

    def test_project_resources(self):
        check_prism(self.assets, self.settings)

    def test_missing_mobile_fallback(self):
        (self.resources / 'PulsePrismMobile.shader').unlink()
        with self.assertRaisesRegex(SystemExit, 'PulsePrismMobile'):
            check_prism(self.assets, self.settings)

    def test_ambiguous_resource(self):
        copytree(self.resources, self.assets / 'Other/Resources')
        with self.assertRaisesRegex(SystemExit, 'ambiguous'):
            check_prism(self.assets, self.settings)

    def test_guid_outside_always_included_is_insufficient(self):
        for key in ('PulsePrism', 'PulsePrismMobile'):
            meta = (self.resources / (key + '.shader.meta')).read_text()
            guid = next(line.split()[1] for line in meta.splitlines() if line.startswith('guid:'))
            settings = self.settings.replace(guid, '0' * 32) + '\n  other: ' + guid
            with self.subTest(key=key), self.assertRaisesRegex(SystemExit, key):
                check_prism(self.assets, settings)
