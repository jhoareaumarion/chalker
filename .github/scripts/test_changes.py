import os
import pathlib
import subprocess
import tempfile
import unittest

from changes import base_of, changed, needs_app, newest_tag


class NeedsApp(unittest.TestCase):
    def test_documentation_alone_does_not(self):
        self.assertFalse(needs_app([
            "docs/ui-design/mockups/depart-1-skills.html",
            "docs/ui-design/design-system/css/chalker.css",
            "docs/explanation/adr/0044-skill-declaration.md",
            "README.md",
            "CLAUDE.md",
        ]))

    def test_code_does(self):
        self.assertTrue(needs_app(["docs/reference/features.md", "src/Chalker.Web/Pages/Index.cshtml"]))

    def test_design_system_assets_do_as_the_tests_compare_them(self):
        self.assertTrue(needs_app(["docs/ui-design/design-system/assets/lift-pictograms.svg"]))

    def test_markdown_outside_the_root_and_docs_does(self):
        self.assertTrue(needs_app(["src/Chalker.Web/notes.md"]))

    def test_the_workflow_and_its_scripts_do(self):
        self.assertTrue(needs_app([".github/workflows/ci.yml"]))
        self.assertTrue(needs_app([".github/scripts/changes.py"]))

    def test_the_seed_and_the_build_files_do(self):
        self.assertTrue(needs_app(["seed/skills.json"]))
        self.assertTrue(needs_app(["Dockerfile"]))
        self.assertTrue(needs_app(["Directory.Packages.props"]))

    def test_no_change_does_not(self):
        self.assertFalse(needs_app([]))


class Changed(unittest.TestCase):
    def test_a_base_that_cannot_be_compared_gives_none(self):
        self.assertIsNone(changed("", "HEAD"))
        self.assertIsNone(changed("0" * 40, "HEAD"))
        self.assertIsNone(changed("not-a-commit", "HEAD"))



class NewestTag(unittest.TestCase):
    def test_is_the_highest_version_not_the_last_in_text_order(self):
        self.assertEqual("0.129.0", newest_tag(["v0.9.0", "v0.128.1", "v0.129.0", "v0.128.2", "v1.0.0-rc", "x"]))

    def test_is_none_without_a_version_tag(self):
        self.assertIsNone(newest_tag(["latest"]))


class GitRepository(unittest.TestCase):
    """A throwaway repository, the working directory of the test."""

    def setUp(self):
        self.cwd = os.getcwd()
        self.dir = tempfile.TemporaryDirectory()
        os.chdir(self.dir.name)
        self.git("init", "-q", "-b", "main")
        self.count = 0

    def tearDown(self):
        os.chdir(self.cwd)
        self.dir.cleanup()

    def git(self, *args):
        subprocess.run(["git", "-c", "user.name=t", "-c", "user.email=t@t", "-c", "commit.gpgsign=false",
                        "-c", "tag.gpgsign=false", *args], check=True, capture_output=True, stdin=subprocess.DEVNULL)

    def commit(self, path):
        self.count += 1
        file = pathlib.Path(path)
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(str(self.count))
        self.git("add", "-A")
        self.git("commit", "-q", "-m", path)


class OnMain(GitRepository):
    """A run on main compares with the newest version tag, not with the previous push (ADR 0050)."""

    def test_a_documentation_merge_after_an_unreleased_code_merge_builds_the_app(self):
        self.commit("src/App.cs")
        self.git("tag", "v0.128.1")
        self.commit("src/Other.cs")  # its run was replaced: never tagged
        self.commit("docs/notes.md")
        self.assertEqual("v0.128.1", base_of(""))
        self.assertTrue(needs_app(changed(base_of(""), "HEAD")))
        self.assertFalse(needs_app(changed("HEAD~1", "HEAD")))  # what the previous push gave

    def test_a_documentation_merge_after_a_released_one_does_not(self):
        self.commit("src/App.cs")
        self.git("tag", "v0.128.1")
        self.commit("docs/notes.md")
        self.assertFalse(needs_app(changed(base_of(""), "HEAD")))

    def test_a_tag_of_the_app_is_not_the_base(self):
        self.commit("src/App.cs")
        self.git("tag", "v0.128.1")
        self.commit("src/Other.cs")
        self.git("tag", "app-v9.0.0")
        self.assertEqual("v0.128.1", base_of(""))

    def test_a_pull_request_compares_with_its_base(self):
        self.assertEqual("abc", base_of("abc"))


if __name__ == "__main__":
    unittest.main()
