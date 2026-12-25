#!/usr/bin/env bash
# Tags the commit app-v<version> and publishes a GitHub release with the signed bundle (#1069).
# Usage: app_publish.sh <version> <commit> <folder of the files>, with what is new in the version in NOTES (#1277).
#
# Can be repeated: a published release is left as it is, and one that was interrupted is made again. The release is
# published last, once it holds its file and the tag exists.
set -euo pipefail
version=$1 commit=$2 folder=$3
tag="app-v$version"

state=$(gh release view "$tag" --json isDraft --jq .isDraft 2>&1) || {
  [ "$state" = "release not found" ] || { echo "$state" >&2; exit 1; }
  state=missing
}
if [ "$state" = false ]; then
  echo "$tag is already published."
  exit 0
fi
[ "$state" = missing ] || gh release delete "$tag" --yes

notes="$NOTES

The Android app, as sent to Google Play: install Chalker from Google Play. The .aab cannot be installed on a phone."
gh release create "$tag" --draft --target "$commit" --title "App $version" --notes "$notes" \
  "$folder/chalker-$version.aab"
git tag "$tag" "$commit" 2>/dev/null || [ "$(git rev-parse "$tag^{commit}")" = "$commit" ]
git push origin "refs/tags/$tag"
gh release edit "$tag" --draft=false
