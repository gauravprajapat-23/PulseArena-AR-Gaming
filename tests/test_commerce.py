"""AR-P09-06 checks for the default Unity source checkout, before import."""
import json
from pathlib import Path
import re
import unittest


UNITY = Path(__file__).resolve().parents[1] / "unity"
ASSETS = UNITY / "Assets"


class DefaultCommerceTests(unittest.TestCase):
    def test_commerce_sdks_absent_from_project_dependencies(self):
        packages = {"com.unity.purchasing", "com.google.ads.mobile", "com.unity.ads"}
        for manifest in ("manifest.json", "packages-lock.json"):
            path = UNITY / "Packages" / manifest
            if manifest == "packages-lock.json" and not path.exists():
                continue
            deps = json.loads(path.read_text(encoding="utf-8"))["dependencies"]
            self.assertFalse(packages.intersection(deps), manifest)
        for assembly in ASSETS.rglob("*.asmdef"):
            refs = json.loads(assembly.read_text(encoding="utf-8")).get("references", [])
            self.assertFalse(any(r.startswith(("GoogleMobileAds", "Unity.Purchasing", "Unity.Advertisements"))
                                 for r in refs), assembly)

    def test_default_player_has_no_adapter_or_sdk_initialization(self):
        commerce = re.compile(
            r"\b(?:GoogleMobileAds|UnityIAPServices|PlayTestBillingProvider|GoogleTestAdProvider)\b"
            r"|\bUnityEngine\.(?:Purchasing|Advertisements)\b|ca-app-pub-"
        )
        for path in ASSETS.rglob("*.cs"):
            self.assertNotRegex(path.read_text(encoding="utf-8"), commerce, path)
        opt_in = re.compile(r"\bPULSE_ARENA_(?:TEST_ADS|TEST_BILLING|HOST)\b")
        settings = UNITY / "ProjectSettings" / "ProjectSettings.asset"
        for path in [settings, *ASSETS.rglob("*.rsp"), *(ASSETS / "Editor").rglob("*.cs")]:
            self.assertNotRegex(path.read_text(encoding="utf-8"), opt_in, path)

    def test_optional_android_providers_require_explicit_test_symbols(self):
        providers = {
            "ads/GoogleTestAdProvider.cs": "PULSE_ARENA_TEST_ADS",
            "billing/PlayTestBillingProvider.cs": "PULSE_ARENA_TEST_BILLING",
        }
        for adapter, symbol in providers.items():
            source = (UNITY.parent / "integrations" / adapter).read_text(encoding="utf-8")
            guard = source.lstrip().splitlines()[0]
            self.assertTrue(guard.startswith("#if "), adapter)
            terms = {term.strip() for term in guard[4:].split("&&")}
            self.assertTrue({"UNITY_ANDROID", "DEVELOPMENT_BUILD", symbol} <= terms, adapter)
