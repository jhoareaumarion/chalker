"""Checks what an APK of the app declares, before anybody installs it (#1069).

Usage: app_package.py <aapt2> <apk> [--test]

--test: the APK of a pull request, which must be another app than Chalker for Android. A library can add a permission
or an option to the manifest without a line of ours changing: a permission listed here is a decision.
"""
import re
import subprocess
import sys

APP = "eu.hoareaumarion.chalker"
PERMISSIONS = {"android.permission.INTERNET"}  # to sign in and to call Chalker (#1088)


def problems(badging, manifest, test):
    """One line per thing that is not as decided."""
    app = APP + ".test" if test else APP
    found = []

    def expect(what, actual, expected):
        if actual != expected:
            found.append(f"{what}: {actual!r}, expected {expected!r}")

    def attribute(name):
        match = re.search(rf"android:{name}\(0x[0-9a-f]+\)=(\S+)", manifest)
        return match and match.group(1)

    expect("application id", re.search(r"^package: name='([^']*)'", badging, re.MULTILINE).group(1), app)
    expect("name", re.search(r"^application-label:'([^']*)'", badging, re.MULTILINE).group(1),
           "Chalker test" if test else "Chalker")
    # androidx.core declares this one for the app itself; no other app can hold it.
    own = {f"{app}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"}
    expect("permissions", sorted(set(re.findall(r"^uses-permission[^:]*: name='([^']*)'", badging, re.MULTILINE)) - own),
           sorted(PERMISSIONS))
    expect("debuggable", "application-debuggable" in badging, test)
    expect("allowBackup", attribute("allowBackup"), "false")
    expect("dataExtractionRules given", attribute("dataExtractionRules") is not None, True)
    expect("usesCleartextTraffic", attribute("usesCleartextTraffic"), "false")
    return found


def main(argv):
    aapt2, apk, test = argv[1], argv[2], "--test" in argv[3:]

    def dump(*what):
        return subprocess.check_output([aapt2, "dump", *what, apk], text=True, encoding="utf-8")

    found = problems(dump("badging"), dump("xmltree", "--file", "AndroidManifest.xml"), test)
    for line in found:
        print(f"::error::{apk}: {line}")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
