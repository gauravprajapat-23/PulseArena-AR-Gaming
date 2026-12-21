"""AR-P09-04 source guardrails and synthetic merged manifest cases."""
from pathlib import Path
import re
import unittest

from tools.audit_manifest import audit, REQUIRED


ASSETS = Path(__file__).resolve().parents[1] / "unity" / "Assets"
RUNTIME = ASSETS / "PulseArena" / "Runtime"
SAMPLE = """<manifest xmlns:android="http://schemas.android.com/apk/res/android"
    package="com.gamingworld.pulsearena">
  <uses-permission android:name="android.permission.CAMERA"/>
  <uses-permission android:name="android.permission.INTERNET"/>
  <uses-feature android:name="android.hardware.camera.ar" android:required="true"/>
  <application android:allowBackup="false">
    <meta-data android:name="com.google.ar.core" android:value="required"/>
    <meta-data android:name="unityplayer.SkipPermissionsDialog" android:value="true"/>
  </application>
</manifest>"""


class PrivacyTest(unittest.TestCase):
    def test_default_merged_fixture(self):
        self.assertEqual(audit(SAMPLE), (sorted(REQUIRED), []))

    def test_additional_permissions_require_review(self):
        for tag in ["uses-permission", "uses-permission-sdk-23"]:
            for name in ["android.permission.RECORD_AUDIO", "com.google.android.gms.permission.AD_ID",
                         "android.permission.ACCESS_FINE_LOCATION", "com.android.vending.BILLING"]:
                xml = SAMPLE.replace("</manifest>", f'<{tag} android:name="{name}"/></manifest>')
                self.assertIn("Unreviewed permission " + name, audit(xml)[1])

    def test_missing_capped_or_uncertain_settings_require_review(self):
        for original, changed in [
            ("android.permission.CAMERA", "android.permission.VIBRATE"),
            ("android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE"),
            ('android.permission.CAMERA"', 'android.permission.CAMERA" android:maxSdkVersion="28"'),
            ('android:allowBackup="false"', ""),
            ("unityplayer.SkipPermissionsDialog", "unknown"),
            ("android.hardware.camera.ar", "other"),
            ('android:value="required"', 'android:value="optional"'),
        ]:
            with self.subTest(field=original):
                self.assertTrue(audit(SAMPLE.replace(original, changed))[1])

    def test_rejects_unidentified_inputs(self):
        for xml in ["<manifest/>", SAMPLE.replace("pulsearena", "another"),
                    SAMPLE.replace('android:name="android.permission.CAMERA"', "")]:
            with self.assertRaises(ValueError):
                audit(xml)

    def test_runtime_camera_and_data_boundaries(self):
        runtime = {f.name: f.read_text(encoding="utf-8") for f in RUNTIME.rglob("*.cs")}
        self.assertIn("PlayerSettings.Android.forceInternetPermission = true",
                      (ASSETS / "Editor" / "AndroidSetup.cs").read_text(encoding="utf-8"))
        requests = []
        sockets = []
        for name, source in runtime.items():
            requests.extend(re.findall(r"Permission\.RequestUserPermission\(\s*([^,)]*)", source))
            if "System.Net.Sockets" in source:
                sockets.append(name)
            self.assertIsNone(re.search(
                r"\b(TryAcquireLatestCpuImage|WebCamTexture|CaptureScreenshot|ReadPixels|"
                r"EncodeToPNG|EncodeToJPG|UnityWebRequest|HttpClient|WebClient|HttpWebRequest)\b",
                source), name)
        self.assertEqual(set(requests), {"Permission.Camera"})
        self.assertEqual(sorted(sockets), ["LanController.cs", "LanDiscovery.cs", "LanTransport.cs"])
