"""The version a run on main releases, and the milestones it closes (ADR 0050).

Every merge to main is a patch, computed by GitVersion; a completed milestone is the next minor version.

  release.py close --repo <owner/repo> --milestone <number>
      Run by milestones.yml when an issue closes or leaves a milestone, or a milestone closes. Closes the milestone
      when it is open, has no open issue and at least one closed issue; then, if the milestone is closed, dispatches
      CI on main, which releases it, unless the milestone is the app's.

  release.py version --repo <owner/repo> --gitversion <X.Y.Z> --site <true|false>
      Run by ci.yml on main, pushed or dispatched. Prints for $GITHUB_OUTPUT the version to release (empty for
      none) and the message of its tag (empty for a patch, which gets a lightweight tag).

A milestone is released once its number is in the message of a version tag: "Milestones: #<number> | <title>",
one line per milestone. The title is the "Changelog: <title>" line of the milestone description.

A milestone of the app, with a line "Releases: app" in its description, never makes a version of the site.
"""
import argparse
import json
import re
import subprocess
import sys

from changes import key, newest_tag

# Milestones closed up to this time are history: they make no minor version (ADR 0050, its acceptance).
CUTOFF = "2026-12-17T08:30:00Z"
MAX_TITLE = 80
RELEASED = re.compile(r"^Milestones: #(\d+)\b", flags=re.MULTILINE)


def run(*command):
    return subprocess.check_output(command, text=True, encoding="utf-8")


def releases_app(milestone):
    """Whether the milestone is the app's: a "Releases: app" line in its description."""
    return re.search(r"^Releases:[ \t]*app[ \t\r]*$", milestone.get("description") or "", flags=re.MULTILINE) is not None


def plan(milestone):
    """(close it, dispatch CI) for the milestone of an event; None when the event has no milestone."""
    if milestone is None:
        return False, False
    completes = milestone["state"] == "open" and milestone["open_issues"] == 0 and milestone["closed_issues"] > 0
    return completes, not releases_app(milestone) and (completes or milestone["state"] == "closed")


def released(messages):
    """The milestone numbers named in the messages of the version tags."""
    return {int(number) for message in messages for number in RELEASED.findall(message)}


def to_release(milestones, released_numbers):
    """The closed milestones of the site not released yet, with a closed issue, closed after the cutoff, in closing
    order."""
    pending = [m for m in milestones
               if m["state"] == "closed" and m["closed_issues"] > 0 and m["closed_at"] > CUTOFF
               and m["number"] not in released_numbers and not releases_app(m)]
    return sorted(pending, key=lambda m: m["closed_at"])


def title(description):
    """The French title of a milestone: its "Changelog:" line, or None when missing or too long."""
    match = re.search(r"^Changelog:(.*)$", description or "", flags=re.MULTILINE)
    text = match.group(1).strip() if match else ""
    return text if 0 < len(text) <= MAX_TITLE else None


def message(milestones):
    lines = []
    for milestone in milestones:
        text = title(milestone.get("description"))
        if text is None:
            print(f"::warning::Milestone #{milestone['number']} has no 'Changelog: <title, {MAX_TITLE} characters "
                  f"at most>' line: the version shows its number alone.", file=sys.stderr)
        lines.append(f"Milestones: #{milestone['number']}" + (f" | {text}" if text else ""))
    return "\n".join(lines)


def version(newest, gitversion, position, site, milestones):
    """The version to release, or None.

    newest: the newest version tag (X.Y.Z), gitversion: GitVersion's patch or major, position: where the commit
    stands to the newest tag (behind, at or ahead), site: whether the commits since that tag need the site built.
    """
    if position == "behind":
        return None
    if milestones:
        if newest is None or key(gitversion)[0] > key(newest)[0]:
            return gitversion
        major, minor, _ = key(newest)
        return f"{major}.{minor + 1}.0"
    if position == "at" or not site:
        return None
    return gitversion


def position(tag):
    """Where HEAD stands to a tag: behind, at or ahead."""
    if tag is None:
        return "ahead"
    head, tagged = run("git", "rev-parse", "HEAD", f"v{tag}^{{commit}}").split()
    if head == tagged:
        return "at"
    behind = subprocess.run(["git", "merge-base", "--is-ancestor", "HEAD", f"v{tag}"]).returncode == 0
    return "behind" if behind else "ahead"


def tag_messages():
    """The messages of the annotated version tags (a lightweight tag has none)."""
    parts = run("git", "for-each-ref", "refs/tags/v*", "--format=%(objecttype)%00%(contents)%00").split("\0")
    return [message for kind, message in zip(parts[0::2], parts[1::2]) if kind.strip() == "tag"]


def milestones_closed(repo):
    out = run("gh", "api", "--paginate", f"repos/{repo}/milestones?state=closed&per_page=100", "--jq", ".[]")
    return [json.loads(line) for line in out.splitlines() if line]


def output(name, value):
    print(f"{name}<<EOF\n{value}\nEOF")


def release(repo, gitversion, site):
    newest = newest_tag()
    pending = to_release(milestones_closed(repo), released(tag_messages()))
    where = position(newest)
    chosen = version(newest, gitversion, where, site, pending)
    names = ", ".join(f"#{m['number']} {m['title']}" for m in pending) or "none"
    print(f"Newest tag v{newest}, commit {where}, GitVersion {gitversion}, site {site}, milestones {names}: "
          f"{'releases ' + chosen if chosen else 'releases nothing'}", file=sys.stderr)
    output("version", chosen or "")
    output("message", message(pending) if chosen else "")


def close(repo, number):
    if not number:
        print("The event has no milestone.", file=sys.stderr)
        return
    milestone = json.loads(run("gh", "api", f"repos/{repo}/milestones/{number}"))
    closes, dispatches = plan(milestone)
    if closes:
        run("gh", "api", "--method", "PATCH", f"repos/{repo}/milestones/{number}", "-f", "state=closed", "--silent")
        print(f"Closed milestone #{number} {milestone['title']}: no open issue left.", file=sys.stderr)
    if releases_app(milestone):
        print(f"Milestone #{number} releases the app: no version of the site.", file=sys.stderr)
    elif dispatches:
        run("gh", "workflow", "run", "ci.yml", "--repo", repo, "--ref", "main")
        print(f"Milestone #{number} is closed: CI dispatched on main to release it.", file=sys.stderr)
    else:
        print(f"Milestone #{number} is open with {milestone['open_issues']} open issues.", file=sys.stderr)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["close", "version"])
    parser.add_argument("--repo", required=True)
    parser.add_argument("--milestone")
    parser.add_argument("--gitversion")
    parser.add_argument("--site", choices=["true", "false"])
    args = parser.parse_args()
    if args.mode == "close":
        close(args.repo, args.milestone)
    else:
        release(args.repo, args.gitversion, args.site == "true")
    return 0


if __name__ == "__main__":
    sys.exit(main())
