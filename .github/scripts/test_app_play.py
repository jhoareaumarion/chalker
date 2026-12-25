import json
import unittest

from app_play import APP, publish


class GooglePlay:
    """A track of Google Play, enough of it for an edit."""

    def __init__(self, track=(), bundles=()):
        self.track, self.bundles, self.calls, self.update = track, list(bundles), [], None

    def __call__(self, method, path, body=None, content="application/json"):
        self.calls.append((method, path.replace(APP, "")))
        if path == APP:
            return {"id": "7"}
        if method == "GET" and path.endswith("/tracks/internal"):
            return {"releases": [{"versionCodes": [str(code)]} for code in self.track]} if self.track else {}
        if method == "GET" and path.endswith("/bundles"):
            return {"bundles": [{"versionCode": code} for code in self.bundles]} if self.bundles else {}
        if method == "PUT":
            self.update = json.loads(body)
        return {}


class Publish(unittest.TestCase):
    def test_a_new_version(self):
        play = GooglePlay(track=[10000], bundles=[10000])
        publish(b"bundle", "0.1.1", 10001, 5, "Profil : A", play)
        self.assertEqual([("POST", ""), ("GET", "/7/tracks/internal"), ("GET", "/7/bundles"),
                          ("POST", "/upload/7/bundles?uploadType=media"), ("PUT", "/7/tracks/internal"),
                          ("POST", "/7:commit")], play.calls)
        self.assertEqual([{"name": "0.1.1", "versionCodes": ["10001"], "status": "completed",
                           "inAppUpdatePriority": 5,
                           "releaseNotes": [{"language": "fr-FR", "text": "Profil : A"}]}], play.update["releases"])

    def test_the_first_version(self):
        play = GooglePlay()
        publish(b"bundle", "0.1.0", 10000, 0, "Profil : A", play)
        self.assertEqual(0, play.update["releases"][0]["inAppUpdatePriority"])

    def test_a_version_already_there_or_older_changes_nothing(self):
        for there in (10001, 10002):
            play = GooglePlay(track=[there], bundles=[there])
            publish(b"bundle", "0.1.1", 10001, 0, "Profil : A", play)
            self.assertEqual([("POST", ""), ("GET", "/7/tracks/internal"), ("DELETE", "/7")], play.calls)

    def test_a_bundle_already_uploaded_is_not_sent_again(self):
        play = GooglePlay(bundles=[10000])
        publish(b"bundle", "0.1.0", 10000, 0, "Profil : A", play)
        self.assertNotIn(("POST", "/upload/7/bundles?uploadType=media"), play.calls)
        self.assertIn(("POST", "/7:commit"), play.calls)


if __name__ == "__main__":
    unittest.main()
