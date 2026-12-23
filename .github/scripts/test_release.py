import contextlib
import io
import unittest

from changes import newest_tag
from release import CUTOFF, message, plan, position, released, tag_messages, title, to_release, version
from test_changes import GitRepository


def milestone(number, state="closed", open_issues=0, closed_issues=3, closed_at="2026-12-20T10:00:00Z", description=""):
    return {"number": number, "title": f"M{number}", "state": state, "open_issues": open_issues,
            "closed_issues": closed_issues, "closed_at": closed_at if state == "closed" else None,
            "description": description}


class Plan(unittest.TestCase):
    """What milestones.yml does with the milestone of an event: (close it, dispatch CI)."""

    def test_the_last_issue_closed_closes_the_milestone_and_dispatches(self):
        self.assertEqual((True, True), plan(milestone(28, state="open")))

    def test_an_issue_closed_with_others_open_does_nothing(self):
        self.assertEqual((False, False), plan(milestone(28, state="open", open_issues=2)))

    def test_demilestoned_leaving_only_closed_issues_closes_it(self):
        # The issue that left is no longer counted: the milestone is complete.
        self.assertEqual((True, True), plan(milestone(28, state="open", open_issues=0, closed_issues=4)))

    def test_demilestoned_leaving_no_issue_does_nothing(self):
        self.assertEqual((False, False), plan(milestone(28, state="open", open_issues=0, closed_issues=0)))

    def test_a_milestone_closed_by_hand_dispatches(self):
        self.assertEqual((False, True), plan(milestone(28, open_issues=2)))

    def test_a_milestone_of_the_app_closes_and_dispatches_nothing(self):
        app = "The new app.\r\n\r\nReleases: app\r\n"
        self.assertEqual((True, False), plan(milestone(54, state="open", description=app)))
        self.assertEqual((False, False), plan(milestone(54, description=app)))

    def test_an_issue_in_no_milestone_does_nothing(self):
        self.assertEqual((False, False), plan(None))


class ToRelease(unittest.TestCase):
    def test_two_milestones_in_one_run_in_closing_order(self):
        pending = to_release([milestone(30, closed_at="2026-12-21T09:00:00Z"),
                              milestone(29, closed_at="2026-12-20T09:00:00Z")], set())
        self.assertEqual([29, 30], [m["number"] for m in pending])

    def test_a_milestone_of_the_app_makes_no_version_of_the_site(self):
        pending = to_release([milestone(54, description="Releases: app\nChangelog: Application"),
                              milestone(48, description="Changelog: Vid\u00e9os")], set())
        self.assertEqual([48], [m["number"] for m in pending])

    def test_only_a_line_of_its_own_marks_a_milestone_of_the_app(self):
        descriptions = ["Add the line `Releases: app`.", "Releases:\napp", "Releases: application"]
        milestones = [milestone(n, description=d) for n, d in enumerate(descriptions)]
        self.assertEqual(3, len(to_release(milestones, set())))

    def test_a_released_milestone_reopened_and_closed_again_is_not_released_again(self):
        self.assertEqual([], to_release([milestone(28, closed_at="2026-12-22T09:00:00Z")], {28}))

    def test_a_reopened_milestone_waits_until_it_closes(self):
        self.assertEqual([], to_release([milestone(28, state="open", open_issues=1)], set()))

    def test_the_milestones_closed_before_this_adr_are_history(self):
        self.assertEqual([], to_release([milestone(14, closed_at="2026-12-17T08:09:41Z"),
                                         milestone(18, closed_at="2026-12-16T19:01:53Z")], set()))
        self.assertLess("2026-12-17T08:09:44Z", CUTOFF)  # M21, the last one closed

    def test_a_milestone_with_no_closed_issue_makes_nothing(self):
        self.assertEqual([], to_release([milestone(28, closed_issues=0)], set()))


class Released(unittest.TestCase):
    def test_reads_every_milestone_of_every_tag(self):
        messages = ["Milestones: #27 | Plus de benchmarks", "Milestones: #28 | Versions par livraison\nMilestones: #29", ""]
        self.assertEqual({27, 28, 29}, released(messages))


class Title(unittest.TestCase):
    def test_is_the_changelog_line_of_the_description(self):
        self.assertEqual("Versions par livraison",
                         title("Versions follow milestones.\r\n\r\nBuild order:\n1. #655\n\nChangelog: Versions par livraison\n"))

    def test_is_none_when_missing_empty_or_too_long(self):
        self.assertIsNone(title(None))
        self.assertIsNone(title("Changelog: "))
        self.assertIsNone(title("Changelog: " + "x" * 81))


class Message(unittest.TestCase):
    def test_names_each_milestone_with_its_title_one_line_each(self):
        milestones = [milestone(29, description="Changelog: Plus de benchmarks"), milestone(30)]
        with contextlib.redirect_stderr(io.StringIO()) as err:
            self.assertEqual("Milestones: #29 | Plus de benchmarks\nMilestones: #30", message(milestones))
        self.assertIn("::warning::Milestone #30", err.getvalue())


class Version(unittest.TestCase):
    def test_a_merge_is_gitversions_patch(self):
        self.assertEqual("0.129.1", version("0.129.0", "0.129.1", "ahead", True, []))

    def test_a_documentation_merge_releases_nothing(self):
        self.assertIsNone(version("0.129.0", "0.129.1", "ahead", False, []))

    def test_a_completed_milestone_is_the_next_minor(self):
        self.assertEqual("0.130.0", version("0.129.3", "0.129.4", "ahead", True, [milestone(28)]))

    def test_a_minor_is_released_with_nothing_changed_since_the_last_patch(self):
        self.assertEqual("0.130.0", version("0.129.3", "0.129.3", "at", False, [milestone(28)]))

    def test_a_minor_after_a_documentation_merge_is_released(self):
        self.assertEqual("0.130.0", version("0.129.3", "0.129.4", "ahead", False, [milestone(28)]))

    def test_a_pending_major_carries_the_milestones(self):
        self.assertEqual("1.0.0", version("0.129.3", "1.0.0", "ahead", True, [milestone(28)]))

    def test_a_run_at_the_newest_tag_with_nothing_to_release_releases_nothing(self):
        self.assertIsNone(version("0.129.3", "0.129.3", "at", True, []))

    def test_a_run_behind_the_newest_tag_releases_nothing_at_all(self):
        self.assertIsNone(version("0.130.0", "0.129.3", "behind", True, [milestone(28)]))
        self.assertIsNone(version("0.130.0", "0.129.3", "behind", True, []))

    def test_a_run_replacing_a_dispatched_one_releases_its_milestone(self):
        # The dispatched run for M28 was replaced in the queue by the run of a later merge: that run releases both.
        self.assertEqual("0.130.0", version("0.129.3", "0.129.4", "ahead", True, [milestone(28)]))


class InGit(GitRepository):
    def test_position_and_the_messages_of_the_annotated_tags(self):
        self.commit("src/A.cs")
        self.git("tag", "v0.129.0")
        self.git("tag", "-a", "v0.130.0", "-m", "Milestones: #28 | Versions par livraison\nMilestones: #29")
        self.assertEqual("at", position("0.130.0"))
        self.commit("src/B.cs")
        self.assertEqual("ahead", position("0.130.0"))
        self.git("tag", "v0.130.1")
        self.git("checkout", "-q", "HEAD~1")
        self.assertEqual("behind", position("0.130.1"))
        self.assertEqual({28, 29}, released(tag_messages()))

    def test_the_tags_of_the_app_are_ignored(self):
        self.commit("src/A.cs")
        self.git("tag", "v0.129.0")
        self.git("tag", "app-v9.0.0")
        self.git("tag", "-a", "app-v9.1.0", "-m", "Milestones: #54")
        self.assertEqual("0.129.0", newest_tag())
        self.assertEqual(set(), released(tag_messages()))


if __name__ == "__main__":
    unittest.main()
