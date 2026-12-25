"""Completes the changelog from the pull request descriptions (ADR 0033) and the minor versions (ADR 0050).

  build  the file of the site, before its image is built. A pull request that changes the app alone is left out: the
         app is not offered to athletes yet (#1225).
  app    what the app shows, before it is built for a release (#1113): its own versions, tagged app-vX.Y.Z, then the
         history of the site as build writes it. The files a pull request changes say whom its line is for: it is the
         app's when they include something the app ships (app_release.py), and the site's unless they include app/ and
         nothing the site is made of.
  notes  what Google Play says of a version of the app (#1274), out of the file that app has written.
  check  the lines of one pull request.
"""
import argparse
import json
import pathlib
import re
import subprocess
import sys

import app_release
from changes import DESIGN, newest_tag

FILE = pathlib.Path("src/Chalker.Web/Changelog/changelog.json")
APP_FILE = pathlib.Path("app/src/changelog/built.json")
# What the site is made of, for athletes: its sources, and what it shares with the app.
OF_THE_SITE = ("src/", "seed/", DESIGN)
PAGES = ("Accueil", "Séances", "Haltéro", "Skills", "Profil", "Application")
# The former names of pages (ADR 0063): the descriptions already merged are read at every build.
FORMER = {"PRs": "Haltéro"}
MAX_TEXT = 80
# The limit of Google Play for the notes of a release, in one language.
MAX_NOTES = 500
MORE = "Et d'autres changements dans Nouveautés"
NOTHING_TO_SEE = "Corrections et améliorations techniques"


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


MERGE = re.compile(r"^Merge pull request #(\d+) ")


def merges(commits):
    """(number, commit) of every pull request merged in a range."""
    found = []
    for line in run("git", "log", "--format=%H %s", commits).splitlines():
        commit, _, subject = line.partition(" ")
        match = MERGE.match(subject)
        if match:
            found.append((match.group(1), commit))
    return found


def files(commit):
    """The paths a merged pull request changed."""
    return run("git", "diff", "--name-only", "--no-renames", f"{commit}^1", commit).splitlines()


def of_the_app_alone(paths):
    return any(p.startswith("app/") for p in paths) and not any(p.startswith(OF_THE_SITE) for p in paths)


def date_of(commit):
    return run("git", "log", "-1", "--format=%cs", commit).strip()


def lines(number, body, version, date):
    """The entries of one pull request; its malformed lines are skipped with a warning."""
    entries, errors = parse(body)
    for error in errors:
        print(f"::warning::Pull request #{number}, line skipped: {error}")
    for area, text in entries:
        print(f"{version}  {area} | {text}")
    return [{"version": version, "date": date, "area": area, "text": text} for area, text in entries]


def site_history(current, head, description_of):
    """The file of the site, completed up to `current`. head: what is being built, for its minor, or None."""
    changelog = json.loads(FILE.read_text(encoding="utf-8"))
    changelog["minors"] = minors(version_tags(), head)
    written = {entry["version"] for entry in changelog["entries"]}
    for version, commits, commit in versions_after(changelog["through"], current):
        if version in written:
            continue
        date = date_of(commit)
        for number, merge in merges(commits):
            if not of_the_app_alone(files(merge)):
                changelog["entries"] += lines(number, description_of(number), version, date)
    return changelog


def build(repo, current, message=""):
    head = (current, date_of("HEAD"), message) if message else None
    changelog = site_history(current, head, descriptions(repo).get)
    FILE.write_text(json.dumps(changelog, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def descriptions(repo):
    """The description of every closed pull request, by number. A hundred a call: one call each would take most of the
    calls an hour that GitHub gives a workflow. A pull request that is not in the answer has no line."""
    out = run("gh", "api", "--paginate", f"repos/{repo}/pulls?state=closed&per_page=100",
              "--jq", ".[] | {number, body}")
    return {str(pull["number"]): pull["body"] for pull in map(json.loads, filter(None, out.split("\n")))}


def app_versions(current, description_of):
    """The entries of each version of the app up to `current`, the one being built; newest first."""
    # The pull requests from before the app existed are none of its versions, though some changed what it ships now.
    start = run("git", "log", "--diff-filter=A", "--format=%H", "--", "app/package.json").split()[-1]
    tagged = [v for v in reversed(app_release.versions("--merged", "HEAD")) if key(v) < key(current)]
    found, previous = [], f"{start}^"
    for version, commit in [*((v, f"app-v{v}") for v in tagged), (current, "HEAD")]:
        # A run repeated on a commit already tagged builds that version again.
        if commit == "HEAD" and current in app_release.versions():
            commit = f"app-v{current}"
        date = date_of(commit)
        for number, merge in merges(f"{previous}..{commit}"):
            if app_release.ships(files(merge)):
                found += lines(number, description_of(number), version, date)
        previous = commit
    return sorted(found, key=lambda entry: key(entry["version"]), reverse=True)


def build_app(repo, current):
    body = descriptions(repo).get
    latest = newest_tag()
    built = {
        "installed": current,
        "versions": app_versions(current, body),
        "site": site_history(latest, None, body) if latest else None,
    }
    APP_FILE.write_text(json.dumps(built, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def notes(entries, version):
    """The notes of a version for Google Play: its lines, as many whole ones as fit."""
    said = [f"{entry['area']} : {entry['text']}" for entry in entries if entry["version"] == version]
    kept = said
    while len("\n".join(kept)) > MAX_NOTES:
        said = said[:-1]
        kept = [*said, MORE]
    return "\n".join(kept) or NOTHING_TO_SEE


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
    parser.add_argument("mode", choices=["build", "app", "notes", "check"])
    parser.add_argument("--repo", required=True)
    parser.add_argument("--version")
    parser.add_argument("--message", default="", help="the tag message of the version being built (a minor)")
    parser.add_argument("--pr")
    args = parser.parse_args()
    if args.mode == "check":
        return check(args.repo, args.pr)
    if args.mode == "app":
        build_app(args.repo, args.version)
        return 0
    if args.mode == "notes":
        print(notes(json.loads(APP_FILE.read_text(encoding="utf-8"))["versions"], args.version))
        return 0
    build(args.repo, args.version, args.message)
    return 0


if __name__ == "__main__":
    sys.exit(main())
