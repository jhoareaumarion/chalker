import unittest

from project_fields import status, wanted


class WantedTests(unittest.TestCase):
    def test_reads_kind_area_and_priority(self):
        labels = ["story", "ready", "model:sonnet", "area:rep-max", "priority:high"]
        self.assertEqual({"Kind": "Story", "Area": "rep-max", "Priority": "High"}, wanted(labels))

    def test_clears_what_has_no_label(self):
        self.assertEqual({"Kind": "Bug", "Area": None, "Priority": None}, wanted(["bug", "hotfix"]))


class StatusTests(unittest.TestCase):
    def test_new_or_waiting_issues_follow_the_ready_label(self):
        self.assertEqual("Backlog", status(["story"], None))
        self.assertEqual("Ready", status(["story", "ready"], "Backlog"))
        self.assertEqual("Backlog", status(["story"], "Ready"))

    def test_leaves_a_status_already_right(self):
        self.assertIsNone(status(["story", "ready"], "Ready"))

    def test_never_touches_started_work(self):
        for current in ("In progress", "In review", "Done"):
            self.assertIsNone(status(["story", "ready"], current))


if __name__ == "__main__":
    unittest.main()
