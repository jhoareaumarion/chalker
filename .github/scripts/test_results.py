import unittest

from results import problems


def needs(site, app, changes="success", checks="success", site_tests="success", app_tests="success",
          app_android=None):
    return {
        "changes": {"result": changes, "outputs": {"site": site, "app": app} if changes == "success" else {}},
        "checks": {"result": checks, "outputs": {}},
        "site-tests": {"result": site_tests, "outputs": {}},
        "app-tests": {"result": app_tests, "outputs": {}},
        "app-android": {"result": app_android or app_tests, "outputs": {}},
    }


class Problems(unittest.TestCase):
    def test_a_side_that_is_not_concerned_may_be_skipped(self):
        self.assertEqual([], problems(needs("true", "true")))
        self.assertEqual([], problems(needs("false", "true", site_tests="skipped")))
        self.assertEqual([], problems(needs("true", "false", app_tests="skipped")))
        self.assertEqual([], problems(needs("false", "false", site_tests="skipped", app_tests="skipped")))

    def test_a_failed_or_cancelled_side_fails(self):
        for result in ("failure", "cancelled"):
            self.assertEqual(1, len(problems(needs("true", "true", site_tests=result))))
            self.assertEqual(2, len(problems(needs("false", "true", site_tests="skipped", app_tests=result))))

    def test_an_app_whose_tests_pass_but_that_does_not_build_for_android_fails(self):
        for result in ("failure", "cancelled", "skipped"):
            self.assertEqual(1, len(problems(needs("false", "true", site_tests="skipped", app_android=result))))

    def test_a_side_that_is_concerned_and_was_skipped_fails(self):
        self.assertEqual(1, len(problems(needs("true", "false", site_tests="skipped", app_tests="skipped"))))
        self.assertEqual(2, len(problems(needs("true", "true", app_tests="skipped"))))

    def test_the_checks_are_never_optional(self):
        for result in ("failure", "skipped"):
            self.assertEqual(1, len(problems(needs("false", "false", checks=result, site_tests="skipped", app_tests="skipped"))))

    def test_when_changes_fails_and_skips_the_others_everything_is_missing(self):
        self.assertEqual(5, len(problems(needs(None, None, changes="failure", checks="skipped",
                                               site_tests="skipped", app_tests="skipped"))))


if __name__ == "__main__":
    unittest.main()
