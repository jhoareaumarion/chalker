"""Says which side of the repository a change needs built and tested in CI: the site, the app, or neither.

Usage: changes.py <base> <head>, which prints for $GITHUB_OUTPUT, each true or false:

  site    the site: its tests, its image, and on main a version of it (#483, ADR 0050);
  app     the local-first app in app/ (#1068, ADR 0066);
  csharp  the C# checks that need neither PostgreSQL nor a browser: for the site, and for the comparison cases, which
          a C# command writes and both languages check.

Documentation needs neither side: docs/ and the Markdown files at the root. The design system is the exception: the
app reads its stylesheets and assets and its components are compared with the specimens (#1157), and the site's tests
compare its assets with their copies in src/. The app also shows the changelog of the site. What is
neither documentation nor the app's nor a comparison case needs the site, the workflow included.

A pull request gives its base; a run on main gives an empty base and is compared with the newest version tag of the
site, so a change whose run was replaced and never released is still built after a documentation-only merge (ADR
0050). When the base cannot be compared (no tag, a rewritten history), every answer is true.
"""
import re
import subprocess
import sys

DESIGN = "docs/ui-design/design-system/"
ASSETS = DESIGN + "assets/"
COMPARISON = "comparison/"
FROM_THE_SITE = "app/tests/site-copy/from-the-server/"
SITE_CHANGELOG = "src/Chalker.Web/Changelog/"  # the app shows the history of the site (#1113)
APP = ("app/", "seed/", COMPARISON, DESIGN + "css/", DESIGN + "specimens/", ASSETS, SITE_CHANGELOG, ".github/")


def needs_site(paths):
    """True unless every path is documentation, the app or the comparison cases: those change nothing in the image."""
    return any(
        path.startswith(FROM_THE_SITE)  # what the site answers, which its own tests compare with it
        or (not is_documentation(path) and not path.startswith(("app/", COMPARISON)))
        for path in paths
    )


def needs_app(paths):
    return any(path.startswith(APP) for path in paths)


def needs_csharp(paths):
    return needs_site(paths) or any(path.startswith(COMPARISON) for path in paths)


def is_documentation(path):
    if path.startswith(ASSETS):
        return False
    return path.startswith("docs/") or ("/" not in path and path.endswith(".md"))


def key(version):
    return tuple(int(n) for n in version.split("."))


def newest_tag(tags=None):
    """The highest version among the tags vX.Y.Z (without the v), or None."""
    if tags is None:
        tags = subprocess.run(["git", "tag", "--list", "v*"], capture_output=True, text=True).stdout.split()
    versions = [tag[1:] for tag in tags if re.fullmatch(r"v\d+\.\d+\.\d+", tag)]
    return max(versions, key=key, default=None)


def base_of(given):
    """The base to compare with: the pull request's, or on main (no base given) the newest version tag."""
    if given:
        return given
    tag = newest_tag()
    return f"v{tag}" if tag else ""


def changed(base, head):
    """The paths that differ between two commits, or None when they cannot be compared."""
    if not base or set(base) == {"0"}:
        return None
    result = subprocess.run(["git", "diff", "--name-only", "--no-renames", base, head], capture_output=True, text=True)
    if result.returncode != 0:
        return None
    return [line for line in result.stdout.splitlines() if line]


def main(argv):
    base = base_of(argv[1])
    paths = changed(base, argv[2])
    print(f"Compared with {base or 'nothing'}: {len(paths) if paths is not None else 'unknown'} changed paths",
          file=sys.stderr)
    for name, needs in (("site", needs_site), ("app", needs_app), ("csharp", needs_csharp)):
        line = f"{name}={'true' if paths is None or needs(paths) else 'false'}"
        print(line)
        print(line, file=sys.stderr)


if __name__ == "__main__":
    main(sys.argv)
