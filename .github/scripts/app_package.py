"""Checks what an APK of the app declares, before anybody installs it (#1069).

Usage: app_package.py <aapt2> <apk> [--test]

--test: the APK of a pull request, which must be another app than Chalker for Android. A library can add a permission
or an option to the manifest without a line of ours changing: a permission listed here is a decision.
"""
import re
import subprocess
import sys

APP = "eu.hoareaumarion.chalker"
PERMISSIONS = {
    "android.permission.INTERNET",  # to sign in and to call Chalker (#1088), Polar and Withings (#1126)
    "android.permission.POST_NOTIFICATIONS",  # the reminders of the planned sessions, once turned on (#1123)
    # The backups that are made on their own, by WorkManager (#1093): only with a network, awake until the end, and
    # planned again after a restart of the phone. The last one is also to set the alarm of the reminders again (#1123).
    "android.permission.ACCESS_NETWORK_STATE",
    "android.permission.WAKE_LOCK",
    "android.permission.RECEIVE_BOOT_COMPLETED",
    # To unlock the phone before the recovery key is shown again (#1093); the second one is for Android 8.
    "android.permission.USE_BIOMETRIC",
    "android.permission.USE_FINGERPRINT",
    "android.permission.READ_CALENDAR",  # the classes booked in Peppy, once connected (#1301, ADR 0072)
    "android.permission.VIBRATE",  # the end of a timer of a run (#1119)
    # The run in a notification, on time with the phone locked (#1122), which also needs WAKE_LOCK and POST_NOTIFICATIONS.
    "android.permission.FOREGROUND_SERVICE",
    "android.permission.FOREGROUND_SERVICE_SPECIAL_USE",
    "android.permission.POST_PROMOTED_NOTIFICATIONS",
}

# The servers the app may speak to (ADR 0068, 0069): no authority is trusted for any other, whatever asks.
SERVERS = """
E: network-security-config
E: base-config
A: cleartextTrafficPermitted=false
E: trust-anchors
E: domain-config
E: domain
A: includeSubdomains=false
T: 'auth.hoareau-marion.eu'
E: domain
A: includeSubdomains=false
T: 'chalker.hoareau-marion.eu'
E: domain
A: includeSubdomains=false
T: 'www.polaraccesslink.com'
E: domain
A: includeSubdomains=false
T: 'wbsapi.withings.net'
E: trust-anchors
E: certificates
A: src="system" (Raw: "system")
"""
# « Chalker test » can be tried with servers of one's own, on the phone itself.
LOCALHOST = """E: domain-config
A: cleartextTrafficPermitted=true
E: domain
A: includeSubdomains=false
T: 'localhost'
"""


def servers(manifest, resources, dump):
    """The network configuration the manifest names, as aapt2 shows it, without line numbers; None without one."""
    named = re.search(r"android:networkSecurityConfig\(0x[0-9a-f]+\)=@(0x[0-9a-f]+)", manifest)
    # The release build shortens the names of the files.
    files = named and re.findall(rf"^\s*resource {named.group(1)} .*\n((?:\s+\(.*\n?)+)", resources, re.MULTILINE)
    paths = files and re.findall(r"\(file\) (\S+)", files[0])
    # Several files would be one for each version of Android or language: which one holds is not decided here.
    if not paths or len(paths) != 1:
        return None
    lines = (re.sub(r" \(line=\d+\)$", "", line.strip()) for line in dump(paths[0]).splitlines())
    return "\n".join(line for line in lines if line)


def problems(badging, manifest, network, test):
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
    expect("network security configuration", network, (SERVERS + (LOCALHOST if test else "")).strip())
    return found


def main(argv):
    aapt2, apk, test = argv[1], argv[2], "--test" in argv[3:]

    def dump(*what):
        return subprocess.check_output([aapt2, "dump", *what, apk], text=True, encoding="utf-8")

    def xml(file):
        return dump("xmltree", "--file", file)

    manifest = xml("AndroidManifest.xml")
    found = problems(dump("badging"), manifest, servers(manifest, dump("resources"), xml), test)
    for line in found:
        print(f"::error::{apk}: {line}")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
