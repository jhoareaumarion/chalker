# Chalker

Private training log for a small group of friends (CrossFit, open gym). Phone-first web app, French UI, English code and docs. One maintainer, a handful of users: keep it simple.

## The site is frozen

Since 2026-12-23 (owner, #1057), while Chalker becomes a local-first app (M50 to M56, epic #1055):

- The site only gets fixes for blocking bugs. No new feature, and no change to a rule or a table.
- A milestone whose description starts with « Paused » is not worked on, even if its issues are `ready`.
- Once a rule is ported to the app, a fix to it is made in both, with the case that shows it in the comparison between the two.

## Stack and layout

.NET 11 (SDK pinned in `global.json`), ASP.NET Core Razor Pages, EF Core 11 with Npgsql, PostgreSQL 18. Package versions live in `Directory.Packages.props`.

```
src/Chalker.Domain/        entities and rules; no ASP.NET Core, EF Core or Npgsql
src/Chalker.Web/           the only deployable: Pages/, Resources/, Auth/, Data/, Security/, Operations/
tests/Chalker.Domain.Tests/
tests/Chalker.Web.Tests/   integration and security tests (real PostgreSQL)
tests/Chalker.E2E.Tests/   browser tests: Playwright and Chromium (downloaded on first run)
docs/                      Diataxis: tutorials/, how-to/, reference/, explanation/ (ADRs)
```

The local-first Android app (ADR 0066) is in `app/`: TypeScript, React, Capacitor and SQLite, built with Vite. Exact versions in `package.json` and `package-lock.json`.

```
app/src/                   the frame of the app: tabs, back, offer of an update (React)
app/src/screens/           the screens and pages, one file each that registers itself: docs/how-to/add-a-screen-to-the-app.md
app/src/rules/             the rules, ported from the C#: they import only each other
app/src/components/        the components of the design system, one file each; they show what they are given
app/examples/              every component in its states: `npm run dev`, then /examples/; never in the built app
app/src/storage/           the athlete's data, in SQLite: `database()` reads and writes the types of the rules; docs/how-to/write-a-migration-of-the-app.md
app/src/account/           signing in to the homelab and `apiFetch`, its addresses under /api/v1; the tokens stay in Java (Homelab.java); docs/explanation/adr/0068-sign-in-from-the-app.md
app/src/data/              `useData`: how a screen reads the data and follows its changes; what several screens read
app/src/backup/            encrypted backups: `backups.make(key)`, `backups.open(path, key)`; the file itself is made in Java; docs/reference/backup-file.md. Those made on their own: `backing` (automatically.ts), Backups.java and BackupWorker.java; docs/reference/backups-of-the-app.md
app/src/restore/           a backup put in place of the logbook, wherever its file comes from: `restoring.ts`; docs/reference/backups-of-the-app.md
app/src/site-copy/         the copy of the logbook of the site: read, checked, then put in place; docs/reference/athlete-export.md
app/src/texts/             the French texts, one JSON file per area (ADR 0009)
app/src/design.ts          the design system, read from docs/ui-design/design-system/: never copied into app/
app/tests/                 unit tests (Vitest), in the folders of src/
app/tests/data/            made-up years, for the tests, the screenshots and `npm run dev`; never in the built app
app/e2e/                   browser tests (Playwright): Chromium, the engine of the Android app, on the built app
comparison/                the cases the C# rules write (Chalker.Comparison) and the app must give the same results for
app/android/               the Android project (Capacitor); a new permission is a decision, listed in app_package.py too
app/capacitor.config.json  the application id, eu.hoareaumarion.chalker (owner, 2026-12-23): never changed once published
```

## Commands

```sh
dotnet format --verify-no-changes   # lint
dotnet build
dotnet test                          # needs Docker, or CHALKER_TEST_POSTGRES="Host=...;Username=...;Password=..."
dotnet ef migrations add <Name> --project src/Chalker.Web --output-dir Data/Migrations
```

The app, from `app/`, with the Node of `app/.node-version` (its npm comes with it; an older Node is refused):

```sh
v=$(cat .node-version); mkdir -p ~/.local/share/node-$v   # once per version
curl -fsS https://nodejs.org/dist/v$v/node-v$v-linux-x64.tar.xz | tar xJ --strip-components=1 -C ~/.local/share/node-$v
export PATH=~/.local/share/node-$v/bin:$PATH

npm ci               # no script of a package runs (.npmrc)
npm run lint         # npm run format fixes what it can
npm run typecheck    # and that the rules use nothing but the language
npm test
npm run test:browser # needs npx playwright install --only-shell chromium, once per version
npm run build        # into dist/; npm run preview opens it in a browser, npm run dev while working
npm run build:android  # the web part, copied into android/; then, with a JDK 21 and the Android SDK 37:
(cd android && ./gradlew assembleDebug)   # « Chalker test », beside the real app; CI attaches it to each pull request
```

## Conventions

- Work on a branch (`feat/<issue>-<slug>`, `fix/<issue>-<slug>`, `chore/<issue>-<slug>`) and open a pull request; never push to `main`. After opening a pull request that targets `main`, enable auto-merge (`gh pr merge <number> --auto --merge`): GitHub merges it once the required checks pass. Never merge any other way. Never stack a pull request on another branch. Leave auto-merge off on a mockup pull request: the owner merges it.
- Conventional Commits (`feat:`, `fix:`, `chore:`, `docs:`, `test:`, `refactor:`). Pull requests are merged with a merge commit. Every merge to `main` is a patch version, deployed at once; a `!` or `BREAKING CHANGE` commit makes a major (`GitVersion.yml`); a completed milestone makes the next minor, tagged and deployed by CI (ADR 0050). Commit types no longer set the minor.
- The C# is the reference of every rule of the app (ADR 0066). A rule is ported with its comparison cases: [how](docs/how-to/port-a-rule-to-the-app.md). After a change to a rule or to a case, `dotnet run --project comparison/Chalker.Comparison` writes the files again; CI fails when one is out of date.
- CI tests the side a change needs (`.github/scripts/changes.py`): `app/` the app alone, `src/` and `tests/` the site alone, `seed/`, the assets of the design system and `.github/` both. A change to the app alone makes no version of the site. Never `!` or `BREAKING CHANGE` in a commit of the app: GitVersion reads every commit, and the next merge of the site would become a major.
- The app has its own versions, tagged `app-vX.Y.Z` (`.github/scripts/app_release.py`): each merge that changes what it ships is the next patch, signed and published by CI; raise `version` in `app/package.json` for a minor or a major; a line `App-Update: important` in a commit message marks a version that the app offers. [How](docs/how-to/publish-the-android-app.md).
- Dependabot's pull requests merge on their own (`dependabot-merge.yml`), except a major update or one of unknown type: the owner merges those. [How](docs/how-to/let-dependabot-merge.md).
- A pull request that changes something an athlete can see says so in its description, one line per change: `Changelog: Séances | Correction du saut de mois du calendrier` (ADR 0033). Pages: Accueil, Séances, Haltéro, Skills, Profil, at most two, or Application. French, a few words naming the function, without "tu". No line for a change nobody sees.
- A pull request that adds a browser test (`tests/Chalker.E2E.Tests/`) answers in its description (ADR 0010): does an existing test already go through that journey, or can one be extended; does it need a browser, or would a Web or Domain test do; how long does it take in CI, and in which half (`e2e-1` or `e2e-2` in `ci.yml`). The tests of one class run one after the other: split a class that grows long. Wait for the offline copies (`WaitForTheCopies`) only when the test reads them.
- Decisions are in `docs/explanation/adr/`; configuration in `docs/reference/configuration.md`; tables in `docs/reference/data-model.md`. Keep the reference pages in step with the code.
- Every interface text is French and comes from a resource file (ADR 0009); code, comments, issues and docs are English.

## Backlog and project

- **Milestones.** A milestone is one minor version: the issues delivered together. Every issue belongs to one as soon as it is defined enough to be built. Its description gives the goal, then the build order, a numbered list of every issue in it, and a line `Changelog: <French title>` (80 characters at most) naming the version on the page Nouveautés. It closes by itself when its last issue, the epic included, closes (`milestones.yml`), and CI releases it as the next minor (ADR 0050). A released milestone is not reopened for new work: that is a new milestone. A milestone of the Android app has a line `Releases: app`: it closes the same way but never makes a version of the site. Milestones still run in parallel: nothing forces one at a time.
- **GitHub Project.** [Project #3 "Chalker"](https://github.com/users/jhoareaumarion/projects/3) is where the owner follows the work: every issue is on it. Fields: Status (Backlog, Ready, In progress, In review, Done), Kind (Epic, Story, Task, Bug), Area and Priority (High, Medium, Low), set from the labels by the `project-fields` workflow (secret `PROJECT_TOKEN`, a classic token with the `project` scope): set the labels, not the fields. The workflow also sets Status to Backlog or Ready; move it to In progress and In review with `gh project item-edit`; Done follows the merge. Find the card through the issue and use these fixed IDs. Never run `gh project item-list` or `field-list`: they read all ~400 cards, about 420 GraphQL points each call, out of the 5,000 an hour that every session shares.

  ```sh
  item=$(gh api graphql -f query='{repository(owner:"jhoareaumarion",name:"chalker"){issue(number:<n>){projectItems(first:5){nodes{id project{number}}}}}}' \
    --jq '.data.repository.issue.projectItems.nodes[] | select(.project.number==3) | .id')
  gh project item-edit --project-id PVT_kwHOAJrQ784Bv-C5 --id "$item" \
    --field-id PVTSSF_lAHOAJrQ784Bv-C5zht8M4Y --single-select-option-id e085bce1
  # Status options: Backlog 190f909e, Ready eab333a0, In progress e085bce1, In review 77f86d0a, Done d1234441
  ```
- **Labels.** One kind (`epic`, `story`, `bug`, `task`); `ready` and one `model:haiku|sonnet|opus` on an issue ready to build; one area; `priority:high|medium|low` when needed; `hotfix` on a bug fixed at once.
- **Areas.** `platform`, `auth`, `app`, `sessions`, `import`, `movements`, `rep-max`, `skills`, `renfo`, `insights`, `profile`, `offline`, `notifications`, `onboarding`, `android`. Exactly one per issue; a sub-issue takes its epic's. A new area is the owner's decision: a label `area:<name>` and the same option in the project's Area field, which can only be added in the project's settings.
- **Milestone runs.** Asked for a whole milestone, work through its build order alone: one pull request per issue against `main`, wait for its merge, then start the next issue from the new `main`. Stop only for a gate or a decision only the owner can make.
- **Epics.** The stories of an epic are its sub-issues; the epic closes when its scope has shipped.
- **Mockups.** A story that adds a screen or changes how one looks or behaves needs a mockup issue (a `task` "Mockup: ...", same milestone and area) and says "Needs #<n>" at the top. Mockups live in `docs/ui-design/mockups/` (gallery `index.html`), on the design system in `docs/ui-design/design-system/`. The mockup's pull request closes its issue and has no auto-merge: the owner validates the mockup by merging it. No code for the story before.
- **Hotfixes.** A problem in production that cannot wait still starts with an issue: a `bug` labelled `hotfix`, in the milestone being built, outside its build order. It is fixed on a `fix/<issue>-<slug>` branch from `main`, never from a stack, with auto-merge, and restores what was designed: a change of design is a story.

## Product vocabulary

Use these words with exactly this meaning; do not paraphrase them.

| Term | Meaning |
| --- | --- |
| athlete | A member of the Chalker Keycloak organization who has signed in. The only role in the app. |
| operator | The owner acting outside the app: deploys, manages Keycloak access, owns backups. |
| session | One training session on a date, made of one or more parts. |
| part | One block of a session: AMRAP, EMOM, For Time, Strength, Renfo or Free-form, with its own fields and score; or a rest between two of them, a duration only. |
| lift | An entry of the shared lift catalogue (Back Squat, Snatch, ...). |
| record | A rep-max result an athlete enters: lift, reps (1, 3 or 5), load, date. |
| PR | Personal record: the heaviest record for a lift and rep count. Derived from the records, never stored. |
| skill | A gymnastics skill in the seeded skill tree, which an athlete marks as achieved. |
| skillset | One of the seven groups of the skill tree (pulling, pushing, inversion, core, legs, rope, cardio). Not a "family": the family of a lift groups the PR board, and a family of variants groups movements. |
