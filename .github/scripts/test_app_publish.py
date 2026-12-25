import os
import pathlib
import subprocess

from test_changes import GitRepository

SCRIPT = pathlib.Path(__file__).with_name("app_publish.sh")
# Enough of gh for one release: its state is the file "release", its calls the file "calls".
GH = """#!/usr/bin/env bash
echo "$2" >> "$STATE/calls"
case $2 in
  view) if [ -f "$STATE/release" ]; then cat "$STATE/release"; else echo "release not found" >&2; exit 1; fi ;;
  create) echo true > "$STATE/release"; printf '%s\\n' "$@" > "$STATE/created" ;;
  delete) rm "$STATE/release" ;;
  edit) git ls-remote --exit-code origin "refs/tags/$3" > /dev/null && echo false > "$STATE/release" ;;
esac
"""


class Publish(GitRepository):
    def setUp(self):
        super().setUp()
        self.state = pathlib.Path(self.dir.name, ".state")
        self.state.mkdir()
        gh = self.state / "gh"
        gh.write_text(GH)
        gh.chmod(0o755)
        subprocess.run(["git", "init", "-q", "--bare", self.state / "origin"], check=True)
        self.git("remote", "add", "origin", str(self.state / "origin"))
        self.commit("app/src/App.tsx")
        self.git("push", "-q", "origin", "main")

    def publish(self, version="0.1.0"):
        (self.state / "calls").write_text("")
        code = subprocess.run([SCRIPT, version, self.head(), "signed"], capture_output=True, env={
            **os.environ, "PATH": f"{self.state}:{os.environ['PATH']}", "STATE": str(self.state),
            "NOTES": "Profil : A\nSkills : B"}).returncode
        return code, (self.state / "calls").read_text().split()

    def head(self):
        return subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()

    def tags(self):
        return subprocess.check_output(["git", "ls-remote", "--tags", "origin"], text=True).splitlines()

    def test_the_release_is_published_last_once_the_tag_exists(self):
        self.assertEqual((0, ["view", "create", "edit"]), self.publish())
        self.assertEqual([f"{self.head()}\trefs/tags/app-v0.1.0"], self.tags())
        self.assertEqual("false\n", (self.state / "release").read_text())

    def test_the_release_holds_the_bundle_for_google_play_alone(self):
        self.publish()
        created = (self.state / "created").read_text().splitlines()
        self.assertEqual(["signed/chalker-0.1.0.aab"], [arg for arg in created if arg.startswith("signed/")])

    def test_the_release_opens_with_its_notes(self):
        self.publish()
        self.assertIn("--notes\nProfil : A\nSkills : B\n\nThe Android app", (self.state / "created").read_text())

    def test_a_published_release_is_left_as_it_is(self):
        self.publish()
        self.assertEqual((0, ["view"]), self.publish())
        self.assertEqual(1, len(self.tags()))

    def test_an_interrupted_one_is_made_again(self):
        self.publish()
        (self.state / "release").write_text("true\n")  # the tag was pushed, the release stayed a draft
        self.assertEqual((0, ["view", "delete", "create", "edit"]), self.publish())
        self.assertEqual(1, len(self.tags()))

    def test_a_tag_on_another_commit_stops_it(self):
        self.git("tag", "app-v0.1.0")
        self.commit("app/src/App.tsx")
        code, calls = self.publish()
        self.assertNotEqual(0, code)
        self.assertNotIn("edit", calls)


if __name__ == "__main__":
    import unittest
    unittest.main()
