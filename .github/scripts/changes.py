"""Says whether a change needs the app built and tested in CI (#483).

A change that touches only documentation needs the design-system check alone: docs/ (the mockups, the design
system, the ADRs and the reference pages) and Markdown files at the root. The design-system assets are the
exception: the tests compare them with their copies in src/. Anything else, the workflow included, needs the app.

Usage: changes.py <base> <head>, which prints app=true or app=false for $GITHUB_OUTPUT. When the base cannot be
compared (the first push of a branch, a rewritten history), the answer is app=true.
"""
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


def changed(base, head):
    """The paths that differ between two commits, or None when they cannot be compared."""
    if not base or set(base) == {"0"}:
        return None
    result = subprocess.run(["git", "diff", "--name-only", base, head], capture_output=True, text=True)
    if result.returncode != 0:
        return None
    return [line for line in result.stdout.splitlines() if line]


def main(argv):
    paths = changed(argv[1], argv[2])
    app = paths is None or needs_app(paths)
    print(f"app={'true' if app else 'false'}")
    print(f"{'Builds' if app else 'Skips'} the app: {len(paths) if paths is not None else 'unknown'} changed paths", file=sys.stderr)


if __name__ == "__main__":
    main(sys.argv)
