# 0066. Chalker becomes a local-first app on Android, and the site stays for iPhones

- Status: accepted by the owner on 2026-12-23, React included; the timer, the storage and the backup were proven on a phone (#1059); what #1060 and #1062 show may still amend it
- Date: 2026-12-23
- Issues: #1056, epic #1055
- Supersedes, for the app: [0002](0002-server-rendered-razor-pages-with-htmx.md) (server-rendered pages, no JavaScript build); [0003](0003-postgresql-ef-core-and-migrations.md) (athletes' data in PostgreSQL); [0005](0005-per-athlete-isolation.md) (the ownership filter: a phone holds one athlete); [0025](0025-offline-mode.md) (copies of pages and outbox); [0058](0058-withings-through-open-wearables.md) (Open Wearables). All of them stay in force for the site, which stays
- Amends, for the app: [0004](0004-oidc-server-side-session-and-group-gate.md), [0010](0010-testing-strategy.md), [0012](0012-daily-database-dump.md), [0024](0024-bug-reports-as-github-issues.md), [0027](0027-push-notifications.md), [0031](0031-planned-session-reminders.md), [0032](0032-run-a-planned-session.md), [0040](0040-seed-completes-movements-athletes-added.md), [0041](0041-whiteboard-photo-reading.md), [0050](0050-milestone-versions.md), [0061](0061-polar-data-in-chalker.md), [0062](0062-garmin-through-open-wearables.md).
- Replaces the proposal of an Android app around the site (0065, pull request #1054, not merged)

## Context

The owner, 2026-12-23: Chalker becomes a phone app, privacy first. Everything stays on the phone as far as possible, for athletes on Android. Athletes on iPhone keep the site as it is, data on the homelab included, with no new work for them for now (owner, the same day). Every athlete who switches has periodic backups and brings their history from the site.

Today the server holds the data, works out every figure and renders every page. A local database therefore means that screens and rules run on the phone. A web page also cannot show a live timer in a notification, which the owner wants on Android.

The site and its model are frozen during the move, apart from blocking bugs, so that nothing is ported twice.

## Decision

### 1. One app, in TypeScript

**Screens, rules and database schema are written as a web app that runs entirely on the phone, wrapped with Capacitor for Android.** The same code can later serve iPhones, which is why it is not written in Kotlin.

- React for the screens, the most widely used and documented choice, and `@capacitor-community/sqlite` for the database, as in the prototype. React was not tried in it.
- Installed from Google Play, or from an APK until the Play account is ready. The two may be signed with different keys: moving from one to the other then means uninstalling, so a backup and a restore. *Amended on 2026-12-24 (#1069):* Google Play alone distributes the app (owner); CI publishes no APK of Chalker any more, and the GitHub release holds the bundle for Play ([how](../../how-to/publish-the-android-app.md)).
- SQLite in the app's private storage.
- The timer of a run in a notification, by a small Java module; reminders as local notifications.
- Backups in the background.

The rules of `Chalker.Domain`, and those that live in the pages (`SessionForm`, `Plan`, `PartText`...), are ported. The C# is the reference: both run the same made-up cases in CI, and a difference fails it.

### 2. The database

- **Same tables as today**, without `athlete_id`, sign-ins, push subscriptions and replayed operations.
- **The catalogues of `seed/` ship with the app** and complete the local database at each update. A movement an athlete adds stays on their phone.
- **Migrations run on each phone**: a copy of the database is made first, and CI tests them from every published version.
- **Ready for several devices**: each row keeps the time it was last changed, and a deletion leaves a mark. Nothing uses them before section 8, but adding them later would be hard.
- **The file is not encrypted by Chalker**: the phone's isolation and storage encryption protect it. Android's own cloud backup is turned off.

### 3. What stays on the homelab

| | Kept there |
| --- | --- |
| Accounts (Keycloak) | yes; needed for the import, backups and the relay, not to use the app |
| Encrypted backups | yes, unreadable there: only the account, date and size show |
| Relay, the current server reduced: secrets of Polar and Withings, whiteboard photo, bug reports | the secrets only; nothing that passes is stored |
| The site, for athletes on iPhone or on a computer | yes, frozen, with its database and Open Wearables |

### 4. Backups

- **Encrypted on the phone** before being sent, every day when something changed. Proposed: 7 daily and 4 weekly ones kept.
- **A recovery key is given to the athlete alone.** Without the phone and without the key, the data is lost for good: nobody can reset it. Accepted by the owner on 2026-12-23.
- The app warns after 7 days without a backup, and can export one to a file.
- Access tokens are not in a backup: apps are connected again after a restore.
- **Backup and restore work before any real entry is made in the app.**

### 5. Moving from the site

**One way, once per athlete. There is no two-way synchronisation**: the site is the truth until the switch, and the app may import again and overwrite until then.

1. What waits in the site's outbox is sent.
2. The app downloads a versioned JSON export of the athlete's own rows. Movements are matched **by name**, since the catalogue is shared and its identifiers are the server's; those the app lacks come with the export.
3. The import is all or nothing, then compared with the site: rows, PRs, skills, loads.
4. The athlete confirms; their account on the site becomes read-only.
5. After 30 days and a successful backup, their rows are deleted from the homelab. They leave the daily dumps 14 days later.

*Amended on 2026-12-26 (#1139):* the switch needs a check of the copy without a difference, then a backup made after the copy, which the app names. The server refuses it when the athlete changed something on the site after the copy: it counts their changes in the transaction of each one, and leaves out what the site receives by itself. The operator can undo a switch until the deletion. The rows of an athlete go, not the athlete's own row, which the backups need. A member who starts with the app gets an athlete from it, without a logbook on the site. [What the app and the server say to each other](../../reference/switch-to-the-app.md).

The raw archive of the watches moves too (owner, 2026-12-23), since Polar only keeps about 30 days.

### 6. Watches and scale

- **The phone reads Polar and Withings itself**, with the athlete's own access tokens. Polar and Withings each give one when the athlete agrees on their page: it lets Chalker read that athlete's data and nobody else's, without knowing their password, and they can withdraw it. The tokens are kept on the phone. Getting and renewing a token needs the application's secret: the relay adds it and keeps nothing. The secret is never in the app, where anyone could read it.
- **One reader per brand fills the common model** that exists today (`workouts`, `nights`), and the raw answer is kept on the phone. The baseline stays separate per watch, and its brand is named (0062).
- **Garmin comes later**: it pushes its data to a server and cannot be asked. Open Wearables stays for the athletes who use the site.

### 7. Repository and versions

Everything stays in this repository: `app/` for the new app, with `app/android/`, and `src/` for the site, with the relay and the backups beside it. They share the catalogues, the design system and the comparison cases. CI builds only what changed. The app has its own tags, `app-vX.Y.Z`. The repository is public: the signing key and the Play account are available to runs on `main` only.

The relay must keep answering older versions of the app, since a phone updates when it likes.

### 8. Several devices, after the switch

One device per athlete during the switch. Then a later milestone synchronises an athlete's devices (owner, 2026-12-23), on the principle of the backups: each device holds the whole database and works without a network, changes are encrypted before they leave it, and the homelab passes on what it cannot read. A new device receives the key from the first one, by a QR code. When the same thing was changed on two devices, the latest change wins. Its own ADR settles the details.

### 9. iPhones, later

Put off by the owner on 2026-12-23 (M57). Until then their athletes use the frozen site, which gets blocking fixes and security updates. Two ways stay open with the same code: a web app on the home screen, whose storage in Safari must be proven first (#1061), or an app from Apple's store, with a paid account. The site stops only after that choice.

## To confirm by the prototypes

| Question | Known today | Issue |
| --- | --- | --- |
| Timer with the phone locked | Works inside Capacitor, on an emulator (at most 4 ms late) and on a real phone (Android 17, 1 ms late, 2026-12-23) | #1059 |
| Backup restored after a reinstall | Works, on an emulator and on a real phone (2026-12-23) | #1059 |
| Lifetime of a Polar token | Unknown; Withings documents 3 hours, renewed with a token valid 1 year | #1060 |
| Calls to Polar and Withings from a browser (CORS) | Polar refuses them (2026-12-23), which would only matter for a web app on iPhone; the Android app calls from native code, to confirm | #1060 |
| Installing and updating from Google Play | Internal testing publishes in minutes; when a phone updates by itself is not guaranteed | #1062 |
| Interface framework and SQLite library of the app | React and `@capacitor-community/sqlite` (section 1); React is first used in #1067 | #1063 |

## Alternatives considered

- **Keep the data on the homelab**, with a native run around the site (0065). Much less work, but not private.
- **.NET MAUI.** Reuses the C# rules, but the pages are rewritten anyway, and iPhones would need a second app or Apple's store.
- **Two native apps, Kotlin and Swift.** Everything twice, and no Mac to build the second.
- **Kotlin on Android.** Closer to the system, but nothing of it would serve iPhones later; the prototype shows that the wrapped web app is good enough.
- **Health Connect instead of Polar and Withings.** Polar's published list has no nocturnal RMSSD, and a web app cannot read it.
- **A second repository.** The comparison with the C#, the catalogues and the design system would have to be kept in step across both.

## Consequences

- About 80 pages and all the rules are rewritten; the site does not evolve meanwhile.
- The operator can no longer look at an athlete's data to find a bug: the athlete chooses to attach an export.
- A fix reaches a phone only when the store updates the app. A bad migration cannot be corrected centrally.
- An athlete who opens the app less than once a month can lose Polar data.
- Two applications live side by side as long as athletes use the site: it stays to be kept secure, and their data stays on the homelab.
- No more use from a computer with the same data until section 8 is built.
- The privacy page changes before the first athlete switches.
