# Write a migration of the app

The data of the Android app is in SQLite on the phone ([ADR 0066](../explanation/adr/0066-local-first-app.md), [tables](../reference/data-model.md#in-the-android-app)). A migration runs on each phone, when the app opens after an update: a wrong one cannot be corrected from the homelab. **Once merged, a migration is published, and never changes again.** Another one corrects it.

## 1. Add the version

In `app/src/storage/migrations/`, a file with the next number gives the statements, one text each:

```ts
// 002-place.ts
export const place: readonly string[] = ["alter table sessions add column place text"];
```

Add it at the end of the list in `migrations.ts`: its place is the number of the version. Then change what goes with it:

- `tables.ts`: a property that a type of `src/rules/` gained is a type error until it has its column.
- A new table that the athlete fills has the columns `id` and `changed_at`, as those of `001-tables.ts`, and its name in `changes.ts`.
- A new table is also named in `src/storage/erase.ts`, which says what erasing everything does to it; a test fails until it is.
- `docs/reference/data-model.md`.

`open.ts` does the rest: the copy from before, one transaction for everything, the triggers, the number of the version, the foreign keys checked at the end, and the return to the former data when it fails.

- Change a column by making the table again: create the new one under another name, `insert ... select`, drop the former, rename. Foreign keys are off during a migration, so dropping a table takes no other row away. List the columns, never `select *`.
- What a migration does is no change of the athlete's: `changed_at` stays, and a deletion leaves no mark.
- No column is called `last_modified` or `sql_deleted`: the plugin gives them a meaning of its own.

## 2. Test it from every version

```sh
npx vitest run tests/storage   # twice the first time
```

`app/tests/storage/published/` holds a filled database of each version. The first run writes the file of the new version, from the rows of `tests/storage/made-up.ts`: fill the new column there first. Commit the file. The tests then load each of them, migrate it to the newest version, and compare.

- **A failure on the file of a version that is published means that a published migration was changed.** Never write that file again: undo the change, and add a version.
- Until its pull request is merged, the newest version may change: delete its file and run the tests again.
- Add a test of what the migration does to the data, when it does more than adding.

## 3. Run the tests on Android, before the merge

The SQLite of the phone is that of the plugin, not that of Node. The same tests run there, in place of « Chalker test » and on databases of their own. **Run them before the merge of a migration**: each merge of the app is published at once, and CI does not run them on Android. Run them also for each new version of `@capacitor-community/sqlite` or of Tink.

From `app/`, with the Node of `.node-version` ([how to get it](../../CLAUDE.md#commands)), a JDK 21, the Android SDK 37 and a phone or an emulator that `adb` sees:

```sh
npm ci
npm run build:phone-tests   # the tests in place of the app, then `cap sync`, which also writes the list of the plugins
(cd android && ./gradlew assembleDebug)
adb install -r android/app/build/outputs/apk/debug/app-debug.apk   # then open « Chalker test »
```

The screen lists the tests, those of the backups, of the erasing and of the copy from the site too, and ends with « N tests, 0 failed ». `npm run build:android` brings the app back.

Vitest does not run on a phone: `tests/storage/on-a-phone/vitest.ts` stands in for it, with what these tests use. A matcher that it lacks is a type error of `npm run typecheck` (`tsconfig.phone-tests.json`): add it there, with its case in `vitest.test.ts` when it could pass whatever it is given.
