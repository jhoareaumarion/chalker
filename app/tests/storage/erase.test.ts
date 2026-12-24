import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { expect, it } from "vitest";
import { Backups } from "../../src/backup/backup";
import { catalogues } from "../../src/catalogues";
import { eraseEverything, readErasure } from "../../src/data/erase";
import { Database, save } from "../../src/storage/database";
import { erasedTables } from "../../src/storage/erase";
import { COPY, NAME, openFile, RESTORED, SNAPSHOT } from "../../src/storage/open";
import { type SqliteFile, statement } from "../../src/storage/sqlite";
import { achievements, sessions } from "../../src/storage/tables";
import { allSessions, fill, rows as made, someMovements } from "./made-up";
import { nodeSqlite } from "./node";

// Erasing everything (#1112): all of it or nothing, and nothing comes back when the app is opened again.

const now = "2026-12-24T10:00:00.000Z";

async function begun() {
  const folder = mkdtempSync(join(tmpdir(), "chalker-"));
  const sqlite = nodeSqlite(folder);
  const file = await openFile(sqlite);
  const data = new Database(file);
  await fill(data);
  await data.addSeed(catalogues.movements, catalogues.aliases, now);
  const backup = join(folder, "chalker.backup");
  writeFileSync(backup, "made up");
  const backups = new Backups(
    sqlite,
    { make: async () => never(), open: async () => never(), remove: async () => rmSync(backup, { force: true }) },
    async () => data,
  );
  return { folder, sqlite, file, data, backup, erase: () => eraseEverything(data, () => backups.eraseCopies(), now) };
}

const never = (): never => {
  throw new Error("Not called here");
};

const tablesOf = async (file: SqliteFile) =>
  (await file.query("select name from sqlite_schema where type = 'table' and name not like 'sqlite_%'"))
    .map(({ name }) => String(name))
    .sort();

const rows = async (data: Database) =>
  Object.fromEntries(await Promise.all(erasedTables.map(async (table) => [table, await data.count(table)])));

it("says what becomes of every table of the migrations", async () => {
  const { file } = await begun();
  // A table that is not here: decide in src/storage/erase.ts whether it is the athlete's.
  expect([...erasedTables].sort()).toEqual(await tablesOf(file));
});

it("counts what goes", async () => {
  const { data } = await begun();
  const [level] = made.achievements;
  // Of the two skills, one is achieved: the made-up one is only started.
  await data.write(save(achievements, { ...level, id: "full", skillKey: "single-under", level: 1000 }));
  expect(await readErasure(data)).toEqual({
    sessions: allSessions.size,
    records: 2,
    skills: 1,
    workouts: 2,
    nights: 2,
    movements: someMovements.filter(({ createdByAthleteId }) => createdByAthleteId !== null).length,
    draft: true,
  });
});

it("leaves only the catalogue, also once the app is opened again", async () => {
  const { sqlite, data, erase } = await begun();
  const before = await rows(data);
  expect(Object.values(before).filter((count) => count === 0)).toEqual([]);

  await erase();
  await data.close();
  const again = new Database(await openFile(sqlite));

  const fresh = new Database(await openFile(nodeSqlite()));
  await fresh.addSeed(catalogues.movements, catalogues.aliases, now);
  expect(await rows(again)).toEqual(await rows(fresh));
  const names = async (of: Database) => [...(await of.movements()).values()].map(({ name }) => name).sort();
  expect(await names(again)).toEqual(await names(fresh));
  expect(await names(again)).not.toContain(someMovements.at(-1)?.name);
});

it("removes the copies, so that a lost database is not filled from one", async () => {
  const { folder, sqlite, data, backup, erase } = await begun();
  for (const name of [COPY, SNAPSHOT, RESTORED]) await data.copyTo(join(folder, `${name}.db`));

  await erase();

  for (const name of [COPY, SNAPSHOT, RESTORED]) expect(existsSync(join(folder, `${name}.db`))).toBe(false);
  expect(existsSync(backup)).toBe(false);
  await data.close();
  await sqlite.remove(NAME);
  const again = new Database(await openFile(sqlite));
  expect(await again.count("sessions")).toBe(0);
});

it("leaves no text of what was deleted in the file", async () => {
  const { folder, data, erase } = await begun();
  const [first] = await data.all(sessions);
  if (!first) throw new Error("No session");
  await data.write(save(sessions, { ...first, notes: "genou gauche douloureux" }));
  const read = () => readFileSync(join(folder, `${NAME}.db`)).includes("genou gauche douloureux");
  expect(read()).toBe(true);

  await erase();

  expect(read()).toBe(false);
});

it("erases nothing when the database refuses one statement", async () => {
  const { file, data, erase } = await begun();
  const before = await rows(data);
  await file.run([
    statement("create trigger refuse before delete on athletes begin select raise(abort, 'no room'); end"),
  ]);

  await expect(erase()).rejects.toThrow("no room");

  expect(await rows(data)).toEqual(before);
});

it("erases nothing of the database when a copy cannot be removed", async () => {
  const { data } = await begun();
  const before = await rows(data);

  await expect(eraseEverything(data, async () => never(), now)).rejects.toThrow();

  expect(await rows(data)).toEqual(before);
});
