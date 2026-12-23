import json
import unittest

from app_release import PACKAGE, choose, code, next_version, priority, restricted_to_main, ships
from test_changes import GitRepository


class Ships(unittest.TestCase):
    def test_what_the_app_holds_makes_a_version(self):
        for path in ("app/src/App.tsx", "app/android/app/build.gradle", "app/package-lock.json", "seed/movements.json",
                     "docs/ui-design/design-system/css/tokens.css", "docs/ui-design/design-system/assets/icons.svg"):
            self.assertTrue(ships([path]), path)

    def test_the_site_the_tests_and_the_workflow_make_none(self):
        self.assertFalse(ships(["src/Chalker.Web/Program.cs", "app/tests/App.test.tsx", "app/e2e/app.spec.ts",
                                "comparison/cases/days.json", ".github/workflows/ci.yml", "docs/how-to/x.md"]))


class Version(unittest.TestCase):
    def test_the_next_patch(self):
        self.assertEqual("0.1.10", next_version("0.1.9", "0.1.0"))

    def test_the_first_one_and_a_chosen_one_are_those_of_package_json(self):
        self.assertEqual("0.1.0", next_version(None, "0.1.0"))
        self.assertEqual("1.0.0", next_version("0.9.12", "1.0.0"))
        self.assertEqual("1.0.1", next_version("1.0.0", "1.0.0"))

    def test_the_code_grows_with_the_version(self):
        ordered = ["0.1.0", "0.1.1", "0.1.9999", "0.2.0", "0.999.9999", "1.0.0", "209.999.9999"]
        self.assertEqual(sorted(map(code, ordered)), list(map(code, ordered)))
        self.assertEqual(len(ordered), len(set(map(code, ordered))))
        self.assertLessEqual(code(ordered[-1]), 2_100_000_000)

    def test_a_version_without_a_code_stops(self):
        for version in ("0.1.10000", "0.1000.0", "210.0.0"):
            with self.assertRaises(SystemExit):
                code(version)


class Priority(unittest.TestCase):
    def test_a_line_of_its_own_marks_an_important_version(self):
        self.assertEqual(5, priority("fix: keep the sets of a session\n\nApp-Update: important\nCo-Authored-By: x\n"))
        self.assertEqual(5, priority("fix: x\r\n\r\nApp-update: Important\r\n"))

    def test_a_mention_does_not(self):
        self.assertEqual(0, priority("docs: write `App-Update: important` to mark a version\n"))
        self.assertEqual(0, priority("fix: x\n\nApp-Update: importantly\n"))


class Choose(GitRepository):
    def message(self, text):
        self.git("commit", "-q", "--amend", "-m", text)

    def test_the_first_version(self):
        self.commit("app/src/App.tsx")
        self.assertEqual(("0.1.0", 0), choose("0.1.0"))

    def test_a_change_to_the_app_is_the_next_patch(self):
        self.commit("app/src/App.tsx")
        self.git("tag", "app-v0.1.9")
        self.git("tag", "app-v0.1.10")
        self.commit("app/src/App.tsx")
        self.assertEqual(("0.1.11", 0), choose("0.1.0"))

    def test_a_change_to_the_site_alone_publishes_no_app_and_its_tags_do_not_count(self):
        self.commit("app/src/App.tsx")
        self.git("tag", "app-v0.1.0")
        self.commit("src/App.cs")
        self.git("tag", "v9.0.0")
        self.assertEqual((None, 0), choose("0.1.0"))

    def test_a_change_whose_run_was_replaced_is_published_by_the_next_one(self):
        self.commit("app/src/App.tsx")
        self.git("tag", "app-v0.1.0")
        self.commit("app/src/App.tsx")
        self.commit("docs/x.md")
        self.assertEqual(("0.1.1", 0), choose("0.1.0"))

    def test_a_commit_keeps_its_version_when_its_run_is_repeated(self):
        self.commit("app/src/App.tsx")
        self.git("tag", "app-v0.1.0")
        self.commit("app/src/App.tsx")
        self.message("fix: x\n\nApp-Update: important")
        self.assertEqual(("0.1.1", 5), choose("0.1.0"))
        self.git("tag", "app-v0.1.1")
        self.assertEqual(("0.1.1", 5), choose("0.1.0"))
        self.assertEqual(("0.1.1", 5), choose("1.0.0"))

    def test_a_late_run_publishes_nothing(self):
        self.commit("app/src/App.tsx")
        self.commit("app/src/App.tsx")
        self.git("tag", "app-v0.1.0")
        self.git("checkout", "-q", "HEAD~1")
        self.assertEqual((None, 0), choose("0.1.0"))

    def test_an_important_change_counts_once(self):
        self.commit("app/src/App.tsx")
        self.git("tag", "app-v0.1.0")
        self.commit("app/src/App.tsx")
        self.message("fix: x\n\nApp-Update: important")
        self.commit("app/src/Other.tsx")
        self.assertEqual(("0.1.1", 5), choose("0.1.0"))
        self.git("tag", "app-v0.1.1")
        self.commit("app/src/App.tsx")
        self.assertEqual(("0.1.2", 0), choose("0.1.0"))


class RestrictedToMain(unittest.TestCase):
    CUSTOM = {"deployment_branch_policy": {"protected_branches": False, "custom_branch_policies": True}}

    def test_only_main_alone(self):
        self.assertTrue(restricted_to_main(self.CUSTOM, [{"name": "main", "type": "branch"}]))

    def test_nothing_else(self):
        main = {"name": "main", "type": "branch"}
        self.assertFalse(restricted_to_main({"deployment_branch_policy": None}, [main]))
        self.assertFalse(restricted_to_main(self.CUSTOM, []))
        self.assertFalse(restricted_to_main(self.CUSTOM, [{"name": "main", "type": "tag"}]))
        self.assertFalse(restricted_to_main(self.CUSTOM, [main, {"name": "refs/pull/*/merge", "type": "branch"}]))


class Package(unittest.TestCase):
    def test_the_version_of_package_json_can_be_published(self):
        self.assertGreater(code(json.loads(PACKAGE.read_text())["version"]), 1)


if __name__ == "__main__":
    unittest.main()
