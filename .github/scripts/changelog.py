"""Completes the changelog from the pull request descriptions (ADR 0033) and the minor versions (ADR 0050)."""
import argparse
import json
import pathlib
import re
import subprocess
import sys

FILE = pathlib.Path("src/Chalker.Web/Changelog/changelog.json")
PAGES = ("Accueil", "Séances", "Haltéro", "Skills", "Profil", "Application")
# The former names of pages (ADR 0063): the descriptions already merged are read at every build.
FORMER = {"PRs": "Haltéro"}
MAX_TEXT = 80


def parse(body):
    """The (area, text) pairs of a description, and the lines that are malformed."""
    body = re.sub(r"<!--.*?-->|^```.*?^```", "", body or "", flags=re.DOTALL | re.MULTILINE)
    entries, errors = [], []
    for line in re.findall(r"^Changelog:(.*)$", body, flags=re.MULTILINE):
        area, separator, text = (part.strip() for part in line.partition("|"))
        pages = [FORMER.get(page.strip(), page.strip()) for page in area.split(",")]
        if separator and len(pages) <= 2 and all(p in PAGES for p in pages) and 0 < len(text) <= MAX_TEXT:
            entries.append((", ".join(pages), text))
        else:
            errors.append("Changelog:" + line.rstrip())
    return entries, errors


def key(version):
    return tuple(int(n) for n in version.split("."))


def run(*command):
    return subprocess.check_output(command, text=True, encoding="utf-8")


def description(repo, number):
    return run("gh", "api", f"repos/{repo}/pulls/{number}", "--jq", ".body")


def versions_after(through, current):
    """(version, commit range, commit) for every version after `through`, the one being built included."""
    tags = sorted((t[1:] for t in run("git", "tag", "--list", "v*").split() if re.fullmatch(r"v\d+\.\d+\.\d+", t)), key=key)
    previous = None
    for version in tags:
        if key(version) > key(through):
            yield version, f"v{previous}..v{version}" if previous else f"v{version}", f"v{version}"
        previous = version
    if previous and current not in tags:
        yield current, f"v{previous}..HEAD", "HEAD"


MILESTONE = re.compile(r"^Milestones: #\d+(?: \| (.+))?$", flags=re.MULTILINE)


def minor_title(message):
    """The French titles of the milestones a tag message names, joined, or None when none has a title."""
    titles = [title.strip() for title in MILESTONE.findall(message) if title.strip()]
    return " \u00b7 ".join(titles) or None


def minors(tags, current=None):
    """The minor versions, oldest first: those with an annotated tag naming milestones.

    tags: (version, date, message) of every version tag, the message empty for a lightweight tag.
    current: the (version, date, message) being built, whose tag does not exist yet.
    """
    found = [t for t in [*tags, current] if t and MILESTONE.search(t[2])]
    found = {version: (date, message) for version, date, message in found}
    return [{"version": version, "date": found[version][0], "title": minor_title(found[version][1])}
            for version in sorted(found, key=key)]


def version_tags():
    """(version, date, message) of every version tag; the date is the one of the tagged commit."""
    out = run("git", "for-each-ref", "refs/tags/v*",
              "--format=%(refname:short)%00%(objecttype)%00%(*committerdate:short)%00%(contents)%00%01").split("\x01")
    tags = []
    for record in out:
        fields = record.strip("\n").split("\0")
        if len(fields) >= 4 and re.fullmatch(r"v\d+\.\d+\.\d+", fields[0]) and fields[1] == "tag":
            tags.append((fields[0][1:], fields[2], fields[3]))
    return tags


def build(repo, current, message=""):
    changelog = json.loads(FILE.read_text(encoding="utf-8"))
    head = (current, run("git", "log", "-1", "--format=%cs", "HEAD").strip(), message) if message else None
    changelog["minors"] = minors(version_tags(), head)
    written = {entry["version"] for entry in changelog["entries"]}
    for version, commits, commit in versions_after(changelog["through"], current):
        if version in written:
            continue
        date = run("git", "log", "-1", "--format=%cs", commit).strip()
        for number in re.findall(r"^Merge pull request #(\d+) ", run("git", "log", "--format=%s", commits), flags=re.MULTILINE):
            entries, errors = parse(description(repo, number))
            for error in errors:
                print(f"::warning::Pull request #{number}, line skipped: {error}")
            for area, text in entries:
                print(f"{version}  {area} | {text}")
                changelog["entries"].append({"version": version, "date": date, "area": area, "text": text})
    FILE.write_text(json.dumps(changelog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def check(repo, number):
    entries, errors = parse(description(repo, number))
    for area, text in entries:
        print(f"{area} | {text}")
    for error in errors:
        print(f"::error::Expected 'Changelog: <page>[, <page>] | <text, {MAX_TEXT} characters at most>' "
              f"with pages among {', '.join(PAGES)}. Got: {error}")
    return 1 if errors else 0


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["build", "check"])
    parser.add_argument("--repo", required=True)
    parser.add_argument("--version")
    parser.add_argument("--message", default="", help="the tag message of the version being built (a minor)")
    parser.add_argument("--pr")
    args = parser.parse_args()
    if args.mode == "check":
        return check(args.repo, args.pr)
    build(args.repo, args.version, args.message)
    return 0


if __name__ == "__main__":
    sys.exit(main())
