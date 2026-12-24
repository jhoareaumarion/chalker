import unittest

from app_package import problems


def badging(app="eu.hoareaumarion.chalker", name="Chalker", more=""):
    return (f"package: name='{app}' versionCode='10000' versionName='0.1.0'\n"
            f"uses-permission: name='android.permission.INTERNET'\n"
            f"uses-permission: name='{app}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION'\n"
            f"application-label:'{name}'\n{more}")


MANIFEST = """
        A: http://schemas.android.com/apk/res/android:allowBackup(0x01010280)=false
        A: http://schemas.android.com/apk/res/android:usesCleartextTraffic(0x010104ec)=false
        A: http://schemas.android.com/apk/res/android:dataExtractionRules(0x0101063e)=@0x7f110001
"""


class Problems(unittest.TestCase):
    def test_the_real_app(self):
        self.assertEqual([], problems(badging(), MANIFEST, test=False))

    def test_the_app_of_a_pull_request_is_another_app(self):
        test = badging("eu.hoareaumarion.chalker.test", "Chalker test", "application-debuggable\n")
        self.assertEqual([], problems(test, MANIFEST, test=True))
        self.assertEqual(4, len(problems(test, MANIFEST, test=False)))  # the id, its permission, the name, debuggable
        self.assertEqual(4, len(problems(badging(), MANIFEST, test=True)))

    def test_a_permission_nobody_decided(self):
        for line in ("uses-permission: name='android.permission.CAMERA'",
                     "uses-permission-sdk-23: name='android.permission.CAMERA'"):
            self.assertEqual(1, len(problems(badging(more=line), MANIFEST, test=False)))

    def test_a_backup_or_cleartext_traffic_allowed_or_not_said(self):
        self.assertEqual(2, len(problems(badging(), MANIFEST.replace("false", "true"), test=False)))
        self.assertEqual(3, len(problems(badging(), "", test=False)))


if __name__ == "__main__":
    unittest.main()
