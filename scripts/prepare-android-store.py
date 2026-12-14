# SPDX-License-Identifier: MPL-2.0
"""Build a Google Play upload bundle. Never distribute a debug-signed output."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import ssl
import subprocess
import tempfile
from xml.etree import ElementTree
import zipfile

ROOT = Path(__file__).resolve().parents[1]
ANDROID = ROOT / "Android"
APP = "app.dinter.reader"


def verify_bundle(bundle):
    with zipfile.ZipFile(bundle) as archive:
        files = set(archive.namelist())
        if archive.testzip() or not {"BundleConfig.pb", "base/manifest/AndroidManifest.xml"} <= files:
            raise ValueError("Invalid Android bundle")
        if any(f.startswith("META-INF/") and f.upper().endswith((".RSA", ".DSA", ".EC", ".SF")) for f in files):
            raise ValueError("Expected the unsigned AAB as input")
        for abi in ("arm64-v8a", "x86_64"):
            if not any(f.startswith(f"base/lib/{abi}/") and f.endswith(".so") for f in files):
                raise ValueError(f"Missing native code for {abi}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check-only", action="store_true", help="Inspect existing build output without signing")
    parser.add_argument("--sign", action="store_true", help="Sign with a separately provisioned upload key")
    args = parser.parse_args()
    if args.check_only and args.sign:
        parser.error("A signed distribution requires a fresh build")
    props = ElementTree.parse(ROOT / "Directory.Build.props")
    version = props.findtext("./PropertyGroup/DinterVersion")
    code = props.findtext("./PropertyGroup/DinterBuildNumber")
    tfm = ElementTree.parse(ANDROID / "Dinter.Android.csproj").findtext("./PropertyGroup/TargetFramework")
    if args.sign:
        keys = ["KEYSTORE", "ALIAS", "STORE_PASS", "KEY_PASS", "CERT_SHA256"]
        config = {k: os.environ["DINTER_PLAY_" + k] for k in keys}
        pin = config["CERT_SHA256"].replace(":", "").lower()
        if not re.fullmatch("[a-f0-9]{64}", pin) or not Path(config["KEYSTORE"]).is_file():
            raise ValueError("Provide the upload keystore and its SHA-256 certificate fingerprint")
    if not args.check_only:
        subprocess.run(["dotnet", "build", "-c", "Release", "-p:DinterAndroidStore=true",
                        "-t:PackageForAndroid"], cwd=ANDROID, check=True)
    manifest = ElementTree.parse(ANDROID / "obj" / "Release" / tfm / "android/AndroidManifest.xml").getroot()
    ns = "{http://schemas.android.com/apk/res/android}"
    if (manifest.get("package"), manifest.get(ns + "versionName"), manifest.get(ns + "versionCode")) != (APP, version, code):
        raise ValueError("Store identity or version mismatch")
    bundle = ANDROID / "bin" / "Release" / tfm / (APP + ".aab")
    verify_bundle(bundle)
    if not args.sign:
        print(f"Verified unsigned bundle {bundle}")
        return
    output = ROOT / "artifacts" / "play"
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output) as stage:
        signed = Path(stage) / f"Dinter-{version}-{code}.aab"
        subprocess.run(["jarsigner", "-keystore", config["KEYSTORE"], "-storepass:env", "DINTER_PLAY_STORE_PASS",
                        "-keypass:env", "DINTER_PLAY_KEY_PASS", "-signedjar", signed, bundle, config["ALIAS"]], check=True)
        subprocess.run(["jarsigner", "-verify", signed], check=True)
        pem = subprocess.check_output(["keytool", "-printcert", "-rfc", "-jarfile", signed], text=True)
        cert = re.search("-----BEGIN CERTIFICATE-----.*?-----END CERTIFICATE-----", pem, re.S)
        if not cert or hashlib.sha256(ssl.PEM_cert_to_DER_cert(cert[0])).hexdigest() != pin:
            raise ValueError("Unexpected Google Play upload certificate")
        print(signed.replace(output / signed.name))


if __name__ == "__main__":
    main()
