# Export of an athlete's data

What the server gives the Android app when an athlete brings their history from the site (#1089, ADR [0066](../explanation/adr/0066-local-first-app.md) section 5). The addresses, the token they take and their errors are in the [configuration reference](configuration.md#application-port-8080-for-the-android-app). The code is `AppExport.cs` and `AppExportRows.cs`.

Every row belongs to the athlete of the token: no parameter names one.

## Forms

The names and the shapes are those of the types of the app (`app/src/rules/`, and `WearableRecord` of `app/src/storage/tables.ts`), so that a row is one of their values once its decimals are read. A property without a value is `null`, never absent.

| Value | Form |
| --- | --- |
| decimal (a load, a weight, a box height) | a text without zeros at the end, `"102.5"`: a JSON number would not keep it exactly |
| day, time | `"2026-12-24"`, `"18:30:00"`, local, as entered |
| instant | `"2026-12-24T08:00:00.000Z"`, in UTC; what is below the millisecond is cut |
| code | the value of the type of the app: `"free_form"`, `"run"`, `"rx"`, and `"calPerHour"` for the unit that both databases store as `cal/h` |

## `GET /api/v1/export`

| Property | Content |
| --- | --- |
| `format` | 1. Raised when a change of the shape would mislead an app already installed |
| `exportedAt` | when the server made it |
| `copy` | an opaque text that names this copy, to give back when the athlete [switches to the app](switch-to-the-app.md). Of no use without the server that made it |
| `check` | the figures to compare the import with (below). It comes before the rows: the counts also tell how much is to come |
| `athlete` | the settings, `Athlete` |
| `movements` | the movements that a row of the athlete names, and those they added, used or not: `Movement`, with `addedByMe` in place of `createdByAthleteId` |
| `sessions` | `Session`, whole: `plannedSets`, and `parts` with their `sets`, their `movements` and the `quantities` of those. A part has only the properties of its `type` |
| `records` | `RepMaxRecord` |
| `dismissals` | `PrAttemptDismissal` |
| `achievements` | `SkillAchievement` |
| `bodyWeights` | `BodyWeight` |
| `workouts` | `Workout` |
| `nights` | `Night` |
| `wearableRecords` | `{ "id", "fetchedAt" }` of each record of the raw archive of the watches, which the next address gives |

**Movements.** Their identifiers are those of the site: the app matches them by `nameKey`, then writes its own identifier in `movementId` and `plannedLifts`. One that another athlete added is there when the athlete uses it, with `addedByMe` false and nothing that says whose it is: `completedAt` and what follows it are `null`. Its `createdAt` stays, since its identifier, a UUID version 7, tells it too. The app knows it as a movement its catalogue does not have.

**One state.** The whole answer is what the database held at one instant, whatever the athlete does on the site meanwhile.

**When there is nothing.** After a switch the export still answers, until the deletion. Then, and for an athlete whom the app created, it answers 410 `no_site_logbook`.

**When it fails.** The answer is written while it is read, so its size is not announced. An error after its start cuts it: the JSON is then incomplete, and nothing of it is to be kept. An answer is cut after 10 minutes. A second one asked by the same athlete meanwhile gets 429 `busy`.

### `check`

The server works these out from the database, by queries of their own and not from the rows it writes: a row forgotten by the export would show.

| Property | Content |
| --- | --- |
| `counts` | the rows of each table, by the name it has in both databases, `"rep_max_records"`. Not `athletes` nor `movements`, which the app has of its own |
| `totalsKg` | by table, exact decimals: `strength_sets`, reps × `loadKg`, warm-ups and failed sets included; `part_movement_quantities`, `value` of those in `kg`, a pair counted once; `planned_sets` and `rep_max_records`, `loadKg`; `body_weights`, `weightKg` |
| `prs` | the current PR of each lift and rep count: `movementId`, `reps`, `loadKg`, `performedOn` |
| `skills` | every skill of the tree of the server, in its order: `key`, `state` (`locked`, `available`, `firstRep`, `inProgress`, `achieved`) and `level`, `null` without one. The tree of the app may be a later one |

## `GET /api/v1/export/wearable-records`

The raw archive, too large for one answer: `{ "format": 1, "wearableRecords": [...], "next": "<uuid>" }`. Each record is a `WearableRecord`, its `data` the JSON as a text. A part ends once it is longer than 4 MiB, so it is a little more. Ask again with `?after=<next>` until `next` is `null`.

The server may read a watch between two parts: a night of the last 3 days may be replaced or deleted, and a new one may come. The list `wearableRecords` of the export says what belongs to its state: a record that is not in it is to be ignored, and when one of it did not come, or came with another `fetchedAt`, the export is to be asked again.

## What the app does with it

`app/src/site-copy/` (#1090) writes both answers, as they arrive, in a database aside, and puts it in place once it is whole and checked ([data model](data-model.md#in-the-android-app)). Until then nothing changes on the phone.

- **Movements.** One whose `nameKey` the app has takes the identifier of the app, wherever it is named; the others come with their own. Then the seed is completed, as at each opening.
- **The check.** The app compares `check` with what it works out from its own rows: the counts, the sums, the PRs and the skills by the rules of `app/src/rules/`. It is made before the seed is completed, which may merge two movements that are two on the site. A skill is compared by its level; its state only when both trees have the same skills. The athlete sees each difference, and chooses whether to keep the copy.
- **What it erases.** Over a logbook, the app first says all that goes: what was noted since the last copy, a session half typed, what came from other applications, and what was deleted here and comes back. It counts again just before it puts the copy in place, and asks again when something was noted meanwhile. While a session is being run, it copies nothing.
- **The archive.** Only the records of the list are kept. When one is missing or has changed, the app asks for the export again, up to 3 times in all, and only for the records it does not have yet.

`app/tests/site-copy/from-the-server/` holds an answer of each address, which the tests of the app load. `AppExportTests` compares them with what the server answers. After a change of the shape:

```sh
CHALKER_WRITE_EXPORT=1 dotnet test --project tests/Chalker.Web.Tests --filter-class '*AppExportTests'
```

## What stays on the site

| Left out | Why |
| --- | --- |
| `athlete_id`, everywhere, and the `id` of the athlete | the app has one athlete, with an identifier of its own |
| `athletes`: issuer, subject, name, dates of sign-in | the sign-in; `GET /api/v1/me` gives the name |
| `athletes`: time zone | the app follows the phone's; days and times are local on both sides |
| `athletes`: the switch to the app, the invitation, the agreed date, the count of changes | `GET /api/v1/me` says [what the app needs of them](switch-to-the-app.md) |
| `athletes`: user of Open Wearables, dates of connection | connections of the server. Where an answer kept in the archive quotes that user, its identifier is taken out of the text |
| `auth_sessions`, `data_protection_keys` | sign-ins and keys |
| `push_subscriptions` | the secret addresses of the athlete's browsers |
| `applied_operations` | the outbox of the site |
| encrypted backups | they are the app's, at their own address |

`AppExportTests` lists the tables of the model and the columns of the database: a new one fails it until it is exported, or left out by name.
