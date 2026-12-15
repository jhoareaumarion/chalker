import unittest

from changes import changed, needs_app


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


if __name__ == "__main__":
    unittest.main()
