"""Verify a packaged Quest build with the Android tools supplied by Unity."""

import argparse
import os
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET
import zipfile


ANDROID = "{http://schemas.android.com/apk/res/android}"


def sdk_tool(directory, relative_path):
    def version(path):
        if path.name == "latest":
            return (1,)
        return (0, *(int(part) for part in path.name.split(".") if part.isdigit()))

    for package in sorted(directory.iterdir(), key=version, reverse=True):
        path = package / relative_path
        if path.is_file():
            return path
    raise SystemExit(f"Android SDK tool missing: {relative_path} in {directory}")


def verify(apk, player):
    sdk = player / "SDK"
    env = dict(os.environ, JAVA_HOME=str(player / "OpenJDK"))
    script = ".bat" if os.name == "nt" else ""
    executable = ".exe" if os.name == "nt" else ""
    signer = sdk_tool(sdk / "build-tools", "apksigner" + script)
    aligner = sdk_tool(sdk / "build-tools", "zipalign" + executable)
    analyzer = sdk_tool(sdk / "cmdline-tools", "bin/apkanalyzer" + script)
    subprocess.run([signer, "verify", apk], env=env, check=True)
    subprocess.run([aligner, "-c", "-P", "16", "4", apk], env=env, check=True)
    manifest = ET.fromstring(subprocess.check_output([analyzer, "manifest", "print", apk], env=env))
    if manifest.get("package") != "com.portalshift.mr":
        raise SystemExit("Unexpected Android package")
    required = {element.get(ANDROID + "name") for element in manifest.findall("uses-feature")
                if element.get(ANDROID + "required", "true") == "true"}
    for feature in ("oculus.software.handtracking", "com.oculus.feature.PASSTHROUGH",
                    "android.hardware.vr.headtracking"):
        if feature not in required:
            raise SystemExit(f"Required feature missing: {feature}")
    permissions = {element.get(ANDROID + "name") for element in manifest.findall("uses-permission")}
    if "com.oculus.permission.HAND_TRACKING" not in permissions:
        raise SystemExit("Hand tracking permission missing")
    restricted = {"android.permission.INTERNET", "com.oculus.permission.USE_SCENE",
                  "com.oculus.permission.USE_ANCHOR_API"}
    if restricted & permissions:
        raise SystemExit(f"Unexpected permissions: {sorted(restricted & permissions)}")
    devices = manifest.find(f"./application/meta-data[@{ANDROID}name='com.oculus.supportedDevices']")
    targets = set(devices.get(ANDROID + "value", "").split("|")) if devices is not None else set()
    if targets not in ({"quest2", "quest3"}, {"quest2", "eureka"}):
        raise SystemExit(f"Unexpected Quest targets: {sorted(targets)}")
    with zipfile.ZipFile(apk) as archive:
        libraries = {path for path in archive.namelist() if path.startswith("lib/") and path.endswith(".so")}
        if {path.split("/")[1] for path in libraries} != {"arm64-v8a"}:
            raise SystemExit("Expected ARM64 native libraries")
        for library in ("libil2cpp.so", "libUnityOpenXR.so", "libUnityOpenXRHands.so", "libUnityARFoundationMeta.so"):
            if "lib/arm64-v8a/" + library not in libraries:
                raise SystemExit(f"Runtime library missing: {library}")
    print(f"PASS: {apk.name}, {apk.stat().st_size:,} bytes. Signature, alignment, targets, XR features and permissions verified.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("--android-player", required=True, type=Path, help="Unity PlaybackEngines/AndroidPlayer directory")
    args = parser.parse_args()
    verify(args.apk.resolve(), args.android_player.resolve())
