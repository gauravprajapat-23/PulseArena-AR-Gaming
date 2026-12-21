"""Read a decoded, merged XML manifest for the default Pulse Arena Android app."""
import argparse
from pathlib import Path
import xml.etree.ElementTree as ET


ANDROID = "{http://schemas.android.com/apk/res/android}"
REQUIRED = {"android.permission.CAMERA", "android.permission.INTERNET"}
OPTIONAL = {"android.permission.VIBRATE", "android.permission.ACCESS_NETWORK_STATE"}


def audit(xml):
    root = ET.fromstring(xml)
    if root.tag != "manifest" or root.get("package") != "com.gamingworld.pulsearena":
        raise ValueError("Expected the default Pulse Arena app manifest")
    if len(root.findall("application")) != 1:
        raise ValueError("Expected one application element")
    app = root.find("application")
    permissions = set()
    issues = []
    for item in root:
        if not item.tag.startswith("uses-permission"):
            continue
        name = item.get(ANDROID + "name")
        if not name:
            raise ValueError("Missing permission name")
        permissions.add(name)
        if item.tag not in ("uses-permission", "uses-permission-sdk-23"):
            issues.append("Review permission tag " + item.tag)
        if name in REQUIRED and item.get(ANDROID + "maxSdkVersion") is not None:
            issues.append("Required permission has a version cap " + name)
    for name in sorted(REQUIRED - permissions):
        issues.append("Missing permission " + name)
    for name in sorted(permissions - REQUIRED - OPTIONAL):
        issues.append("Unreviewed permission " + name)
    if app.get(ANDROID + "allowBackup") != "false":
        issues.append("Review backup and device transfer policy")
    for name, value in (("com.google.ar.core", "required"), ("unityplayer.SkipPermissionsDialog", "true")):
        found = [el.get(ANDROID + "value") for el in app.findall("meta-data")
                 if el.get(ANDROID + "name") == name]
        if found != [value]:
            issues.append("Check metadata " + name)
    if not any(el.get(ANDROID + "name") == "android.hardware.camera.ar" and
               el.get(ANDROID + "required") == "true" for el in root.findall("uses-feature")):
        issues.append("Missing required AR camera feature")
    return sorted(permissions), issues


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    args = parser.parse_args()
    try:
        permissions, issues = audit(args.manifest.read_bytes())
    except (ET.ParseError, ValueError, OSError) as exc:
        parser.error(str(exc))
    print("Requested permissions", *permissions, sep="\n")
    for issue in issues:
        print("REVIEW", issue)
    if not issues:
        print("PASS · XML policy only. Device permission and traffic checks still required.")
    return int(bool(issues))


if __name__ == "__main__":
    raise SystemExit(main())
