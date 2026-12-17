"""Says whether a change needs the app built and tested in CI (#483).

A change that touches only documentation needs the design-system check alone: docs/ (the mockups, the design
system, the ADRs and the reference pages) and Markdown files at the root. The design-system assets are the
exception: the tests compare them with their copies in src/. Anything else, the workflow included, needs the app.

Usage: changes.py <base> <head>, which prints app=true or app=false for $GITHUB_OUTPUT. A pull request gives its
base; a run on main gives an empty base and is compared with the newest version tag, so a change whose run was
replaced and never released is still built after a documentation-only merge (ADR 0050). When the base cannot be
compared (no tag, a rewritten history), the answer is app=true.
"""
import re
import subprocess
import sys

ASSETS = "docs/ui-design/design-system/assets/"


def needs_app(paths):
    """True unless every path is documentation."""
    return any(not is_documentation(path) for path in paths)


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
    result = subprocess.run(["git", "diff", "--name-only", base, head], capture_output=True, text=True)
    if result.returncode != 0:
        return None
    return [line for line in result.stdout.splitlines() if line]


def main(argv):
    base = base_of(argv[1])
    print(f"Compared with {base or 'nothing'}", file=sys.stderr)
    paths = changed(base, argv[2])
    app = paths is None or needs_app(paths)
    print(f"app={'true' if app else 'false'}")
    print(f"{'Builds' if app else 'Skips'} the app: {len(paths) if paths is not None else 'unknown'} changed paths", file=sys.stderr)


if __name__ == "__main__":
    main(sys.argv)
