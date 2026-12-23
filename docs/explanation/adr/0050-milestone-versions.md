# 0050. Every merge to main is a patch; a completed milestone is the next minor version, tagged, built and deployed by CI

- Status: accepted by the owner on 2026-12-17, with these answers: a minor's French title is the `Changelog:` line of the milestone description; a milestone completes when its epic, last, is closed; the five complete milestones (M12, M14, M15, M19, M21) were closed before #656 ships and stay history; amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-17
- Issues: #655, for #656, #657 and #658 (epic #654)
- Amended: 2026-12-18 by the owner, a major may also be their choice (section 7, #727)
- Amended: 2026-12-23, a milestone with a line `Releases: app` in its description closes as the others but never makes a version of the site (#1058)
- Amends: [0033](0033-changelog-from-pull-requests.md) (the changelog is grouped by minor version) and the versioning convention of `CLAUDE.md`

## Context

Every push to `main` is a version: CI computes it with GitVersion (`GitVersion.yml`), builds the image with that number and the changelog of ADR 0033 inside it, tags the commit `vX.Y.Z` and asks homelab-kubernetes-apps to deploy it (`bump-chalker.yml`). A `feat` commit bumps the minor, so the minor counts stories: v0.128 on 2026-12-17, and a changelog of dozens of versions nobody tells apart. `CLAUDE.md` already says "a milestone is one version"; the numbers do not follow it.

The owner decided on 2026-12-17 (#654): every merge to `main` is a patch, deployed at once as today; a completed milestone makes the next minor version; a breaking change still makes a major. Milestones keep running in parallel, with no release train: a minor version is the state of `main` when a milestone completes, so it may hold merged work of other milestones in progress.

Facts this design has to live with:

- Milestones are closed by hand today (the owner or an agent, through the API). Five milestones have no open issue and are still open (M12, M14, M15, M19, M21).
- An epic is an issue of its milestone, closed by hand when its scope has shipped.
- Events caused by `GITHUB_TOKEN` start no workflow, except `workflow_dispatch` and `repository_dispatch`.
- The `changes` job skips image, tag and deploy when the push changes documentation only, and compares the push with `github.event.before`, the previous push. Runs on `main` queue in one concurrency group, which holds one pending run: a newer run replaces the pending one. When a code merge's run is replaced and the next merge is documentation only, the code change is compared with nothing, so it is neither tagged nor deployed until the next code merge (the run of #648 was cancelled on 2026-12-17; #620 had the same fate earlier).

## Decision

### 1. GitVersion: every merge a patch, a breaking change a major

- `main` keeps the `Patch` increment of GitHubFlow; commit-message incrementing stays enabled for the major alone.
- `major-version-bump-message` is unchanged (`!` or `BREAKING CHANGE`). `minor-version-bump-message` becomes a pattern that matches nothing (`(?!)`): GitVersion has no switch to turn off the minor alone, and its default (`+semver: minor`) would let a commit make a minor outside a milestone. `patch-version-bump-message` no longer matters and is removed.
- The Conventional Commit types stay: they describe the change, and `!` or `BREAKING CHANGE` still makes a major. `feat` no longer bumps anything.
- GitVersion never computes a minor. The release step computes it (section 3).

### 2. What makes a minor: a milestone closed, by hand or when its last issue closes

- A small workflow, `milestones.yml`, runs on `issues: [closed, demilestoned]` and `milestone: [closed]`.
  - On an issue event, it reads the milestone of the event (for `demilestoned`, the milestone the issue left). When that milestone is open, has no open issue and at least one closed issue, it closes it.
  - In every case where a milestone is now closed, it dispatches CI on `main` (`gh workflow run ci.yml --ref main`).
- It runs with `GITHUB_TOKEN` (`issues: write` to close the milestone, `actions: write` to dispatch). Closing the milestone with that token starts no workflow, which is why the same job dispatches CI itself; a dispatch is the documented exception to the rule. No new secret.
- The epic counts as an issue of its milestone: the milestone completes when the epic is closed too. Whoever closes the last story closes the epic when its scope has shipped, as today.
- Closing a milestone by hand stays possible, with issues still open (the owner drops the rest): the milestone is complete when it is closed.

Rejected: closing milestones by hand only. It is what lets five finished milestones stay open today, and every minor would wait for someone to remember.

### 3. How the minor is built and deployed: CI dispatched on `main`, a new image

- `ci.yml` gains `workflow_dispatch`. A run on `main`, pushed or dispatched, starts with a release step (a script beside `changelog.py`, unit tested) that decides the version:
  1. The milestones to release: the closed milestones with at least one closed issue, closed after the date this ADR takes effect (a constant of the script), and named in no version tag.
  2. If there are some, the version is the next minor of the newest version tag (`X.Y+1.0`), or GitVersion's major when the commits since that tag hold a breaking change: the major carries the milestones too.
  3. Otherwise the version is GitVersion's patch or major.
  4. A run whose commit is already in the newest version tag, with no milestone to release, releases nothing. A run whose commit is behind the newest tag releases nothing at all, so a late run never deploys an older version.
- A minor always builds, tests, tags and deploys, even with no code change since the last patch: its image differs by its version and its changelog. The deploy job is unchanged; the pod runs the minor's image, the same code as the patch before it.
- The tag of a minor is annotated: its message names the milestones and the changelog title of each (section 5): `Milestones: #27 | Plus de benchmarks`. The tag is the record that a milestone is released; nothing else is stored. The minor tag may sit on a commit that already has a patch tag; the next merge counts its patch from the highest of them. #656 checks this with GitVersion in a test repository, as the GitVersion documentation does not say which tag of a commit wins.

Rejected:

- Retagging the patch image as the minor: the image would report the patch number and a changelog without its milestone (ADR 0033 puts both in the image).
- A workflow on the tag push: a tag pushed with `GITHUB_TOKEN` starts no workflow, and it needs a personal token for nothing a dispatch does not do.
- The next merge after the close becomes the minor: no new build, but the version arrives late, holds an unrelated change, and never comes when nothing is merged.

### 4. Edge cases

- **Two milestones on one commit**, or closed before CI runs: one minor version names both, in the order they were closed. Two minor numbers on one commit would give one of them no image and no changes.
- **A milestone reopened**: once named in a tag, it never makes another minor; what it ships later is a patch, and a new delivery is a new milestone. Reopened before CI released it, it is open again and makes nothing until it closes.
- **An issue moved out of a milestone**: the milestone may now be complete; `demilestoned` closes it as above. An issue moved into a closed milestone changes nothing.
- **An issue in no milestone**, a hotfix or a Renovate update: a patch, deployed at once, as every merge.
- **A run replaced in the queue**: every run on `main` releases everything not yet released, so a dispatched or pushed run that is replaced is covered by the one that replaces it.
- **The run of 2026-12-17**: `changes` compares a run on `main` with the newest version tag, not with the previous push. A docs-only merge after a code change that was never released builds and deploys it; `changelog.py` and GitVersion already count from the last tag. A pull request still compares with its base.

### 5. The changelog grouped by minor version

- A minor version is shown under a French title, as every interface text: milestone titles are English. The milestone's description holds one line `Changelog: <title>`, French, at most 80 characters, checked as a pull request's (ADR 0033). The release step copies it into the tag; a milestone without it is shown by its number alone, with a warning in the run.
- `changelog.py build` reads the annotated tags and writes `changelog.json` with a list of minor versions beside the entries: version, date, title. Nothing is committed back, as in ADR 0033: the tags are the history.
- The page shows, newest first:
  - the versions since the latest minor, under a heading of their own (work merged, no milestone completed yet);
  - each minor version with its title and date, holding the entries of every version after the previous minor up to it;
  - the versions before the first minor of this ADR, grouped by day as today.
- The past versions (up to v0.128) are not regrouped: they were stories, not milestones, and matching them to milestones afterwards would be a guess.

Rejected: grouping each entry under the milestone of its pull request's issue. It is closer to "what this milestone brought", but needs an API call per pull request and shows a milestone before it is complete; the epic accepted that a minor holds the work of other milestones.

### 6. What changes elsewhere

- `CLAUDE.md`, Conventions: every merge to `main` is a patch, deployed at once; `!` or `BREAKING CHANGE` a major; a completed milestone the next minor, tagged and deployed by CI (ADR 0050). Commit types no longer set the minor.
- `CLAUDE.md`, Backlog and project: a milestone is one minor version; it closes by itself when its last issue, the epic included, closes; its description has a `Changelog:` line; a released milestone is not reopened for new work. Milestones still run in parallel: nothing forces one at a time.
- ADR 0033: amended for the grouping (section 5); its status line points here at acceptance.
- `docs/reference/configuration.md` (the Tags row) and the comment of `GitVersion.yml`, which still speaks of squash merges.

### 7. A major the owner chooses (2026-12-18, #727)

Version 1.0.0 marks the app as complete for the owner; nothing breaks. A major with no breaking change is made so:

1. The milestone to release keeps one last issue open, the release itself: closing the last one would make a minor.
2. A documentation-only pull request holds a `docs!:` commit. GitVersion then gives the next major; the merge alone releases nothing, as the app is unchanged and no milestone is closed.
3. The release issue is closed right after. The milestone closes, and CI releases the major with it.

No other pull request merges between 2 and 3: one that needs the app would take the major without the milestone, which would then make a minor of its own.

## Consequences

- The version says what shipped: the minor counts milestones, the patch counts merges since.
- Every merge still reaches the pod within minutes. A minor adds one build and deploy of code already running.
- The changelog page of #658 needs the mockup of #657; until it ships, the page lists the minor's entries by day as today.
- The five complete milestones (M12, M14, M15, M19, M21) were closed on 2026-12-17, before #656 ships: they stay history, with no minor of their own.
- Tested in the unit tests of the workflow scripts: the milestones to release, the version, the cases of section 4, and the changelog grouping. The workflow wiring is verified on a real milestone close (#656).
- Rollback: as today, by deploying an older image. Undoing this ADR is restoring `GitVersion.yml` and removing the release step; the tags stay valid versions.
