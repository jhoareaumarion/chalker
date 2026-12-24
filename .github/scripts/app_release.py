"""The version of the Android app a run on main publishes (#1069, ADR 0066). The site's version is release.py's.

  app_release.py version
      Run by ci.yml on main. Prints for $GITHUB_OUTPUT the version (empty for none), its version code and its update
      priority. A change to what the app ships is the next patch after the newest tag app-vX.Y.Z. To choose a minor or
      a major, raise "version" in app/package.json: the version is never below it.

      A commit already tagged keeps its version, so a run can be repeated: it never makes a second one. A run on a
      commit behind the newest tag publishes nothing.

  app_release.py signing --repo <owner/repo>
      Prints signing=true when the environment that holds the signing key exists and accepts main alone. It must be
      asked before a job names the environment: GitHub creates a missing one, open to every branch.

The update priority of Google Play is 5, for an important version, when a commit message since the previous version has
the line "App-Update: important"; 0 otherwise. The app offers the important ones only (#1072).
"""
import argparse
import json
import pathlib
import re
import subprocess
import sys

from changes import ASSETS, DESIGN, SITE_CHANGELOG, changed, key

ENVIRONMENT = "android-release"
PACKAGE = pathlib.Path(__file__).parents[2] / "app" / "package.json"
SHIPPED = ("app/", "seed/", DESIGN + "css/", ASSETS, SITE_CHANGELOG)
NOT_SHIPPED = ("app/tests/", "app/e2e/")
IMPORTANT = re.compile(r"^App-Update:[ \t]*important[ \t\r]*$", flags=re.MULTILINE | re.IGNORECASE)


def run(*command):
    return subprocess.check_output(command, text=True, encoding="utf-8")


def ships(paths):
    """Whether a change reaches the phones. None, for what cannot be compared, does."""
    return paths is None or any(path.startswith(SHIPPED) and not path.startswith(NOT_SHIPPED) for path in paths)


def next_version(newest, floor):
    """The patch after the newest version, or the version of app/package.json when it is higher."""
    if newest is None:
        return floor
    major, minor, patch = key(newest)
    return max(f"{major}.{minor}.{patch + 1}", floor, key=key)


def code(version):
    """The version code: Android and Google Play only accept a higher one. Google Play stops at 2100000000."""
    major, minor, patch = key(version)
    if major > 209 or minor > 999 or patch > 9999:
        raise SystemExit(f"{version} has no version code: at most 209.999.9999")
    return major * 10_000_000 + minor * 10_000 + patch


def priority(messages):
    return 5 if IMPORTANT.search(messages) else 0


def versions(*options):
    """The versions of the tags app-vX.Y.Z, newest first."""
    tags = run("git", "tag", "--list", "app-v*", *options).split()
    return sorted((tag[5:] for tag in tags if re.fullmatch(r"app-v\d+\.\d+\.\d+", tag)), key=key, reverse=True)


def choose(floor):
    """(version, priority) for HEAD, or (None, 0) when there is nothing to publish."""
    every = versions()
    here = versions("--points-at", "HEAD")
    before = versions("--merged", "HEAD")
    if here:
        chosen = here[0]
        before = [version for version in before if version not in here]
    elif every and every[0] not in before:
        return None, 0  # HEAD is behind the newest version, or beside it
    elif every and not ships(changed(f"app-v{every[0]}", "HEAD")):
        return None, 0
    else:
        chosen = next_version(every[0] if every else None, floor)
    if not before:
        return chosen, 0  # the first version updates nobody
    return chosen, priority(run("git", "log", "--format=%B", f"app-v{before[0]}..HEAD"))


def restricted_to_main(environment, policies):
    """Whether only runs on main can use the environment."""
    policy = (environment or {}).get("deployment_branch_policy") or {}
    return bool(policy.get("custom_branch_policies")) and \
        [(p["name"], p.get("type", "branch")) for p in policies] == [("main", "branch")]


def get(path):
    """The answer of the GitHub API, or None when there is no such thing."""
    result = subprocess.run(["gh", "api", path], capture_output=True, text=True, encoding="utf-8")
    if result.returncode != 0:
        if "HTTP 404" in result.stderr:
            return None
        raise SystemExit(f"{path}: {result.stderr.strip()}")
    return json.loads(result.stdout)


def signing(repo):
    path = f"repos/{repo}/environments/{ENVIRONMENT}"
    environment = get(path)
    if environment is None:
        return f"the environment {ENVIRONMENT} does not exist"
    if not restricted_to_main(environment, (get(f"{path}/deployment-branch-policies") or {}).get("branch_policies", [])):
        return f"the environment {ENVIRONMENT} is not limited to the branch main"
    return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["version", "signing"])
    parser.add_argument("--repo")
    args = parser.parse_args()
    if args.mode == "signing":
        problem = signing(args.repo)
        if problem:
            print(f"::warning title=The Android app is not published::No signed app: {problem}. See "
                  "docs/how-to/publish-the-android-app.md.", file=sys.stderr)
        print(f"signing={'false' if problem else 'true'}")
        return 0
    chosen, importance = choose(json.loads(PACKAGE.read_text(encoding="utf-8"))["version"])
    print(f"App: {f'version {chosen}, priority {importance}' if chosen else 'nothing to publish'}", file=sys.stderr)
    print(f"version={chosen or ''}\ncode={code(chosen) if chosen else ''}\npriority={importance}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
