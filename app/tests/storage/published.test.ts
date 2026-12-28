import { mkdtempSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { DatabaseSync } from "node:sqlite";
import { expect, it } from "vitest";
import { Database } from "../../src/storage/database";
import { migrations } from "../../src/storage/migrations/migrations";
import { NAME, openFile } from "../../src/storage/open";
import type { SqliteFile } from "../../src/storage/sqlite";
import {
  achievements,
  athletes,
  bodyWeights,
  bookings,
  brandReadings,
  dismissals,
  type Kind,
  movements,
  nights,
  records,
  sessionDrafts,
  sessionFeelings,
  sessions,
  siteCopies,
  siteSwitches,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import { fill } from "./made-up";
import { newSqlite, nodeSqlite } from "./node";

// published/ holds a filled database of each version, as SQL. The one of the newest version is written by this test when
// it does not exist, then never changes: docs/how-to/write-a-migration-of-the-app.md.

const texts = import.meta.glob<string>("./published/*.sql", { query: "?raw", import: "default", eager: true });
const newest = migrations.length;
const nameOf = (version: number) => `./published/${String(version).padStart(3, "0")}.sql`;

it(`version ${newest} is the one that was published`, async () => {
  const file = await openFile(await newSqlite());
  await fill(new Database(file));
  const dump = [...(await schema(file)), ...(await inserts(file)), `pragma user_version = ${newest}`];
  await file.close();
  // Tables, rows, then triggers: an insertion must not start one.
  const order = (sql: string) => (/^create trigger/i.test(sql) ? 1 : 0);
  await expect(
    dump
      .toSorted((a, b) => order(a) - order(b))
      .map((sql) => `${sql};\n`)
      .join(""),
  ).toMatchFileSnapshot(nameOf(newest));
});

it.each(migrations.map((_, index) => index + 1))("version %i becomes the newest one with its data", async (version) => {
  const text = texts[nameOf(version)];
  if (text === undefined) throw new Error(`${nameOf(version)} was not there: run the tests again, and commit it`);
  const folder = mkdtempSync(join(tmpdir(), "chalker-"));
  const published = new DatabaseSync(join(folder, `${NAME}.db`), { enableForeignKeyConstraints: false });
  published.exec(`begin; ${text} commit;`);
  const counts = (count: (table: string) => unknown) =>
    published
      .prepare("select name from sqlite_schema where type = 'table'")
      .all()
      .map(({ name }) => [name, count(String(name))]);
  const count = (table: string) => published.prepare(`select count(*) as n from ${table}`).get()?.n;
  const before = counts(count);

  const file = await openFile(nodeSqlite(folder));
  // Made again from nothing, the schema is the same: no published migration was changed.
  const fresh = await openFile(await newSqlite());
  expect(await schema(file)).toEqual(await schema(fresh));
  expect(await file.query("pragma foreign_key_check")).toEqual([]);
  // A migration that removes or adds rows on purpose says so here.
  const added = [
    ...(version < 2 ? [["session_drafts", 0]] : []),
    ...(version < 3 ? [["site_copies", 0]] : []),
    ...(version < 4 ? [["session_feelings", 0]] : []),
    ...(version < 5 ? [["brand_readings", 0]] : []),
    ...(version < 7 ? [["bookings", 0]] : []),
    ...(version < 8 ? [["site_switches", 0]] : []),
  ];
  expect(counts(count).toSorted()).toEqual([...before, ...added].toSorted());
  // Every row can still be read.
  const database = new Database(file);
  const kinds: readonly Kind<unknown>[] = [
    athletes,
    movements,
    sessions,
    records,
    dismissals,
    achievements,
    bodyWeights,
    wearableRecords,
    workouts,
    nights,
  ];
  for (const kind of kinds) expect((await database.all(kind)).length).toBeGreaterThan(0);
  expect(await database.all(sessionDrafts)).toHaveLength(version < 2 ? 0 : 1);
  expect(await database.all(siteCopies)).toHaveLength(version < 3 ? 0 : 1);
  expect(await database.all(sessionFeelings)).toHaveLength(version < 4 ? 0 : 2);
  expect(await database.all(brandReadings)).toHaveLength(version < 5 ? 0 : 1);
  expect(await database.all(bookings)).toHaveLength(version < 7 ? 0 : 2);
  expect(await database.all(siteSwitches)).toHaveLength(version < 8 ? 0 : 1);
  // Nothing was in max before the column (ADR 0071).
  const every = await database.all(sessions);
  const lines = every.flatMap(({ parts }) => parts.flatMap((part) => part.movements));
  expect(lines.some((line) => line.maxUnit === "cal")).toBe(version >= 6);
  // Nor was any adjustment kept (#1366).
  expect(every.some((session) => session.adjustment === "lighten")).toBe(version >= 9);
  // Nor were the reps in reserve asked (#1369).
  const reserves = every.flatMap((session) => session.plannedSets.flatMap((set) => set.repsInReserve ?? []));
  expect(new Set(reserves)).toEqual(new Set(version < 10 ? [] : [0, 5]));
  published.close();
  await fresh.close();
  await database.close();
});

const schema = async (file: SqliteFile) =>
  (
    await file.query(
      "select sql from sqlite_schema where sql is not null order by type = 'trigger', type = 'index', name",
    )
  ).map(({ sql }) => String(sql));

/** The rows, with one time for what the clock gives. */
async function inserts(file: SqliteFile): Promise<string[]> {
  const all: string[] = [];
  for (const { name } of await file.query("select name from sqlite_schema where type = 'table' order by name")) {
    const columns = (await file.query(`select name from pragma_table_info('${name}')`)).map((c) => String(c.name));
    const values = columns.map((column) =>
      ["changed_at", "deleted_at"].includes(column) ? "'''2026-01-05T08:00:00.000Z'''" : `quote(${column})`,
    );
    const rows = await file.query(`select ${values.join(" || ', ' || ")} as row from ${name} order by rowid`);
    all.push(...rows.map(({ row }) => `insert into ${name} values (${row})`));
  }
  return all;
}
