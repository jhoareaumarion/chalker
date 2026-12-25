"""Uploads a version of the app to the internal testing of Google Play (#1069).

Usage: app_play.py <bundle.aab> --name <X.Y.Z> --code <version code> --priority <0-5>
The access token is in PLAY_TOKEN, and what is new in the version in NOTES, in French. Google Play Developer API v3: an edit gathers the changes, its commit applies them
all or none.

Can be repeated: a version already in the track is left as it is, and a bundle already uploaded is not sent again.
"""
import argparse
import json
import os
import sys
import urllib.error
import urllib.request

PACKAGE = "eu.hoareaumarion.chalker"
TRACK = "internal"
LANGUAGE = "fr-FR"
HOST = "https://androidpublisher.googleapis.com"
APP = f"/androidpublisher/v3/applications/{PACKAGE}/edits"


def call(method, path, body=None, content="application/json"):
    request = urllib.request.Request(HOST + path, data=body, method=method, headers={
        "Authorization": f"Bearer {os.environ['PLAY_TOKEN']}", "Content-Type": content})
    try:
        with urllib.request.urlopen(request, timeout=300) as response:
            return json.loads(response.read() or b"{}")
    except urllib.error.HTTPError as error:
        raise SystemExit(f"::error::Google Play refused {method} {path}: {error.code} "
                         f"{' '.join(error.read().decode(errors='replace').split())}") from None


def publish(bundle, name, code, priority, notes, call=call):
    """What was done, in one line."""
    edit = f"{APP}/{call('POST', APP, b'{}')['id']}"
    releases = call("GET", f"{edit}/tracks/{TRACK}").get("releases", [])
    newest = max((int(c) for release in releases for c in release.get("versionCodes", [])), default=0)
    if newest >= code:
        call("DELETE", edit)
        return f"Google Play already has the version code {newest} in the track {TRACK}: nothing sent."
    uploaded = {item["versionCode"] for item in call("GET", f"{edit}/bundles").get("bundles", [])}
    if code not in uploaded:
        call("POST", f"/upload{edit}/bundles?uploadType=media", bundle, "application/octet-stream")
    call("PUT", f"{edit}/tracks/{TRACK}", json.dumps({"track": TRACK, "releases": [{
        "name": name, "versionCodes": [str(code)], "status": "completed", "inAppUpdatePriority": priority,
        "releaseNotes": [{"language": LANGUAGE, "text": notes}],
    }]}).encode())
    call("POST", f"{edit}:commit")
    return f"Version {name} ({code}, priority {priority}) is in the track {TRACK}."


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("bundle")
    parser.add_argument("--name", required=True)
    parser.add_argument("--code", type=int, required=True)
    parser.add_argument("--priority", type=int, choices=range(6), required=True)
    args = parser.parse_args()
    with open(args.bundle, "rb") as file:
        print(publish(file.read(), args.name, args.code, args.priority, os.environ["NOTES"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
