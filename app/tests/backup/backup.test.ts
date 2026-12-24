import { describe, expect, it } from "vitest";
import { type BackupError, Backups } from "../../src/backup/backup";
import { newRecoveryKey } from "../../src/backup/recovery-key";
import { Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { migrations } from "../../src/storage/migrations/migrations";
import { COPY, MigrationError, NAME, openFile, RESTORED, SNAPSHOT } from "../../src/storage/open";
import { type Sqlite, statement } from "../../src/storage/sqlite";
import { bodyWeights, nights, sessions } from "../../src/storage/tables";
import { everything, held } from "../storage/held";
import { allSessions, fill } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { newFiles } from "./node-files";

// These tests also run on a phone, with Backup.java: docs/how-to/write-a-migration-of-the-app.md.

const later = [...migrations, ["alter table sessions add column place text", "update sessions set place = 'Salle'"]];

/** The app with a filled database in use, and a copy from before a migration, which is another one. */
async function inUse(list = migrations) {
  const sqlite = await newSqlite();
  const file = await openFile(sqlite);
  const data = new Database(file);
  await fill(data);
  const copy = await sqlite.open(COPY);
  await copy.run([statement("create table former (id text)"), statement("pragma user_version = 1")]);
  await copy.close();
  const backups = (known = list) => new Backups(sqlite, newFiles(), async () => data, known);
  return { sqlite, file, data, backups: backups(), knowing: backups };
}

const versionOf = async (sqlite: Sqlite, name: string) => {
  const file = await sqlite.open(name);
  const [row] = await file.query("pragma user_version");
  const tables = await file.query("select name from sqlite_schema where type = 'table'");
  await file.close();
  return [row?.user_version, tables.length];
};

const nothing = [0, 0];

const problemOf = (opening: Promise<unknown>) =>
  opening.then(
    () => "none",
    (error: BackupError) => error.problem ?? String(error),
  );

describe("A backup", () => {
  it("gives back everything, beside the database in use", async () => {
    const { sqlite, file, data, backups } = await inUse();
    const before = await everything(file);
    const key = newRecoveryKey();
    const made = await backups.make(key);
    expect(made.format).toBe(1);
    expect(made.size > 1000).toBe(true);
    expect(/^[0-9a-f]{64}$/.test(made.sha256)).toBe(true);
    expect(await versionOf(sqlite, SNAPSHOT)).toEqual(nothing);
    expect(await everything(file)).toEqual(before);

    await data.write(remove(sessions, allSessions.keys().next().value as string));
    const changed = await everything(file);
    const restored = await backups.open(made.path, key);
    await restored.close();
    expect(await held(sqlite, RESTORED)).toEqual(before);
    expect(await everything(file)).toEqual(changed);
    expect(await versionOf(sqlite, COPY)).toEqual([1, 1]);
    await backups.discard();
    expect(await versionOf(sqlite, RESTORED)).toEqual(nothing);
    await data.close();
  });

  it("is one state of the data while the athlete writes", async () => {
    const { data, backups } = await inUse();
    const [weight] = await data.all(bodyWeights);
    const [night] = await data.all(nights);
    if (!weight || !night) throw new Error("Nothing to add");
    const key = newRecoveryKey();
    const former = (await data.all(bodyWeights)).length;
    const add = (day: number) => {
      const wakeDate = new Date(Date.UTC(1900, 0, day)).toISOString().slice(0, 10);
      return data.write(
        save(bodyWeights, { ...weight, id: newId(), source: null, sourceAt: null, measuredOn: wakeDate }),
        save(nights, { ...night, id: newId(), wakeDate }),
      );
    };
    const nightsBefore = (await data.all(nights)).length;
    let writing = true;
    const writes = (async () => {
      let day = 1;
      while (writing) await add(day++);
      return day - 1;
    })();
    const made = await backups.make(key);
    writing = false;
    const written = await writes;
    const restored = await backups.open(made.path, key);
    const kept = (await restored.all(bodyWeights)).length - former;
    expect((await restored.all(nights)).length - nightsBefore).toBe(kept);
    expect(kept <= written).toBe(true);
    expect((await data.all(bodyWeights)).length - former).toBe(written);
    await restored.close();
    await data.close();
  });

  it("does not open with another key, and nothing changes", async () => {
    const { sqlite, file, data, backups } = await inUse();
    const before = await everything(file);
    const made = await backups.make(newRecoveryKey());
    expect(await problemOf(backups.open(made.path, newRecoveryKey()))).toBe("wrong-key");
    expect(await versionOf(sqlite, RESTORED)).toEqual(nothing);
    expect(await everything(file)).toEqual(before);
    expect(await versionOf(sqlite, COPY)).toEqual([1, 1]);
    await data.close();
  });

  it("of an older schema goes through the migrations, and the copy of the database in use stays", async () => {
    const { sqlite, file, data, backups, knowing } = await inUse();
    const before = await everything(file);
    const key = newRecoveryKey();
    const made = await backups.make(key);
    const restored = await knowing(later).open(made.path, key);
    expect((await restored.all(sessions, "place = 'Salle'")).length).toBe(allSessions.size);
    await restored.close();
    expect(await versionOf(sqlite, RESTORED)).toEqual([later.length, (await versionOf(sqlite, NAME))[1]]);
    expect(await versionOf(sqlite, COPY)).toEqual([1, 1]);
    expect(await everything(file)).toEqual(before);

    const failing = knowing([...migrations, ["insert into nowhere values (1)"]]);
    await expect(failing.open(made.path, key)).rejects.toThrow(MigrationError);
    expect(await versionOf(sqlite, RESTORED)).toEqual(nothing);
    await data.close();
  });

  it("of a later version of the app is refused, whatever the key", async () => {
    const { sqlite, data, backups, knowing } = await inUse();
    const made = await backups.make(newRecoveryKey());
    expect(await problemOf(knowing([]).open(made.path, newRecoveryKey()))).toBe("newer");
    expect(await versionOf(sqlite, RESTORED)).toEqual(nothing);
    await data.close();
  });

  it("waits for the one before", async () => {
    const { data, backups } = await inUse();
    const key = newRecoveryKey();
    const [, made] = await Promise.all([backups.make(newRecoveryKey()), backups.make(key)]);
    const restored = await backups.open(made.path, key);
    expect((await restored.all(sessions)).length).toBe(allSessions.size);
    await restored.close();
    await data.close();
  });
});
