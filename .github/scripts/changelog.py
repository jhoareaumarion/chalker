"""Completes the changelog from the pull request descriptions (ADR 0033)."""
import argparse
import json
import pathlib
import re
import subprocess
import sys

FILE = pathlib.Path("src/Chalker.Web/Changelog/changelog.json")
PAGES = ("Accueil", "Séances", "PRs", "Skills", "Profil", "Application")
MAX_TEXT = 80


def parse(body):
    """The (area, text) pairs of a description, and the lines that are malformed."""
    body = re.sub(r"<!--.*?-->|^```.*?^```", "", body or "", flags=re.DOTALL | re.MULTILINE)
    entries, errors = [], []
    for line in re.findall(r"^Changelog:(.*)$", body, flags=re.MULTILINE):
        area, separator, text = (part.strip() for part in line.partition("|"))
        pages = [page.strip() for page in area.split(",")]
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


def build(repo, current):
    changelog = json.loads(FILE.read_text(encoding="utf-8"))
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
    parser.add_argument("--pr")
    args = parser.parse_args()
    if args.mode == "check":
        return check(args.repo, args.pr)
    build(args.repo, args.version)
    return 0


if __name__ == "__main__":
    sys.exit(main())
