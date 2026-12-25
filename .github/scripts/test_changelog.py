import json
import pathlib
import unittest
from unittest import mock

import changelog
from changelog import (MAX_NOTES, MORE, NOTHING_TO_SEE, app_versions, build, descriptions, minors, notes,
                       of_the_app_alone, parse, version_tags, versions_after)
from test_changes import GitRepository


class ParseTests(unittest.TestCase):
    def test_reads_each_line(self):
        body = "Text\r\n\r\nChangelog: Séances | Correction du calendrier\r\nChangelog: Haltéro, Skills | Hors ligne\r\n"
        self.assertEqual(([("Séances", "Correction du calendrier"), ("Haltéro, Skills", "Hors ligne")], []), parse(body))

    def test_reads_a_page_by_its_former_name(self):
        self.assertEqual(([("Haltéro", "a")], []), parse("Changelog: PRs | a"))

    def test_ignores_comments_code_and_quotes_of_the_format(self):
        body = "<!--\nChangelog: PRs | a\n-->\n```\nChangelog: PRs | b\n```\nWrite `Changelog: PRs | c`."
        self.assertEqual(([], []), parse(body))

    def test_refuses_an_unknown_page_three_pages_and_a_long_text(self):
        body = f"Changelog: Lifts | a\nChangelog: PRs, Skills, Profil | b\nChangelog: PRs | {'x' * 81}\nChangelog: PRs"
        entries, errors = parse(body)
        self.assertEqual([], entries)
        self.assertEqual(4, len(errors))

    def test_accepts_no_description(self):
        self.assertEqual(([], []), parse(None))


def tag(version, message="", date="2026-12-20"):
    return version, date, message


class MinorsTests(unittest.TestCase):
    def test_a_released_minor_has_its_version_date_and_title(self):
        tags = [tag("0.129.4"), tag("0.130.0", "Milestones: #27 | Plus de benchmarks", "2026-12-21")]
        self.assertEqual([{"version": "0.130.0", "date": "2026-12-21", "title": "Plus de benchmarks"}], minors(tags))

    def test_versions_since_the_last_minor_are_no_minor(self):
        tags = [tag("0.130.0", "Milestones: #27 | A"), tag("0.130.1"), tag("0.130.2")]
        self.assertEqual(["0.130.0"], [m["version"] for m in minors(tags)])

    def test_a_minor_without_a_title_has_none(self):
        self.assertEqual([None, None], [m["title"] for m in minors([tag("0.130.0", "Milestones: #27"),
                                                                    tag("0.131.0", "Milestones: #28")])])

    def test_two_milestones_in_one_minor_join_their_titles(self):
        message = "Milestones: #27 | Plus de benchmarks\nMilestones: #28\nMilestones: #29 | Renfo"
        self.assertEqual([{"version": "0.130.0", "date": "2026-12-20", "title": "Plus de benchmarks \u00b7 Renfo"}],
                         minors([tag("0.130.0", message)]))

    def test_the_versions_up_to_v0_128_make_no_minor(self):
        tags = [tag(f"0.{n}.0") for n in range(1, 129)] + [tag("0.128.1"), tag("0.129.0")]
        self.assertEqual([], minors(tags))

    def test_the_version_being_built_is_a_minor_before_its_tag_exists(self):
        current = tag("0.131.0", "Milestones: #28 | Renfo", "2026-12-22")
        self.assertEqual(["0.130.0", "0.131.0"],
                         [m["version"] for m in minors([tag("0.130.0", "Milestones: #27")], current)])

    def test_sorts_numerically(self):
        tags = [tag("0.100.0", "Milestones: #1"), tag("0.9.0", "Milestones: #2")]
        self.assertEqual(["0.9.0", "0.100.0"], [m["version"] for m in minors(tags)])


class InGit(GitRepository):
    def test_the_tags_of_the_app_are_ignored(self):
        self.commit("src/A.cs")
        self.git("tag", "-a", "v0.130.0", "-m", "Milestones: #27")
        self.git("tag", "app-v9.0.0")
        self.git("tag", "-a", "app-v9.1.0", "-m", "Milestones: #54")
        self.assertEqual(["0.130.0"], [version for version, _, _ in version_tags()])
        self.assertEqual([], list(versions_after("0.130.0", "0.130.0")))


class AudienceTests(unittest.TestCase):
    def test_a_line_leaves_the_history_of_the_site_only_for_a_change_to_the_app_alone(self):
        self.assertTrue(of_the_app_alone(["app/src/App.tsx", ".github/workflows/ci.yml", "tests/A.cs", "CLAUDE.md"]))
        for shared in ["src/A.cs", "seed/movements.json", "docs/ui-design/design-system/css/tokens.css"]:
            self.assertFalse(of_the_app_alone(["app/src/App.tsx", shared]))
        self.assertFalse(of_the_app_alone(["src/A.cs"]))
        self.assertFalse(of_the_app_alone([".github/workflows/ci.yml"]))


class AppVersionsTests(GitRepository):
    def merge(self, number, *paths):
        self.git("checkout", "-b", f"pr-{number}")
        for path in paths:
            self.commit(path)
        self.git("checkout", "main")
        self.git("merge", "--no-ff", "-m", f"Merge pull request #{number} from x/pr-{number}", f"pr-{number}")

    def setUp(self):
        super().setUp()
        self.git("checkout", "-B", "main")
        self.commit("README.md")
        self.merge(1, "seed/movements.json")  # before the app
        self.commit("app/package.json")
        self.merge(2, "app/src/A.ts")
        self.merge(3, "src/A.cs")
        self.merge(4, "app/tests/A.ts")

    def versions(self, current):
        entries = app_versions(current, lambda number: f"Changelog: Profil | {number}")
        return [(entry["version"], entry["text"]) for entry in entries]

    def test_the_first_version_has_what_was_merged_for_the_app_since_it_exists(self):
        self.assertEqual([("0.1.0", "2")], self.versions("0.1.0"))

    def test_each_version_has_what_it_added_and_a_repeated_run_the_same(self):
        self.git("tag", "app-v0.1.0")
        self.merge(5, "seed/skills.json")
        expected = [("0.1.1", "5"), ("0.1.0", "2")]
        self.assertEqual(expected, self.versions("0.1.1"))
        self.git("tag", "app-v0.1.1")
        self.assertEqual(expected, self.versions("0.1.1"))

    def built(self, answer):
        """The entries that build writes when GitHub answers `answer`, one pull request a line."""
        self.git("tag", "v1.0.0", "HEAD")
        path = pathlib.Path("src/Chalker.Web/Changelog/changelog.json")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps({"through": "0.0.0", "entries": []}), encoding="utf-8")
        with mock.patch.object(changelog, "run", self.answering(answer)):
            build("x/y", "1.0.0")
        return sorted(entry["text"] for entry in json.loads(path.read_text(encoding="utf-8"))["entries"])

    def answering(self, answer):
        real = changelog.run
        self.calls = []

        def run(*command):
            if command[0] != "gh":
                return real(*command)
            self.calls.append(command)
            return answer

        return run

    @staticmethod
    def pull(number, body):
        return json.dumps({"number": number, "body": body}, ensure_ascii=False) + "\n"

    def test_the_history_of_the_site_leaves_out_the_lines_of_the_app_alone_and_reads_in_bulk(self):
        answer = "".join(self.pull(number, f"Changelog: Profil | {number}") for number in range(1, 5))
        self.assertEqual(["1", "3"], self.built(answer))
        self.assertEqual(1, len(self.calls))
        self.assertIn("--paginate", self.calls[0])

    def test_a_missing_or_empty_description_and_an_unanswered_pull_request_give_no_line(self):
        for first in (self.pull(1, None), self.pull(1, ""), ""):
            with self.subTest(first=first):
                self.assertEqual(["3"], self.built(first + self.pull(3, "Changelog: Profil | 3")))
                self.git("tag", "-d", "v1.0.0")
        self.assertEqual([], self.built(""))

    def test_a_line_separator_in_a_description_is_no_end_of_answer(self):
        with mock.patch.object(changelog, "run", self.answering(self.pull(7, "a\u2028b") + self.pull(8, None))):
            self.assertEqual({"7": "a\u2028b", "8": None}, descriptions("x/y"))


class Notes(unittest.TestCase):
    @staticmethod
    def entries(*texts, version="0.1.2"):
        return [{"version": version, "date": "2026-12-25", "area": "Skills", "text": text} for text in texts]

    def test_the_lines_of_the_version_alone(self):
        entries = [*self.entries("A", "B"), *self.entries("C", version="0.1.1")]
        self.assertEqual("Skills : A\nSkills : B", notes(entries, "0.1.2"))

    def test_a_version_without_a_line_says_so(self):
        self.assertEqual(NOTHING_TO_SEE, notes(self.entries("C", version="0.1.1"), "0.1.2"))

    def test_notes_that_just_fit_are_whole(self):
        # "Skills : " is 9 characters, and there are 4 line ends between 5 lines.
        texts = ["é" * 90] * 4 + ["é" * (MAX_NOTES - 4 * 99 - 4 - 9)]
        self.assertEqual(MAX_NOTES, len(notes(self.entries(*texts), "0.1.2")))
        self.assertNotIn(MORE, notes(self.entries(*texts), "0.1.2"))
        texts[-1] += "é"
        said = notes(self.entries(*texts), "0.1.2")
        self.assertLessEqual(len(said), MAX_NOTES)
        self.assertEqual([*["Skills : " + "é" * 90] * 4, MORE], said.split("\n"))


if __name__ == "__main__":
    unittest.main()
