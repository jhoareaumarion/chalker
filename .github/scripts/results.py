"""The verdict of the required check `test` (ci.yml): passes only when every job that had to run did, and passed.

GitHub counts a skipped check as passed, so a job skipped by mistake, or because the one before it failed, must not
look like a success. A side is skipped only when `changes` said that it is not concerned.

Usage: results.py, with the `needs` context of the job as JSON in NEEDS.
"""
import json
import os
import sys


def problems(needs):
    """One line per job whose result is not the expected one."""
    outputs = needs["changes"].get("outputs", {})
    expected = {
        "changes": "success",
        "checks": "success",
        "site-tests": "skipped" if outputs.get("site") == "false" else "success",
        "app-tests": "skipped" if outputs.get("app") == "false" else "success",
        "app-android": "skipped" if outputs.get("app") == "false" else "success",
    }
    return [f"{job}: {needs[job]['result']}, expected {result}"
            for job, result in expected.items() if needs[job]["result"] != result]


def main():
    needs = json.loads(os.environ["NEEDS"])
    for job, value in needs.items():
        print(f"{job}: {value['result']}")
    found = problems(needs)
    for line in found:
        print(f"::error::{line}")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main())
