import { describe, expect, it } from "vitest";
import { Database, save } from "../../src/storage/database";
import { migrations } from "../../src/storage/migrations/migrations";
import { COPY, MigrationError, NAME, NewerDatabaseError, openFile } from "../../src/storage/open";
import { type Row, type Sqlite, type SqliteFile, statement } from "../../src/storage/sqlite";
import { bookings, sessions, siteSwitches } from "../../src/storage/tables";
import { everything, held } from "./held";
import { allSessions, fill, siteSwitch, withEveryLoad } from "./made-up";
import { newSqlite } from "./node";

// These tests also run on a phone: docs/how-to/write-a-migration-of-the-app.md.

const next = migrations.length + 1;
const withNext = (...sql: string[]) => [...migrations, sql];

/** The database on the disk, closed, with a session of every form and the rest. */
async function filled(): Promise<{ sqlite: Sqlite; before: unknown }> {
  const sqlite = await newSqlite();
  const file = await openFile(sqlite);
  await fill(new Database(file));
  const before = await everything(file);
  await file.close();
  return { sqlite, before };
}

describe("Opening", () => {
  it("makes the newest version from nothing, and changes nothing the next time", async () => {
    const { sqlite, before } = await filled();
    const file = await openFile(sqlite);
    expect(await everything(file)).toEqual(before);
    expect(await file.query("pragma user_version")).toEqual([{ user_version: migrations.length }]);
    expect(await file.query("pragma foreign_keys")).toEqual([{ foreign_keys: 1 }]);
    await file.close();
  });

  it("refuses a database of a later version, and leaves it as it is", async () => {
    const { sqlite } = await filled();
    const file = await sqlite.open(NAME);
    await file.run([statement(`pragma user_version = ${next}`), statement("alter table nights add column later text")]);
    await file.close();
    const before = await held(sqlite);
    await expect(openFile(sqlite)).rejects.toThrow(NewerDatabaseError);
    expect(await held(sqlite)).toEqual(before);
  });
});

describe("A migration", () => {
  it("keeps the data, is no change of the athlete's, and leaves the copy from before", async () => {
    const { sqlite, before } = await filled();
    const file = await openFile(
      sqlite,
      withNext(
        "alter table sessions add column place text",
        "update sessions set place = 'Salle'",
        // A table made again, which others name: the way of SQLite to change a column.
        "create table made_again (id text not null primary key, name text not null, name_key text not null unique, is_lift integer not null, created_by_athlete_id text, created_at text not null, completed_at text, completion_notified_at text, completion_seen_at text, changed_at text not null default '') strict",
        "insert into made_again select * from movements",
        "drop table movements",
        "alter table made_again rename to movements",
      ),
    );
    const after = await everything(file);
    expect(after.version).toEqual([{ user_version: next }]);
    const { rows } = before as Awaited<ReturnType<typeof everything>>;
    const { sessions: placed, ...others } = after.rows;
    const { sessions: former, ...othersBefore } = rows;
    expect(others).toEqual(othersBefore);
    expect(placed).toEqual((former as object[]).map((row) => ({ ...row, place: "Salle" })));
    expect(await file.query("pragma foreign_keys")).toEqual([{ foreign_keys: 1 }]);
    // The triggers are there again.
    await file.run([statement("delete from sessions")]);
    const marks = await file.query("select row_id from deletions where table_name = 'sessions'");
    expect(marks.length).toBe(allSessions.size);
    await file.close();
    expect(await held(sqlite, COPY)).toEqual(before);
  });

  it("brings a logbook of version 7 to the switch, with its classes booked", async () => {
    const sqlite = await newSqlite();
    const former = await openFile(sqlite, migrations.slice(0, 7));
    // Today's code writes columns that came later (#1366, #1369, #1387): they are there for the time of the writing.
    await former.run([
      statement("alter table session_parts add column set_rest_seconds integer"),
      statement("alter table sessions add column adjustment text"),
      statement("alter table planned_sets add column reps_in_reserve integer"),
    ]);
    await new Database(former).write(...withEveryLoad);
    await former.run([
      statement("alter table session_parts drop column set_rest_seconds"),
      statement("alter table sessions drop column adjustment"),
      statement("alter table planned_sets drop column reps_in_reserve"),
    ]);
    const { rows: before, version } = await everything(former);
    expect(version).toEqual([{ user_version: 7 }]);
    await former.close();

    const file = await openFile(sqlite);
    const { rows: after } = await everything(file);
    // Nothing tells what those sessions were adjusted by, nor their reps in reserve. A table without a row is not in either.
    const formerSessions = (before.sessions as Row[]).map((row) => ({ ...row, adjustment: null }));
    const formerSets = (before.planned_sets as Row[]).map((row) => ({ ...row, reps_in_reserve: null }));
    const formerParts = (before.session_parts as Row[]).map((row) => ({ ...row, set_rest_seconds: null }));
    expect(after).toEqual({
      ...before,
      sessions: formerSessions,
      planned_sets: formerSets,
      session_parts: formerParts,
    });
    const database = new Database(file);
    expect((await database.all(bookings)).length).toBe(2);
    expect(await database.all(siteSwitches)).toEqual([]);
    await database.write(save(siteSwitches, siteSwitch));
    expect(await database.all(siteSwitches)).toEqual([siteSwitch]);
    await file.close();
  });

  it("keeps every load of version 10, then takes a set without one and a rest between sets", async () => {
    const sqlite = await newSqlite();
    const former = await openFile(sqlite, migrations.slice(0, 10));
    await former.run([statement("alter table session_parts add column set_rest_seconds integer")]);
    await new Database(former).write(...withEveryLoad);
    await former.run([statement("alter table session_parts drop column set_rest_seconds")]);
    const { rows: before } = await everything(former);
    await former.close();

    const file = await openFile(sqlite);
    const { rows: after } = await everything(file);
    // The times of the changes too: a migration is none of the athlete's.
    expect(after.strength_sets).toEqual(before.strength_sets);
    expect((after.strength_sets as Row[]).length).toBeGreaterThan(3);
    expect(after.session_parts).toEqual(
      (before.session_parts as Row[]).map((row) => ({ ...row, set_rest_seconds: null })),
    );
    expect(after.deletions).toEqual(before.deletions);

    const database = new Database(file);
    const session = [...allSessions.values()].find(({ parts }) =>
      parts.some((part) => part.type === "strength" && part.setRestSeconds === 90),
    );
    if (!session) throw new Error("No Force part");
    await database.write(save(sessions, session));
    expect((await database.all(sessions)).find(({ id }) => id === session.id)).toEqual(session);
    await file.close();
  });

  it("that fails halfway leaves everything as it was, and is tried again", async () => {
    const { sqlite, before } = await filled();
    const failing = [
      withNext("alter table sessions add column place text", "delete from nights", "insert into nowhere values (1)"),
      withNext("delete from sessions where rpe is null"), // its parts stay: a foreign key leads nowhere
      [...withNext("drop index ix_workouts_starts"), ["not even SQL"]],
    ];
    for (const list of failing) {
      await expect(openFile(sqlite, list)).rejects.toThrow(MigrationError);
      expect(await held(sqlite)).toEqual(before);
    }
    const file = await openFile(sqlite, withNext("alter table sessions add column place text"));
    const found = await new Database(file).all(sessions);
    expect(found.length).toBe(allSessions.size);
    await file.close();
  });

  it("that damages the database is followed by the copy", async () => {
    const { sqlite, before } = await filled();
    await expect(openFile(damaging(sqlite), withNext("drop index ix_workouts_starts"))).rejects.toThrow(MigrationError);
    expect(await held(sqlite)).toEqual(before);
  });

  it("whose copy was not put back to the end is put back at the next opening", async () => {
    const { sqlite, before } = await filled();
    const file = await openFile(sqlite, withNext("drop index ix_workouts_starts"));
    await file.close();
    await sqlite.remove(NAME);
    const again = await openFile(sqlite);
    expect(await everything(again)).toEqual(before);
    await again.close();
  });

  it("does not replace a good copy by one of a damaged database", async () => {
    const { sqlite, before } = await filled();
    await (await openFile(sqlite, withNext("drop index ix_workouts_starts"))).close();
    const unsound: Sqlite = {
      ...sqlite,
      open: async (name) => {
        const file = await sqlite.open(name);
        const query: SqliteFile["query"] = async (sql, values) =>
          name === NAME && sql === "pragma quick_check" ? [{ quick_check: "a page is lost" }] : file.query(sql, values);
        return { ...file, query };
      },
    };
    await expect(
      openFile(unsound, [...withNext("drop index ix_workouts_starts"), ["drop index ix_workouts_dismissed"]]),
    ).rejects.toThrow();
    expect(await held(sqlite, COPY)).toEqual(before);
  });
});

/** A database whose migration does its work outside a transaction, then fails. */
function damaging(sqlite: Sqlite): Sqlite {
  return {
    ...sqlite,
    open: async (name) => {
      const file = await sqlite.open(name);
      const run: SqliteFile["run"] = async (statements) => {
        if (!statements.some(({ sql }) => sql === "drop index ix_workouts_starts")) return file.run(statements);
        await file.run(statements);
        throw new Error("The disk is full");
      };
      return { ...file, run };
    },
  };
}
