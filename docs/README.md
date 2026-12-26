# Chalker documentation

The documentation follows [Diataxis](https://diataxis.fr/): four sections, each answering a different need. Put a page where its reader's need is, not where its topic is.

| Section | The reader wants to | Goes here | Does not go here |
| --- | --- | --- | --- |
| `tutorials/` | learn by doing, start to finish | A guided first run, such as "run Chalker locally and log a session" | Options, alternatives, background |
| `how-to/` | get a specific task done | Task recipes: set up the Keycloak client, add a skill to the tree, write a migration, restore a backup | Explanations of why |
| `reference/` | look up a fact | Descriptions of what exists: data model, configuration keys, seed file formats | Opinions, instructions |
| `explanation/` | understand why it is built this way | Architecture overview, architecture decision records (ADRs) | Step-by-step instructions |

A section's directory is created with its first real page. There are no placeholder pages.

`docs/ui-design/` is outside this structure and has its own owner: `ui-design/mockups/` holds static HTML mockups of the screens, and `ui-design/design-system/` holds the design system they are built from.

## Pages

### Explanation

- [Architecture overview](explanation/architecture.md): the components, how a request flows, how Chalker is deployed, and the rules the user interface must respect. Start here.
- [Architecture decision records](explanation/adr/README.md): one page per decision that is costly to reverse, with the alternatives that were rejected.

### Reference

- [The file of a backup](reference/backup-file.md): the recovery key and the encrypted format of the Android app.
- [The readable copy](reference/readable-copy.md): what the JSON file of the Android app holds.
- [Data model](reference/data-model.md): tables, constraints, derived values and the seed file formats.
- [The backups that the app makes on its own](reference/backups-of-the-app.md): when they are made, what stops them, what stays on the phone.
- [Reading Polar and Withings in the app](reference/brand-readings.md): the requests, what is kept, where a reading goes on, and what the site does otherwise.
- [The connections of the app to Polar and Withings](reference/connections-of-the-app.md): what the phone keeps, the states, what may be read, the renewals.
- [Configuration and runtime interface](reference/configuration.md): environment variables, ports, endpoints, what the container expects from the cluster, and what the backup job needs.
- [Export of an athlete's data](reference/athlete-export.md): what the server gives the Android app when an athlete brings their history from the site.
- [Switching from the site to the app](reference/switch-to-the-app.md): where the logbook is, what the app asks the server and what it answers.
- [Features](reference/features.md): what Chalker does, screen by screen, with the rules of each feature and the decision behind it.
- [Bodyweight movements as a fallback support of a skill](reference/bodyweight-fallbacks.md): the movements for training without equipment, and on what research.
- [Kettlebell movements as support of a skill](reference/kettlebell-support.md): what was added and on what research.
- [Loads of a proposed Renfo](reference/renfo-loads.md): the shares of the 1RM behind the prefilled loads, their sources and what is decided.
- [Review of the proposed Renfo against training research](reference/renfo-review.md): where the proposal falls short of what research says, what holds up, and the types of Renfo the owner decided (ADR 0035).
- [Attempting a PR, and lifts that interfere](reference/pr-attempts.md): the warm-up ramp, attempts and target suggested for a PR, the lifts that interfere in one session, and on what research.
- [Estimating a lift from other lifts, and the first PR](reference/lift-links.md): the ratios between lifts and their evidence, the links Chalker may estimate a 1RM along, and the ramp that finds a first record.
- [Suggesting one next goal on the home page](reference/next-goal.md): how fast strength progresses and how noisy a retest is, what is known of goal setting and app suggestions, a rule to pick one goal, and a recommendation for B7.
- [Lifts that interfere: a rule by movement pattern](reference/lift-interference.md): what the science says about doing two heavy lifts in one session, a movement pattern per lift, and which pairs interfere, strongly or moderately.
- [Regressions of each skill for the transfer Renfo](reference/skill-regressions.md): the regressions proposed for each skill, the prescription of the skill practice, and on what research.
- [Movements that support each lift](reference/lift-supports.md): the movements proposed to raise the PR of each lift, the lifts that gain little from a Renfo, the prescription, and on what research.
- [Muscle fatigue over 7 days](reference/muscle-fatigue.md): what research says about modelling fatigue, the estimate of the home page and its values.
- [Weekly volume per muscle](reference/muscle-volume.md): what research says about weekly sets, maintenance and detraining, and the limits of comparing it with Chalker's scores.
- [Muscle load of a WOD](reference/wod-muscle-load.md): whether the reps of a WOD can be turned into sets per muscle, what research and other applications say, and what stays a convention.
- [Weekly regularity and training load](reference/training-load.md): what research says about session-RPE load, monotony, comparing a week with the previous ones, weekly targets and streaks, and a recommendation for the home page.
- [Garmin indicators](reference/garmin-indicators.md) (French): what Open Wearables keeps of each and how valid it is, behind ADR 0062.
- [Preparing a session from the nights: values](reference/session-preparation.md): the personal bands of the nights, the suggestion before a session and how it adjusts it.

### Tutorials

- [Run Chalker locally](tutorials/run-locally.md): PostgreSQL and Keycloak in Docker, first sign-in.

### How-to

- [Set up the Keycloak client](how-to/set-up-keycloak-client.md): the client, the organization and its claim.
- [Let the Android app sign in](how-to/let-the-app-sign-in.md): the public client, its audience, and the setting that turns `/api` on.
- [Connect the Android app to Polar and Withings](how-to/connect-the-app-to-polar-and-withings.md): the two applications, their return addresses, sealing their secrets, and what the gateway may log.
- [Invite an athlete](how-to/invite-an-athlete.md): send an invitation, add an existing account, remove someone.
- [Switch an athlete from the site to the app](how-to/switch-an-athlete-to-the-app.md): invite, agree on a date, undo, and until when a release can be rolled back.
- [Add or change interface text](how-to/change-interface-text.md): resource files, keys, plural forms.
- [Publish the Android app](how-to/publish-the-android-app.md): the upload key, Google Play, versions, a lost key.
- [Let Dependabot merge its updates](how-to/let-dependabot-merge.md): the token, what is merged, what stays for the owner.
- [Port a rule to the app](how-to/port-a-rule-to-the-app.md): the module, its comparison cases with the C#, decimals and rounding.
- [Add a screen to the app](how-to/add-a-screen-to-the-app.md): one file per screen or page, back, a session in progress.
- [Add a page with an identifier](how-to/add-a-page-with-an-identifier.md): ownership, 404, the isolation case, the public list.
- [Write a migration](how-to/write-a-migration.md): add one, keep the previous release working, expand then contract.
- [Write a migration of the app](how-to/write-a-migration-of-the-app.md): the SQLite database of the Android app, its published versions, the tests on a phone.
- [Use Chalker without a network](how-to/use-chalker-offline.md): install it, what works offline, what to check on a phone.
- [User test scenarios](how-to/tests-utilisateurs.md): the missions and feedback sheet to hand to testers, in French.
- [Restore the database from a dump](how-to/restore-the-database.md): take a dump by hand, choose one, restore it, start Chalker again.
- [Turn a feature on or off](how-to/turn-a-feature-on-or-off.md): flip a feature switch in the cluster, and put a new feature behind one.
- [Tune the fatigue estimate](how-to/tune-the-fatigue-estimate.md): change the half-life or the thresholds, and record why.
- [Set up push notifications](how-to/set-up-push-notifications.md): generate the key pair, give it to the pod, and what changing it breaks.
- [Connect Chalker to Open Wearables](how-to/connect-open-wearables.md): give it the API key, replace it, link an existing user, and check with a real scale.

## Conventions

- Documentation, code and issues are in English. The user interface is in French.
- The product vocabulary (session, part, lift, record, PR, skill, athlete) is used with the meaning given in the epics and is never paraphrased.
- Reference pages describe the system as built. When the code and a reference page disagree, one of them is a bug; fix it in the same pull request.
- An accepted ADR is not rewritten. To change a decision, add a new ADR and mark the old one "superseded by NNNN".
