#!/usr/bin/env bash
# Signs the APK and the bundle of the app (#1069). Usage: app_sign.sh <unsigned.apk> <unsigned.aab> <out> <version>
#
# From the environment android-release (docs/how-to/publish-the-android-app.md):
#   ANDROID_KEYSTORE           the PKCS12 keystore, in base64
#   ANDROID_KEYSTORE_PASSWORD  its password
#   ANDROID_CERT_SHA256        the fingerprint of its certificate, which is public: another key is refused, since a
#                              phone would refuse the update
#
# Prints signed=true for $GITHUB_OUTPUT, or signed=false when one of them is missing: nothing is signed then.
set -euo pipefail
apk=$1 aab=$2 out=$3 version=$4

for name in ANDROID_KEYSTORE ANDROID_KEYSTORE_PASSWORD ANDROID_CERT_SHA256; do
  if [ -z "${!name:-}" ]; then
    echo "::warning title=The Android app is not published::No signed app: $name is missing from the environment" \
      "android-release. See docs/how-to/publish-the-android-app.md." >&2
    echo "signed=false"
    exit 0
  fi
done

tools=$(find "$ANDROID_HOME/build-tools" -mindepth 1 -maxdepth 1 -name '[0-9]*' | sort -V | tail -1)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
(umask 077 && base64 --decode <<< "$ANDROID_KEYSTORE" > "$work/key.p12")
export ANDROID_KEYSTORE_PASSWORD
fingerprint() { tr -d ':[:space:]' | tr '[:upper:]' '[:lower:]'; }
expected=$(fingerprint <<< "$ANDROID_CERT_SHA256")

keytool -exportcert -keystore "$work/key.p12" -storepass:env ANDROID_KEYSTORE_PASSWORD -alias chalker \
  -file "$work/cert.der" >&2
actual=$(sha256sum "$work/cert.der" | cut -d' ' -f1)
if [ "$actual" != "$expected" ]; then
  echo "::error::The key of ANDROID_KEYSTORE is not the one of ANDROID_CERT_SHA256: nothing is signed." >&2
  exit 1
fi

mkdir -p "$out"
"$tools/apksigner" sign --ks "$work/key.p12" --ks-pass env:ANDROID_KEYSTORE_PASSWORD --ks-key-alias chalker \
  --out "$out/chalker-$version.apk" "$apk" >&2
rm -f "$out/chalker-$version.apk.idsig" # for adb alone
"$tools/apksigner" verify --print-certs "$out/chalker-$version.apk" | grep -F "SHA-256 digest: $expected" >&2
jarsigner -keystore "$work/key.p12" -storepass:env ANDROID_KEYSTORE_PASSWORD \
  -signedjar "$out/chalker-$version.aab" "$aab" chalker > "$work/log" || { cat "$work/log" >&2; exit 1; }
# -strict does not fit: it refuses every certificate that no authority issued, as Android's are.
jarsigner -verify "$out/chalker-$version.aab" | grep -x 'jar verified.' >&2
echo "signed=true"
