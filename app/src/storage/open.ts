import { triggers } from "./changes";
import { migrations as published } from "./migrations/migrations";
import { type Sqlite, type SqliteFile, statement } from "./sqlite";

/** The database, and its copy from before the last migration, kept until the next one. */
export const NAME = "chalker";
export const COPY = "chalker-before";
/** For the backups (src/backup/backup.ts): what is being saved, and what was read from one. */
export const SNAPSHOT = "chalker-snapshot";
export const RESTORED = "chalker-restored";

/** The database was written by a later version of the app. Nothing was changed. */
export class NewerDatabaseError extends Error {
  constructor(version: number, known: number) {
    super(`The database is at version ${version}, and this app knows ${known}`);
  }
}

/** The file cannot be trusted. */
export class DamagedDatabaseError extends Error {
  constructor() {
    super("The database is damaged");
  }
}

/** A migration failed, and the database is as it was before. */
export class MigrationError extends Error {}

/**
 * Opens the database at the newest version, migrated if needed. The migrations, the triggers and the number of the
 * version are one transaction: a failure, or the end of the app in the middle, leaves everything as it was. The copy is
 * for what a transaction does not cover, a file that is damaged or a migration that was wrong.
 */
export async function openFile(sqlite: Sqlite, migrations = published): Promise<SqliteFile> {
  const file = await sqlite.open(NAME);
  try {
    // New, or emptied by a `putBack` that did not reach its end.
    if ((await versionOf(file)) === 0) await fillFromCopy(sqlite, file);
    const version = await versionOf(file);
    if (version > migrations.length) throw new NewerDatabaseError(version, migrations.length);
    if (version === migrations.length) return file;
    if (version > 0) await keepCopy(sqlite, file, version);
    try {
      await migrate(file, migrations, version);
      return file;
    } catch (cause) {
      if (!(await isSound(file, version))) await putBack(sqlite, file);
      throw new MigrationError(`From version ${version} to ${migrations.length}`, { cause });
    }
  } catch (error) {
    await file.close().catch(() => {}); // already closed when it could not be put back
    throw error;
  }
}

/**
 * Opens what was read from a backup, at the newest version. A failure deletes it: the backup is still there. The copy
 * from before a migration is that of the database in use, and stays.
 */
export async function openRestored(sqlite: Sqlite, migrations = published): Promise<SqliteFile> {
  const file = await sqlite.open(RESTORED).catch(async () => {
    await sqlite.remove(RESTORED);
    throw new DamagedDatabaseError(); // not a database
  });
  try {
    const version = await versionOf(file).catch(() => 0); // the same, seen later
    if (version > migrations.length) throw new NewerDatabaseError(version, migrations.length);
    if (version === 0 || !(await isSound(file, version))) throw new DamagedDatabaseError();
    // Before the migrations: they would fail on it, and seem to be at fault.
    if ((await file.query("pragma foreign_key_check")).length > 0) throw new DamagedDatabaseError();
    // Also at the newest version: whatever made the file, the foreign keys hold and the triggers are those of the app.
    await migrate(file, migrations, version).catch((cause) => {
      if (version === migrations.length) throw new DamagedDatabaseError();
      throw new MigrationError(`From version ${version} to ${migrations.length}`, { cause });
    });
    return file;
  } catch (error) {
    await file.close().catch(() => {});
    await sqlite.remove(RESTORED);
    throw error;
  }
}

/** Where a database of this name would be, once the one that is there is deleted. */
export async function freePath(sqlite: Sqlite, name: string): Promise<string> {
  await sqlite.remove(name); // cut, if the app was stopped while writing it: it could not be opened
  const empty = await sqlite.open(name);
  await empty.close();
  await sqlite.remove(name);
  return empty.path;
}

/** Whether a database that `vacuum into` has just written is whole. */
export async function isSoundCopy(sqlite: Sqlite, name: string, version?: number): Promise<boolean> {
  const copy = await sqlite.open(name);
  try {
    return await isSound(copy, version ?? (await versionOf(copy)));
  } finally {
    await copy.close();
  }
}

async function versionOf(file: SqliteFile): Promise<number> {
  return Number((await file.query("pragma user_version"))[0]?.user_version);
}

const isSound = async (file: SqliteFile, version: number) => {
  try {
    const [first] = await file.query("pragma quick_check");
    return first?.quick_check === "ok" && (await versionOf(file)) === version;
  } catch {
    return false;
  }
};

async function migrate(file: SqliteFile, migrations: readonly (readonly string[])[], version: number) {
  // Without the triggers, what a migration does is no change of the athlete's, and leaves no mark.
  const former = await file.query("select name from sqlite_schema where type = 'trigger'");
  // To rebuild a table, a migration deletes the former one, which would take the rows of others with it.
  await file.runAlone(statement("pragma foreign_keys = off"));
  try {
    await file.run(
      [
        ...former.map(({ name }) => `drop trigger ${name}`),
        ...migrations.slice(version).flat(),
        ...triggers,
        // A foreign key that leads nowhere breaks the check, and so the transaction.
        "create table broken_keys (broken integer check (not broken))",
        "insert into broken_keys select true from pragma_foreign_key_check",
        "drop table broken_keys",
        `pragma user_version = ${migrations.length}`,
      ].map((sql) => statement(sql)),
    );
  } finally {
    await file.runAlone(statement("pragma foreign_keys = on"));
  }
}

async function keepCopy(sqlite: Sqlite, file: SqliteFile, version: number) {
  // The former copy is better than one of a damaged file.
  if (!(await isSound(file, version))) throw new DamagedDatabaseError();
  await file.runAlone(statement("vacuum into ?", await freePath(sqlite, COPY)));
  if (!(await isSoundCopy(sqlite, COPY, version))) throw new Error("The copy of the database is damaged");
}

async function putBack(sqlite: Sqlite, file: SqliteFile) {
  await file.close();
  await sqlite.remove(NAME);
  const empty = await sqlite.open(NAME);
  try {
    await fillFromCopy(sqlite, empty);
  } finally {
    await empty.close();
  }
}

/** All the copy holds, in one transaction: a database half filled would look whole. */
async function fillFromCopy(sqlite: Sqlite, empty: SqliteFile) {
  const copy = await sqlite.open(COPY);
  const version = await versionOf(copy);
  const made = await copy.query("select type, name, sql from sqlite_schema where sql is not null");
  await copy.close();
  if (version === 0) return sqlite.remove(COPY); // there was none: opening made it
  const tables = made.filter(({ type }) => type === "table");
  await empty.runAlone(statement("pragma foreign_keys = off"));
  await empty.runAlone(statement("attach ? as copy", copy.path));
  try {
    await empty.run(
      [
        ...tables.map(({ sql }) => String(sql)),
        ...tables.map(({ name }) => `insert into main.${name} select * from copy.${name} order by rowid`),
        ...made.filter(({ type }) => type !== "table").map(({ sql }) => String(sql)),
        `pragma user_version = ${version}`,
      ].map((sql) => statement(sql)),
    );
  } finally {
    await empty.runAlone(statement("detach copy"));
    await empty.runAlone(statement("pragma foreign_keys = on"));
  }
}
