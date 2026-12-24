#!/usr/bin/env bash
# Signs the bundle of the app for Google Play (#1069). Usage: app_sign.sh <unsigned.aab> <out> <version>
# The key is the upload key: Google signs what Play installs with its own.
#
# From the environment android-release (docs/how-to/publish-the-android-app.md):
#   ANDROID_KEYSTORE           the PKCS12 keystore, in base64
#   ANDROID_KEYSTORE_PASSWORD  its password
#   ANDROID_CERT_SHA256        the fingerprint of its certificate, which is public: another key is refused, since
#                              Google Play would refuse the bundle
#
# Prints signed=true for $GITHUB_OUTPUT, or signed=false when one of them is missing: nothing is signed then.
set -euo pipefail
aab=$1 out=$2 version=$3

for name in ANDROID_KEYSTORE ANDROID_KEYSTORE_PASSWORD ANDROID_CERT_SHA256; do
  if [ -z "${!name:-}" ]; then
    echo "::warning title=The Android app is not published::No signed app: $name is missing from the environment" \
      "android-release. See docs/how-to/publish-the-android-app.md." >&2
    echo "signed=false"
    exit 0
  fi
done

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
jarsigner -keystore "$work/key.p12" -storepass:env ANDROID_KEYSTORE_PASSWORD \
  -signedjar "$out/chalker-$version.aab" "$aab" chalker > "$work/log" || { cat "$work/log" >&2; exit 1; }
# -strict does not fit: it refuses every certificate that no authority issued, as Android's are.
jarsigner -verify "$out/chalker-$version.aab" | grep -x 'jar verified.' >&2
# The certificate the bundle carries, read from the signed file itself. In English, whatever the runner.
signer=$(keytool -J-Duser.language=en -printcert -jarfile "$out/chalker-$version.aab" | sed -n 's/^.*SHA256: //p' | fingerprint)
if [ "$signer" != "$expected" ]; then
  echo "::error::The signed bundle does not carry the certificate of ANDROID_CERT_SHA256." >&2
  exit 1
fi
echo "signed=true"
