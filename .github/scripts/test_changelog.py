import unittest

from changelog import minors, parse, version_tags, versions_after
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


if __name__ == "__main__":
    unittest.main()
