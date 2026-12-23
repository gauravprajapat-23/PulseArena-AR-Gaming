"""Verify the held AR-P10 Unity source snapshot offline. Never builds or signs a player."""
import argparse
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path, PurePosixPath
import re
import subprocess
from zipfile import ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
RELEASE = ROOT / "docs/release"
SETTINGS = "unity/ProjectSettings/ProjectSettings.asset"
EXTENSIONS = {".cs", ".meta", ".shader", ".asset", ".txt", ".asmdef", ".json", ".md", ".svg"}
ALLOY = "unity/Assets/PulseArena/Runtime/Resources/Alloy/"
ART_FILES = {ALLOY + name + ".obj" for name in (
    "Mite", "MiteWings", "Orbiter", "OrbiterRotor", "Sentinel", "SentinelJaws",
    "Guardian", "GuardianCrown", "Prism", "Reactor", "ReactorDock"
)} | {ALLOY + "AlloyAtlas.png"}
LIMITS = {"title": 30, "short": 80, "full": 4000}


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def indexed_sources():
    # Staged edits are allowed. Never silently drop working copy changes.
    if (git("diff", "--name-only", "--", "unity")
            or git("ls-files", "--others", "--exclude-standard", "--", "unity")):
        raise ValueError("Review unstaged or untracked Unity files first")
    files = {}
    for record in git("ls-files", "--stage", "-z", "--", "unity").split(b"\0"):
        if not record:
            continue
        meta, name = record.decode().split("\t", 1)
        mode, oid, stage = meta.split()
        if mode != "100644" or stage != "0":
            raise ValueError("Unexpected mode or unresolved entry " + name)
        files[name] = git("cat-file", "blob", oid)
    return files


def archive(files):
    # Canonical order, modes and timestamps. Use stored bytes across zlib versions.
    buffer = BytesIO()
    with ZipFile(buffer, "w") as output:
        for name, content in sorted(files.items()):
            path = PurePosixPath(name)
            if (not path.is_relative_to("unity") or ".." in path.parts or "\\" in name
                    or str(path) != name or (path.suffix not in EXTENSIONS
                    and name not in ART_FILES
                    and name not in {"unity/Assets/PulseArena/Runtime/Lan/link.xml",
                                     "unity/ProjectSettings/PackageManager.policy"})):
                raise ValueError("Unexpected source path " + name)
            entry = ZipInfo(name)
            entry.create_system = 3
            entry.external_attr = 0o100644 << 16
            output.writestr(entry, content)
    return buffer.getvalue()


def verify(record, files, listing):
    if (record["scope"] != "source-only" or record["g5"] != "HOLD"
            or record["authorizedActions"] != []):
        raise ValueError("Only an unapproved source review is supported")
    settings = files[SETTINGS].decode()
    for key in ("productName", "bundleVersion", "AndroidBundleVersionCode",
                "AndroidMinSdkVersion", "AndroidTargetSdkVersion"):
        if not re.search(r"^  " + key + ": " + re.escape(str(record[key])) + "$", settings, re.M):
            raise ValueError("Unity mismatch for " + key)
    if not re.search(r"^  applicationIdentifier:\n    Android: " + re.escape(record["package"]) + "$", settings, re.M):
        raise ValueError("Android application identifier mismatch")
    if not re.fullmatch(re.escape(record["bundleVersion"]) + r"-rc\.[1-9][0-9]*", record["candidate"]):
        raise ValueError("Invalid candidate label")
    for field, limit in LIMITS.items():
        value = listing[field]
        if not value.strip() or len(value) > limit or (field != "full" and "\n" in value):
            raise ValueError("Invalid listing field " + field)
    if listing["title"] != record["productName"]:
        raise ValueError("Listing title differs from the game name")
    data = archive(files)
    if sha256(data).hexdigest() != record["sourceZipSha256"]:
        raise ValueError("Unity source differs from the reviewed candidate")
    return data


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bundle", action="store_true", help="write the verified source ZIP locally")
    args = parser.parse_args()
    record = json.loads((RELEASE / "candidate.json").read_text(encoding="utf-8"))
    listing = {field: (RELEASE / "listing/en-IN" / (field + ".txt")).read_text(
        encoding="utf-8").removesuffix("\n") for field in LIMITS}
    files = indexed_sources()
    data = verify(record, files, listing)
    if args.bundle:
        output = ROOT / "local-evidence" / f"PulseArena-{record['candidate']}-source.zip"
        output.parent.mkdir(exist_ok=True)
        if not output.exists():
            with output.open("xb") as stream:
                stream.write(data)
        elif output.read_bytes() != data:
            raise ValueError("Refusing to replace a different source archive")
        print(output.relative_to(ROOT))
    print(record["candidate"], len(files), "files, SHA-256", sha256(data).hexdigest())
    print("PASS · Source and listing checks only. G5 HOLD · No distribution authorized.")


if __name__ == "__main__":
    main()
