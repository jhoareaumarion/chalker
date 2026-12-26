import { describe, expect, it } from "vitest";
import aliasesFile from "../../../seed/movement-aliases.json?raw";
import { newAthlete } from "../../src/rules/athlete";
import { Decimal } from "../../src/rules/decimal";
import type { Movement } from "../../src/rules/movement";
import { movementAliasesParse } from "../../src/rules/movement-aliases";
import { newMovementCatalogue } from "../../src/rules/movement-catalogue";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session, SessionPart } from "../../src/rules/session";
import { followedTables } from "../../src/storage/changes";
import { Database, remove, save } from "../../src/storage/database";
import { newId, seededMovementId } from "../../src/storage/ids";
import { openFile } from "../../src/storage/open";
import { MOVEMENT_TABLES } from "../../src/storage/seed";
import { type SqliteFile, statement } from "../../src/storage/sqlite";
import {
  ATHLETE_ID,
  achievements,
  bodyWeights,
  dismissals,
  type Kind,
  movements,
  nights,
  records,
  sessions,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import { movement, movementCatalogue } from "../comparison/made-up";
import { allSessions, athlete, fill, record, rows, someMovements, weight, workout } from "./made-up";
import { newSqlite } from "./node";

// These tests also run on a phone: docs/how-to/write-a-migration-of-the-app.md.

const aliases = movementAliasesParse(aliasesFile, new Set(movementCatalogue.all.map((m) => m.name)));

async function filled(): Promise<{ file: SqliteFile; database: Database }> {
  const file = await openFile(await newSqlite());
  const database = new Database(file);
  await fill(database);
  return { file, database };
}

const [first, second] = [...allSessions.values()] as [Session, Session];
const later = () => new Promise((resolve) => setTimeout(resolve, 5));

describe("What is saved comes back exactly", () => {
  it("a session of every form", async () => {
    const { database } = await filled();
    for (const session of allSessions.values()) expect(await database.find(sessions, session.id)).toEqual(session);
    const all = await database.all(sessions);
    expect(all.length).toBe(allSessions.size);
    const moment = (s: Session) => `${s.performedOn} ${s.performedAt}`;
    expect(all.map(moment)).toEqual(all.map(moment).toSorted().toReversed());
    const plans = await database.all(sessions, "is_planned = 1 and performed_on >= ?", "2026-01-01");
    expect(plans.map((s) => s.id).toSorted()).toEqual(
      [...allSessions.values()]
        .filter((s) => s.isPlanned)
        .map((s) => s.id)
        .toSorted(),
    );
    await database.close();
  });

  it("the other kinds, with and without what is optional", async () => {
    const { database } = await filled();
    const same = async <T extends { id: string }>(kind: Kind<T>, expected: readonly T[]) => {
      for (const row of expected) expect(await database.find(kind, row.id)).toEqual(row);
      expect((await database.all(kind)).length).toBe(expected.length);
    };
    await same(movements, someMovements);
    await same(records, rows.records);
    await same(dismissals, rows.dismissals);
    await same(achievements, rows.achievements);
    await same(bodyWeights, rows.bodyWeights);
    await same(wearableRecords, rows.wearableRecords);
    await same(workouts, rows.workouts);
    await same(nights, rows.nights);
    expect(await database.athlete()).toEqual(athlete);
    expect((await database.movements()).get(record.movementId)?.name).toBe("Back squat");
    await database.close();
  });

  it("loads that a number would not keep", async () => {
    const { database } = await filled();
    for (const load of ["0.1", "7.4999999999999999999999999999", "102.50", "33.333333333333333333333333333", "500"]) {
      const loadKg = Decimal.of(load);
      await database.write(save(records, { ...record, loadKg }));
      const found = await database.find(records, record.id);
      expect(found?.loadKg).toEqual(loadKg);
      expect(found?.loadKg.equals(loadKg)).toBe(true);
    }
    await database.close();
  });

  it("what a watch sent, however long", async () => {
    const { database } = await filled();
    const data = JSON.stringify({ samples: "142,".repeat(1_500_000) });
    const long = { ...rows.wearableRecords[0], data };
    await database.write(save(wearableRecords, long));
    const found = await database.find(wearableRecords, long.id);
    expect(found?.data.length).toBe(data.length);
    expect(found?.data === data).toBe(true);
    await database.close();
  });

  it("the settings of an athlete who has chosen nothing", async () => {
    const database = new Database(await openFile(await newSqlite()));
    expect(await database.athlete()).toEqual(newAthlete());
    await database.close();
  });
});

describe("Writing", () => {
  it("a session saved again has its new parts, and keeps what is linked to it", async () => {
    const { database } = await filled();
    const parts = second.parts.map((part): SessionPart => ({ ...part, id: newId(), movements: [] }));
    const saved: Session = { ...first, rpe: 8, parts };
    await database.write(save(sessions, saved));
    expect(await database.find(sessions, first.id)).toEqual(saved);
    expect((await database.find(records, record.id))?.sessionId).toBe(first.id);
    expect((await database.find(workouts, workout.id))?.sessionId).toBe(first.id);
    await database.close();
  });

  it("a session goes with its records, and leaves its workout", async () => {
    const { file, database } = await filled();
    await database.write(remove(sessions, first.id), remove(sessions, second.id));
    expect(await database.find(sessions, first.id)).toBe(null);
    expect(await database.find(records, record.id)).toBe(null);
    expect((await database.all(workouts)).map((w) => [w.sessionId, w.dismissedSessionId])).toEqual([
      [null, null],
      [null, null],
    ]);
    const orphans = "select id from session_parts where session_id not in (select id from sessions)";
    expect(await file.query(orphans)).toEqual([]);
    await database.close();
  });

  it("is all or nothing", async () => {
    const { file, database } = await filled();
    const before = await content(file);
    const session = { ...first, id: newId(), parts: [], plannedSets: [] };
    const linked = { ...record, id: newId(), sessionId: session.id };
    const refused = [
      save(workouts, { ...workout, sessionId: "a session that does not exist" }),
      save(records, { ...record, id: newId(), loadKg: Decimal.of("500.01") }),
      save(records, { ...record, id: newId(), performedOn: "2026-02-30" }),
      save(records, { ...record, id: newId(), createdAt: "2026-02-20T10:00:00+01:00" }),
      save(bodyWeights, { ...weight, id: newId() }), // another weight typed for the same day
      save(sessions, { ...first, rpe: 11 }),
      remove(movements, record.movementId), // which sessions use
    ];
    for (const change of refused) {
      await expect(database.write(save(sessions, session), save(records, linked), change)).rejects.toThrow();
      expect(await content(file)).toEqual(before);
    }
    await database.write(save(sessions, session), save(records, linked), []);
    expect(await database.find(records, linked.id)).toEqual(linked);
    await database.write();
    await database.close();
  });

  it("no change comes between two queries of a session", async () => {
    const { database } = await filled();
    const changed: Session = { ...first, notes: "Après", parts: [] };
    const [before, , after] = await Promise.all([
      database.find(sessions, first.id),
      database.write(save(sessions, changed)),
      database.find(sessions, first.id),
    ]);
    expect(before).toEqual(first);
    expect(after).toEqual(changed);
    await database.close();
  });
});

describe("The time of a change and the mark of a deletion", () => {
  const time = /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z$/;
  // Those that others belong to, or name, come after them.
  const tables = followedTables.toReversed().toSorted((a, b) => Number(a === "movements") - Number(b === "movements"));

  it("for every table", async () => {
    const { file, database } = await filled();
    const all = await file.query("select name from sqlite_schema where type = 'table' and name <> 'deletions'");
    // What is typed, and what this phone copied from the site and read from the brands and its calendar: no other device is to have them.
    const own = ["session_drafts", "site_copies", "site_switches", "brand_readings", "bookings"];
    expect(all.map(({ name }) => String(name)).toSorted()).toEqual([...followedTables, ...own].toSorted());
    for (const table of tables) {
      const read = () => file.query(`select id, changed_at from ${table} order by id`);
      const before = await read();
      expect(before.length > 0).toBe(true);
      for (const row of before) expect(time.test(String(row.changed_at))).toBe(true);

      await later();
      await file.run([statement(`update ${table} set id = id where id = ?`, before[0]?.id ?? null)]);
      const after = await read();
      expect(String(after[0]?.changed_at) > String(before[0]?.changed_at)).toBe(true);
      expect(after.slice(1)).toEqual(before.slice(1));

      await file.run([statement(`delete from ${table}`)]);
      const marks = await file.query(
        `select row_id, deleted_at from deletions where table_name = ? and row_id in (${before.map(() => "?")}) order by row_id`,
        [table, ...before.map(({ id }) => id ?? null)],
      );
      expect(marks.map((mark) => mark.row_id)).toEqual(before.map(({ id }) => id));
      for (const mark of marks) expect(time.test(String(mark.deleted_at))).toBe(true);
    }
    await fill(database); // the same rows are back, and none of them is deleted any more
    for (const table of tables) {
      expect(
        await file.query(`select id from ${table} join deletions on table_name = '${table}' and row_id = id`),
      ).toEqual([]);
    }
    await database.close();
  });

  it("what a deletion does to other rows counts too", async () => {
    const { file, database } = await filled();
    const changed = async () =>
      String((await file.query("select changed_at from workouts where id = ?", [workout.id]))[0]?.changed_at);
    const before = await changed();
    await later();
    await database.write(remove(sessions, first.id));
    expect((await changed()) > before).toBe(true);
    const marked = async (id: string) =>
      (await file.query("select table_name from deletions where row_id = ?", [id])).map((row) => row.table_name);
    expect(await marked(record.id)).toEqual(["rep_max_records"]);
    for (const part of first.parts) expect(await marked(part.id)).toEqual(["session_parts"]);
    await database.close();
  });
});

describe("The movements of the seed", () => {
  const now = "2026-12-24T08:00:00.000Z";

  it("are added once, with the same ids on every phone", async () => {
    const phone = new Database(await openFile(await newSqlite()));
    await phone.addSeed(movementCatalogue, aliases, now);
    const added = await phone.all(movements);
    expect(added.length).toBe(movementCatalogue.all.length);
    const squat = added.find((m) => m.nameKey === "back squat");
    expect(squat).toEqual({
      ...movement("Back squat"),
      // Never another one: the sessions of the phones name it.
      id: "baca925a-24f4-8b43-a147-a45aad698266",
      createdAt: now,
    });
    await phone.addSeed(movementCatalogue, aliases, "2027-01-01T08:00:00.000Z");
    expect(await phone.all(movements)).toEqual(added);
    await phone.close();
  });

  it("leave a movement of the athlete with the same name as it is", async () => {
    const { database } = await filled();
    const own = someMovements.at(-1);
    const seed = movementCatalogue.all[0];
    if (!own || !seed) throw new Error("No movement");
    await database.addSeed(newMovementCatalogue([{ ...seed, name: "Tirage du Mercredi" }]), aliases, now);
    expect(await database.find(movements, own.id)).toEqual(own);
    expect((await database.all(movements)).length).toBe(someMovements.length);
    await database.close();
  });
});

describe("The movements the athlete added, with the sessions that use them", () => {
  const now = "2026-12-24T08:00:00.000Z";
  const lift = (id: string, name: string): Movement => ({
    ...movement("Back squat"),
    id,
    name,
    nameKey: name.toLowerCase(),
    createdByAthleteId: ATHLETE_ID,
    completedAt: null,
  });

  /** Every table that names a movement, naming `id`. */
  function using(id: string) {
    const blank = { notes: null, rpe: null, durationSeconds: null, durationSource: null, areaKey: null };
    const session: Session = {
      ...blank,
      id: newId(),
      performedOn: "2026-12-01",
      performedAt: "18:00:00",
      createdAt: now,
      updatedAt: now,
      isPlanned: false,
      plannedSkills: [],
      plannedLifts: [id],
      remindedBeforeAt: null,
      remindedAfterAt: null,
      plannedSets: [
        {
          id: newId(),
          position: 0,
          movementId: id,
          reps: 3,
          loadKg: null,
          pair: false,
          seconds: null,
          heldSeconds: null,
          isWarmup: false,
        },
      ],
      parts: [...allSessions.values()]
        .flatMap((s) => s.parts)
        .filter((part) => part.type === "strength")
        .slice(0, 1)
        .map((part) => ({
          ...part,
          id: newId(),
          position: 0,
          sets: part.sets.slice(0, 1).map((set) => ({ ...set, id: newId(), position: 0, movementId: id })),
          movements: [...allSessions.values()]
            .flatMap((s) => s.parts)
            .flatMap((p) => p.movements)
            .slice(0, 1)
            .map((line) => ({ ...line, id: newId(), position: 0, setPosition: 0, movementId: id, quantities: [] })),
        })),
    };
    return session;
  }

  const newRecord = (movementId: string): RepMaxRecord => ({ ...record, id: newId(), movementId, sessionId: null });
  const dismissal = (movementId: string, reps: number, createdAt: string) => ({
    id: newId(),
    movementId,
    reps,
    estimateKg: Decimal.of("80"),
    createdAt,
  });

  /** Where `id` is named, table by table. */
  async function named(file: SqliteFile, id: string) {
    const counts: number[] = [];
    for (const table of MOVEMENT_TABLES) {
      counts.push((await file.query(`select id from ${table} where movement_id = ?`, [id])).length);
    }
    counts.push((await file.query("select id from sessions where instr(planned_lifts, ?) > 0", [id])).length);
    return counts;
  }

  async function empty() {
    const file = await openFile(await newSqlite());
    return { file, database: new Database(file) };
  }

  it("every table that names a movement is moved", async () => {
    const { file, database } = await empty();
    const found: string[] = [];
    for (const table of followedTables) {
      const keys = await file.query(`select "table" as target from pragma_foreign_key_list('${table}')`);
      if (keys.some((key) => key.target === "movements")) found.push(table);
    }
    expect(found.toSorted()).toEqual([...MOVEMENT_TABLES].toSorted());
    await database.close();
  });

  it("added, then completed: the same movement, and nothing else changes", async () => {
    const { file, database } = await empty();
    const added = lift("own", "front squat");
    await database.write(save(movements, added), save(sessions, using("own")), save(records, newRecord("own")));
    const before = await content(file);
    await later();
    await database.addSeed(movementCatalogue, aliases, now);
    expect(await database.find(movements, "own")).toEqual({ ...added, completedAt: now });
    const after = await content(file);
    for (const table of followedTables.filter((t) => t !== "movements")) expect(after[table]).toEqual(before[table]);
    await database.close();
  });

  it("renamed: it keeps its id, and so its sessions", async () => {
    const { file, database } = await empty();
    await database.write(save(movements, lift("own", "Squat arrière")), save(sessions, using("own")));
    await database.addSeed(movementCatalogue, aliases, now);
    expect(await database.find(movements, "own")).toEqual({
      ...lift("own", "Back squat"),
      nameKey: "back squat",
      completedAt: now,
    });
    expect(await named(file, "own")).toEqual([1, 1, 1, 0, 0, 1]);
    expect((await database.all(movements)).length).toBe(movementCatalogue.all.length);
    await database.close();
  });

  it("merged: everything that named it names the movement of the seed", async () => {
    const { file, database } = await empty();
    await database.addSeed(movementCatalogue, aliases, now);
    const squat = (await database.all(movements, "name_key = 'back squat'"))[0];
    if (!squat) throw new Error("No squat");
    const session = using("own");
    const both = { ...using(squat.id), plannedLifts: ["own", "other", squat.id] };
    const newer = "2026-12-20T08:00:00.000Z";
    const older = "2026-12-10T08:00:00.000Z";
    const kept = [dismissal("own", 1, newer), dismissal(squat.id, 3, newer), dismissal("own", 5, older)];
    const beaten = [dismissal(squat.id, 1, older), dismissal("own", 3, older)];
    await database.write(
      save(movements, lift("own", "Squat arrière")),
      save(sessions, session),
      save(sessions, both),
      save(records, newRecord("own")),
      save(records, newRecord(squat.id)),
      ...[...kept, ...beaten].map((row) => save(dismissals, row)),
    );
    await later();
    await database.addSeed(movementCatalogue, aliases, "2027-01-01T08:00:00.000Z");

    expect(await database.find(movements, "own")).toBe(null);
    expect(await named(file, "own")).toEqual([0, 0, 0, 0, 0, 0]);
    expect(await named(file, squat.id)).toEqual([2, 2, 2, 2, 3, 2]);
    expect((await database.find(sessions, session.id))?.plannedLifts).toEqual([squat.id]);
    expect((await database.find(sessions, both.id))?.plannedLifts).toEqual([squat.id, "other"]);
    expect((await database.find(sessions, both.id))?.updatedAt).toBe(now);
    expect((await database.all(dismissals)).map((d) => d.id).toSorted()).toEqual(kept.map((d) => d.id).toSorted());
    expect(await database.find(movements, squat.id)).toEqual(squat);
    await database.close();
  });

  it("all or nothing", async () => {
    const { file, database } = await empty();
    await database.write(
      save(movements, lift("own", "front squat")),
      save(movements, lift("lost", "Squat arrière")),
      save(movements, lift("kept", "Back squat")),
      save(sessions, using("lost")),
    );
    await file.run([statement("create trigger no before delete on movements begin select raise(abort, 'no'); end")]);
    const before = await content(file);
    await expect(database.addSeed(movementCatalogue, aliases, now)).rejects.toThrow();
    expect(await content(file)).toEqual(before);
    await database.close();
  });

  it("writes nothing when nothing changes", async () => {
    const { file, database } = await empty();
    await database.write(save(movements, lift("own", "Squat arrière")), save(movements, lift("other", "Inconnu")));
    await database.addSeed(movementCatalogue, aliases, now);
    const before = await content(file);
    let runs = 0;
    const counted = new Database({ ...file, run: async () => void runs++ });
    await counted.addSeed(movementCatalogue, aliases, "2027-01-01T08:00:00.000Z");
    expect(runs).toBe(0);
    expect(await content(file)).toEqual(before);
    await database.close();
  });

  it("a name of the seed used again gets a movement of its own", async () => {
    const { database } = await empty();
    const id = await seededMovementId("back squat");
    await database.write(save(movements, { ...lift(id, "Tirage du mercredi"), createdByAthleteId: null }));
    await database.addSeed(movementCatalogue, aliases, now);
    expect((await database.find(movements, id))?.name).toBe("Tirage du mercredi");
    expect((await database.all(movements, "name_key = 'back squat'")).length).toBe(1);
    await database.close();
  });
});

it("An id is a UUID, and one made later comes after", async () => {
  const form = (version: number) =>
    new RegExp(`^[0-9a-f]{8}-[0-9a-f]{4}-${version}[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$`);
  const one = newId();
  await later();
  const two = newId();
  expect(form(7).test(one)).toBe(true);
  expect(two > one).toBe(true);
  expect(form(8).test(await seededMovementId("back squat"))).toBe(true);
});

/** Every row of every table. */
async function content(file: SqliteFile) {
  const all: Record<string, unknown> = {};
  for (const table of [...followedTables, "deletions"]) all[table] = await file.query(`select * from ${table}`);
  return all;
}
