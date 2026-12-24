import base64
import hashlib
import os
import pathlib
import shutil
import subprocess
import tempfile
import unittest
import zipfile

SCRIPT = pathlib.Path(__file__).with_name("app_sign.sh")
PASSWORD = "made-up-password"


@unittest.skipUnless(shutil.which("keytool") and shutil.which("jarsigner"), "needs a JDK, which the runner of CI has")
class Sign(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        cls.folder = pathlib.Path(folder.name)
        keystore, certificate = cls.folder / "key.p12", cls.folder / "key.der"
        key = ["-keystore", str(keystore), "-storepass", PASSWORD, "-alias", "chalker"]
        subprocess.run(["keytool", "-genkeypair", *key, "-storetype", "PKCS12", "-keyalg", "RSA", "-keysize", "2048",
                        "-dname", "CN=Chalker"], check=True, capture_output=True)
        subprocess.run(["keytool", "-exportcert", *key, "-file", str(certificate)], check=True, capture_output=True)
        with zipfile.ZipFile(cls.folder / "unsigned.aab", "w") as bundle:
            bundle.writestr("base/manifest/AndroidManifest.xml", "made up")
        cls.secrets = {"ANDROID_KEYSTORE": base64.b64encode(keystore.read_bytes()).decode(),
                       "ANDROID_KEYSTORE_PASSWORD": PASSWORD,
                       "ANDROID_CERT_SHA256": hashlib.sha256(certificate.read_bytes()).hexdigest()}

    def sign(self, out, **secrets):
        return subprocess.run([SCRIPT, self.folder / "unsigned.aab", self.folder / out, "0.1.0"], capture_output=True,
                              text=True, env={**os.environ, **self.secrets, **secrets})

    def test_the_bundle_alone_is_signed(self):
        result = self.sign("signed")
        self.assertEqual((0, "signed=true\n"), (result.returncode, result.stdout), result.stderr)
        self.assertEqual(["chalker-0.1.0.aab"], os.listdir(self.folder / "signed"))

    def test_another_key_signs_nothing(self):
        result = self.sign("refused", ANDROID_CERT_SHA256="0" * 64)
        self.assertEqual((1, ""), (result.returncode, result.stdout))
        self.assertFalse((self.folder / "refused").exists())

    def test_without_a_secret_nothing_is_signed(self):
        result = self.sign("none", ANDROID_KEYSTORE="")
        self.assertEqual((0, "signed=false\n"), (result.returncode, result.stdout))
        self.assertFalse((self.folder / "none").exists())


if __name__ == "__main__":
    unittest.main()
