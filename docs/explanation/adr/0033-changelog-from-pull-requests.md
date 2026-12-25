# 0033. The changelog is a file in the image, completed from pull request descriptions

- Status: accepted by the owner on 2026-12-13; amended by [0050](0050-milestone-versions.md) (2026-12-17): the changelog is grouped by minor version, one per completed milestone; the page « PRs » is named « Haltéro » in a `Changelog:` line from [0063](0063-tabs-for-the-pr-section.md) (2026-12-22)
- Date: 2026-12-13

## Context

Athletes want to see what each version changed. A version is computed when a pull request is merged (`GitVersion.yml`), so the pull request cannot know its own number.

## Decision

- A pull request that changes something visible has one line per change in its description: `Changelog: <pages> | <text>`. Pages are Accueil, Séances, Haltéro, Skills, Profil (at most two) or Application. The text is French, at most 80 characters, and names the function without addressing the athlete. A change nobody sees has no line.
- `src/Chalker.Web/Changelog/changelog.json` holds the history. `through` is the last version written by hand or checked; CI (`.github/scripts/changelog.py`) reads the pull requests of the later versions and appends their lines before it builds the image. Nothing is committed back.
- A pull request run fails on a malformed line. A build of `main` skips it with a warning, so a release is never blocked by a description.
- The page is `/changelog`. It lists visible changes only.

## Consequences

- A forgotten line leaves a change out of the list until someone adds its entry to the file. The file wins over the descriptions for a version it names.
- A local build shows the history of the file only.
- An image build reads the descriptions of the closed pull requests a hundred a call (#1225), to stay within the calls an hour of a workflow token.

## The Android app (#1113)

The app shows « Nouveautés » without a network: its texts are in the built app. A release runs `changelog.py app` before the build, which writes the versions of the app (tags `app-vX.Y.Z`, [0066](0066-local-first-app.md)), then the history of the site. The lines of the version being released are also its notes on Google Play (#1274).

A pull request writes the same `Changelog:` line as before. The files it changes say whom the line is for:

| The pull request changes | The line is in |
| --- | --- |
| something the app ships (`app/` without its tests, `seed/`, the design system) | the version of the app |
| `app/`, and nothing of `src/`, `seed/` or the design system | not in the history of the site |
| anything else | the history of the site |

The page « Nouveautés » of the site and the history that the app shows follow the same rule: the site does not speak of an app that its athletes are not offered yet (owner, 2026-12-24, [#1225](https://github.com/jhoareaumarion/chalker/issues/1225); the app is offered from M56). A build that is no release, such as « Chalker test », shows the history of the site as far as `changelog.json` holds it.

## Rejected

- Reading the GitHub API from the running application: it needs a token and a network for a text that never changes once built.
- A committed entry in each pull request: the version number is unknown then, and every pull request would conflict on the same file.
