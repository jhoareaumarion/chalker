import unittest

from changelog import parse


class ParseTests(unittest.TestCase):
    def test_reads_each_line(self):
        body = "Text\r\n\r\nChangelog: Séances | Correction du calendrier\r\nChangelog: PRs, Skills | Hors ligne\r\n"
        self.assertEqual(([("Séances", "Correction du calendrier"), ("PRs, Skills", "Hors ligne")], []), parse(body))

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


if __name__ == "__main__":
    unittest.main()
