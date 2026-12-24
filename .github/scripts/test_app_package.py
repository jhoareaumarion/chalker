import unittest

from app_package import LOCALHOST, SERVERS, problems, servers


def badging(app="eu.hoareaumarion.chalker", name="Chalker", more=""):
    return (f"package: name='{app}' versionCode='10000' versionName='0.1.0'\n"
            f"uses-permission: name='android.permission.INTERNET'\n"
            f"uses-permission: name='{app}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION'\n"
            "uses-permission: name='android.permission.VIBRATE'\n"
            "uses-permission: name='android.permission.POST_NOTIFICATIONS'\n"
            "uses-permission: name='android.permission.FOREGROUND_SERVICE'\n"
            "uses-permission: name='android.permission.FOREGROUND_SERVICE_SPECIAL_USE'\n"
            "uses-permission: name='android.permission.WAKE_LOCK'\n"
            "uses-permission: name='android.permission.POST_PROMOTED_NOTIFICATIONS'\n"
            f"application-label:'{name}'\n{more}")


MANIFEST = """
        A: http://schemas.android.com/apk/res/android:allowBackup(0x01010280)=false
        A: http://schemas.android.com/apk/res/android:usesCleartextTraffic(0x010104ec)=false
        A: http://schemas.android.com/apk/res/android:dataExtractionRules(0x0101063e)=@0x7f110001
"""
REAL = SERVERS.strip()
TEST = (SERVERS + LOCALHOST).strip()
NAMED = "A: http://schemas.android.com/apk/res/android:networkSecurityConfig(0x01010527)=@0x7f110003\n"
RESOURCES = """
    resource 0x7f110002 xml/file_paths
      () (file) res/7F.xml type=XML
    resource 0x7f110003 xml/network_security_config
      () (file) res/8G.xml type=XML
"""


class Problems(unittest.TestCase):
    def test_the_real_app(self):
        self.assertEqual([], problems(badging(), MANIFEST, REAL, test=False))

    def test_the_app_of_a_pull_request_is_another_app(self):
        test = badging("eu.hoareaumarion.chalker.test", "Chalker test", "application-debuggable\n")
        self.assertEqual([], problems(test, MANIFEST, TEST, test=True))
        self.assertEqual(4, len(problems(test, MANIFEST, REAL, test=False)))  # the id, its permission, the name, debuggable
        self.assertEqual(4, len(problems(badging(), MANIFEST, TEST, test=True)))

    def test_a_permission_nobody_decided(self):
        for line in ("uses-permission: name='android.permission.CAMERA'",
                     "uses-permission-sdk-23: name='android.permission.CAMERA'"):
            self.assertEqual(1, len(problems(badging(more=line), MANIFEST, REAL, test=False)))

    def test_another_server_or_no_configuration(self):
        for network in (None, "", TEST, REAL.replace("E: trust-anchors\n", "", 1), REAL.replace("=false", "=true"),
                        REAL.replace("auth.", "other.")):
            self.assertEqual(1, len(problems(badging(), MANIFEST, network, test=False)))

    def test_the_configuration_is_the_one_the_manifest_names(self):
        asked = []

        def dump(file):
            asked.append(file)
            return "E: network-security-config (line=5)\n    E: base-config (line=6)\n\n"

        self.assertEqual("E: network-security-config\nE: base-config", servers(NAMED, RESOURCES, dump))
        self.assertEqual(["res/8G.xml"], asked)
        self.assertIsNone(servers("", RESOURCES, dump))
        self.assertIsNone(servers(NAMED, "", dump))
        two = RESOURCES + "      (v30) (file) res/9H.xml type=XML\n"
        self.assertIsNone(servers(NAMED, two, dump))

    def test_a_backup_or_cleartext_traffic_allowed_or_not_said(self):
        self.assertEqual(2, len(problems(badging(), MANIFEST.replace("false", "true"), REAL, test=False)))
        self.assertEqual(3, len(problems(badging(), "", REAL, test=False)))


if __name__ == "__main__":
    unittest.main()
