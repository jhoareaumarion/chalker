import { describe, expect, it } from "vitest";
import { runDraft } from "../../src/data/sessionDrafts";
import { Decimal } from "../../src/rules/decimal";
import { entriesSince } from "../../src/site-copy/check";
import { type CopyProblem, type CopySource, type CopyStep, makeCopy } from "../../src/site-copy/copy";
import { followedTables } from "../../src/storage/changes";
import { Database, save } from "../../src/storage/database";
import { newId, seededMovementId } from "../../src/storage/ids";
import { COPY, IMPORTED, NAME, openFile, openImported, removeUnfinished } from "../../src/storage/open";
import { type Sqlite, type SqliteFile, statement } from "../../src/storage/sqlite";
import {
  ATHLETE_ID,
  achievements,
  bodyWeights,
  dismissals,
  nights,
  records,
  sessionDrafts,
  sessions,
  siteCopies,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import { everything, held } from "../storage/held";
import { fill, record, weight } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { archived, copyCatalogues, exported, type Loose, pieces, siteOf } from "./made-up-site";

const never = new AbortController().signal;
const copyFrom = (sqlite: Sqlite, source: CopySource, onStep: (step: CopyStep) => void = () => {}, signal = never) =>
  makeCopy(source, sqlite, copyCatalogues, onStep, signal);

/** The database that was made aside. */
async function aside(sqlite: Sqlite) {
  const file = await sqlite.open(IMPORTED);
  return { file, database: new Database(file) };
}

/** A row of the app in the form of the export. */
const plainly = (value: Loose): Loose => {
  if (value instanceof Decimal) return value.toString();
  if (Array.isArray(value)) return value.map(plainly);
  if (typeof value !== "object" || value === null) return value;
  return Object.fromEntries(Object.entries(value).map(([key, one]) => [key, plainly(one)]));
};

const BACK_SQUAT = "01900000-0000-7000-8000-000000000001";
const WALL_BALL = "01900000-0000-7000-8000-000000000002";
const PULL_UP = "01900000-0000-7000-8000-000000000004";
/** « Back squats », which the athlete added: the app knows that it is Back squat. */
const SQUATS = "01900000-0000-7000-8000-000000000005";
const PLAN = "01900000-0000-7000-8000-000000000006";

describe("What the server really answers", () => {
  it("comes into the database with every property of every row, and matches", async () => {
    const sqlite = await newSqlite();
    const { source } = siteOf();
    const copy = await copyFrom(sqlite, source);
    expect(copy?.differences).toEqual([]);

    const { file, database } = await aside(sqlite);
    const ids = new Map<string, string>([
      [BACK_SQUAT, await seededMovementId("back squat")],
      [SQUATS, await seededMovementId("back squat")], // merged
      [WALL_BALL, await seededMovementId("wall ball")],
      [PULL_UP, await seededMovementId("pull-up")],
    ]);
    /** With the ids of the app: nothing else may differ. */
    const here = (value: Loose): Loose => {
      if (typeof value === "string") return ids.get(value) ?? value;
      if (Array.isArray(value)) return value.map(here);
      if (typeof value !== "object" || value === null) return value;
      return Object.fromEntries(Object.entries(value).map(([key, one]) => [key, here(one)]));
    };
    const document = here(exported());
    document.sessions.find((s: Loose) => s.id === PLAN).plannedLifts.pop(); // named twice, once merged
    const byId = (rows: Loose) => Object.fromEntries(rows.map((row: Loose) => [row.id, plainly(row)]));
    const same = async (list: string, kind: Loose, expected = document[list]) =>
      expect(byId(await database.all(kind))).toEqual(byId(expected));
    expect(document.sessions.length).toBe(4);
    await same("sessions", sessions);
    await same("records", records);
    await same("dismissals", dismissals);
    await same("achievements", achievements);
    await same("bodyWeights", bodyWeights);
    await same("workouts", workouts);
    await same("nights", nights);
    await same("wearableRecords", wearableRecords, archived().wearableRecords);
    expect(plainly(await database.athlete())).toEqual(document.athlete);

    expect(await file.query("pragma foreign_key_check")).toEqual([]);
    expect(await file.query("select * from deletions")).toEqual([]);
    const { given, ...kept } = copy ?? { given: undefined };
    expect(given).toEqual(document.copy ? { copy: document.copy, exportedAt: document.exportedAt } : null);
    expect(await database.all(siteCopies)).toEqual([kept]);
    await database.close();
  });

  it("brings the movements of the athlete, matched by name with those of the catalogue", async () => {
    const sqlite = await newSqlite();
    const copy = await copyFrom(sqlite, siteOf().source);
    const { database } = await aside(sqlite);
    const all = await database.movements();
    const named = (name: string) => [...all.values()].filter((m) => m.name === name);

    // Theirs, and that of another athlete whom nothing names.
    expect(named("Added By a").map((m) => [m.id, m.createdByAthleteId])).toEqual([
      ["01900000-0000-7000-8000-00000000000a", ATHLETE_ID],
    ]);
    expect(named("Added By b").map((m) => [m.id, m.createdByAthleteId])).toEqual([
      ["01900000-0000-7000-8000-00000000000b", null],
    ]);
    // Added by the athlete before the catalogue had it: still theirs, with the id every phone gives it.
    expect(named("Pull-up")).toEqual([
      {
        id: await seededMovementId("pull-up"),
        name: "Pull-up",
        nameKey: "pull-up",
        isLift: false,
        createdByAthleteId: ATHLETE_ID,
        createdAt: "2025-01-01T08:00:00.000Z",
        completedAt: "2026-01-10T08:00:00.000Z",
        completionNotifiedAt: null,
        completionSeenAt: null,
      },
    ]);
    // Known by another name: merged, as at each opening. The plan names it once.
    expect(named("Back squats")).toEqual([]);
    const backSquat = await seededMovementId("back squat");
    expect((await database.find(sessions, PLAN))?.plannedLifts).toEqual([
      backSquat,
      "01900000-0000-7000-8000-00000000000a",
    ]);
    expect((await database.all(records, "movement_id = ?", backSquat)).length).toBe(3);
    expect(all.size).toBe(copyCatalogues.movements.all.length + 2);
    expect(copy?.figures).toEqual({
      sessions: 4,
      records: 4,
      prs: 2, // 3 on the site: two of them are now of one lift
      skills: 0,
      totalKg: "807.5",
      addedMovements: 2,
      watch: 2,
    });

    // The next opening finds nothing to complete.
    await database.close(); // a phone has one connection to a file
    const again = await aside(sqlite);
    const before = await everything(again.file);
    await again.database.addSeed(copyCatalogues.movements, copyCatalogues.aliases, "2027-01-01T08:00:00.000Z");
    expect(await everything(again.file)).toEqual(before);
    await again.database.close();
  });

  it("tells what it receives, up to the end", async () => {
    const steps: CopyStep[] = [];
    await copyFrom(await newSqlite(), siteOf().source, (step) => steps.push(step));
    const downloads = steps.filter((s) => s.step === "download");
    expect(downloads.every((s, at) => s.done <= s.total && s.done > (downloads[at - 1]?.done ?? 0))).toBe(true);
    expect(steps.at(-1)).toEqual({ step: "check" });
  });
});

describe("The check", () => {
  const differences = async (change: (document: Loose) => void, archive?: Loose[]) => {
    const document = exported();
    change(document);
    return (await copyFrom(await newSqlite(), siteOf(document, archive).source))?.differences;
  };

  it("names a PR that did not come", async () => {
    expect(await differences((d) => d.records.splice(1, 1))).toEqual([
      { area: "records", site: "4", here: "3", unit: null, missing: [], changed: [] },
      { area: "loads", site: "1175", here: "1072.5", unit: "kg", missing: [], changed: [] },
    ]);
    const missing = await differences((d) => {
      d.records = d.records.filter((r: Loose) => r.movementId !== PULL_UP);
    });
    expect(missing?.find((d) => d.area === "prs")).toEqual({
      area: "prs",
      site: "3",
      here: "2",
      unit: null,
      missing: ["Pull-up, 1RM"],
      changed: [],
    });
  });

  it("sees a load, a date and a level that changed on the way", async () => {
    expect(
      await differences((d) => {
        for (const r of d.records) if (r.movementId === PULL_UP) r.loadKg = "20.01";
      }),
    ).toEqual([
      { area: "prs", site: "3", here: "3", unit: null, missing: [], changed: ["Pull-up, 1RM"] },
      { area: "loads", site: "1175", here: "1175.01", unit: "kg", missing: [], changed: [] },
    ]);
    expect(
      await differences((d) => {
        for (const r of d.records) if (r.movementId === PULL_UP) r.performedOn = "2026-01-11";
      }),
    ).toEqual([{ area: "prs", site: "3", here: "3", unit: null, missing: [], changed: ["Pull-up, 1RM"] }]);
    expect(await differences((d) => (d.achievements[0].level = 2))).toEqual([
      { area: "skills", site: "0", here: "0", unit: null, missing: [], changed: ["Ring row"] },
    ]);
  });

  it("sees rows that did not come, at every depth", async () => {
    const strength = (d: Loose) => d.sessions.flatMap((s: Loose) => s.parts).find((p: Loose) => p.type === "strength");
    const areas = async (change: (d: Loose) => void) => (await differences(change))?.map((d) => d.area);
    expect(await areas((d) => strength(d).sets.pop())).toEqual(["content", "loads"]);
    expect(await areas((d) => d.nights.pop())).toEqual(["watch"]);
    expect(await areas((d) => d.bodyWeights.pop())).toEqual(["weights"]);
    expect(await areas((d) => d.dismissals.pop())).toEqual(["dismissals"]);
    expect(await areas((d) => d.achievements.pop())).toEqual(["skills"]);
    expect(await areas((d) => d.wearableRecords.pop())).toEqual(["archive"]);
    expect(await areas((d) => d.sessions.pop())).toEqual(["sessions"]);
  });

  it("does not take a tree of skills that has grown for a difference", async () => {
    expect(
      await differences((d) => {
        d.check.skills = d.check.skills.filter((s: Loose) => s.state !== "available");
        d.check.skills[1].state = "available";
      }),
    ).toEqual([]);
  });
});

describe("The archive of the watches", () => {
  const record = (n: number, fetchedAt = "2026-01-10T08:00:00.000Z") => ({
    ...archived().wearableRecords[0],
    id: `01900000-0000-7000-b000-${String(n).padStart(12, "0")}`,
    sourceId: `made-up-${n}`,
    fetchedAt,
  });
  const listing = (all: Loose[]) => {
    const document = exported();
    document.wearableRecords = all.map(({ id, fetchedAt }) => ({ id, fetchedAt }));
    document.check.counts.wearable_records = all.length;
    return document;
  };
  const five = [1, 2, 3, 4, 5].map((n) => record(n));
  const kept = async (sqlite: Sqlite) => {
    const { database } = await aside(sqlite);
    const all = (await database.all(wearableRecords)).map(({ id, fetchedAt }) => `${id.slice(-1)} ${fetchedAt}`);
    await database.close();
    return all.toSorted();
  };

  it("comes in parts, and what the list does not have is ignored", async () => {
    const sqlite = await newSqlite();
    const site = siteOf(listing(five), [...five, record(6), record(0)]);
    expect((await copyFrom(sqlite, site.source))?.differences).toEqual([]);
    expect(site.paths.length).toBe(4);
    expect(await kept(sqlite)).toEqual(five.map((r) => `${r.id.slice(-1)} ${r.fetchedAt}`));
  });

  it("that changes on the way is asked again with the export, but for what came", async () => {
    const sqlite = await newSqlite();
    const later = "2026-01-10T09:00:00.000Z";
    // Read again by the site, and one gone, once the first export is made.
    const now = [record(1), record(2), record(3, later), record(5)];
    const [first, second] = [siteOf(listing(five), now), siteOf(listing(now), now)];
    const paths: string[] = [];
    const source: CopySource = {
      read: (path) => {
        paths.push(path);
        const { read } = paths.filter((p) => p === "/export").length < 2 ? first.source : second.source;
        return read(path);
      },
    };
    expect((await copyFrom(sqlite, source))?.differences).toEqual([]);
    expect(await kept(sqlite)).toEqual(now.map((r) => `${r.id.slice(-1)} ${r.fetchedAt}`));
    // The second time, from the one that changed only.
    expect(paths.slice(paths.lastIndexOf("/export") + 1)).toEqual([
      "/export/wearable-records?after=01900000-0000-7000-b000-000000000002",
    ]);
  });

  it("that never stands still ends the copy", async () => {
    const site = siteOf(listing(five), five.slice(1));
    await expect(problemOf(site.source)).resolves.toBe("unreadable");
    expect(site.paths.filter((p) => p === "/export").length).toBe(3);
  });
});

async function problemOf(source: CopySource, sqlite?: Sqlite, onStep?: (step: CopyStep) => void) {
  return copyFrom(sqlite ?? (await newSqlite()), source, onStep).then(
    () => "none" as const,
    (error: { problem?: CopyProblem }) => error.problem,
  );
}

describe("A copy that fails", () => {
  const answering = (text: string): CopySource => ({ read: () => pieces(text) });
  const text = JSON.stringify(exported());

  it("says why, and leaves nothing", async () => {
    const cases: [CopySource, CopyProblem][] = [
      [answering(text.slice(0, -1)), "network"],
      [answering(text.slice(0, 9000)), "network"],
      [answering(""), "network"],
      [answering("<!doctype html><title>Chalker</title>"), "unreadable"],
      [answering("{}"), "unreadable"],
      [answering('{"error":"not_found"}'), "unreadable"],
      [answering('{"format":2,"anything":{}}'), "version"],
      [answering('{"format":"1"}'), "unreadable"],
      [answering(text.replace('"nights":[', '"sleep":[')), "unreadable"],
      [answering(text.replace('"reps":3,', "")), "unreadable"],
      [answering(text.replace('"performedOn":"2026-01-06"', '"performedOn":"6 janvier"')), "unreadable"],
      [answering(text.replaceAll('"loadKg":"102.5"', '"loadKg":"lourd"')), "unreadable"],
    ];
    for (const [source, problem] of cases) {
      const sqlite = await newSqlite();
      expect(await problemOf(source, sqlite)).toBe(problem);
      const left = await sqlite.open(IMPORTED);
      expect(await left.query("select name from sqlite_schema")).toEqual([]);
      await left.close();
    }
  });

  it("because the phone is full says so", async () => {
    const sqlite = await newSqlite();
    const full: Sqlite = {
      ...sqlite,
      open: async (name) => {
        const file = await sqlite.open(name);
        const run: SqliteFile["run"] = async (statements) => {
          if (statements.some(({ sql }) => sql.startsWith("insert into nights"))) {
            throw new Error("Failed in executeSet: database or disk is full (code 13 SQLITE_FULL)");
          }
          return file.run(statements);
        };
        return { ...file, run };
      },
    };
    expect(await problemOf(siteOf().source, full)).toBe("full");
  });

  it("because it was stopped gives the reason, whenever it is", async () => {
    for (const when of [1, 40, 80, "check"] as const) {
      const sqlite = await newSqlite();
      const stop = new AbortController();
      let steps = 0;
      const onStep = ({ step }: CopyStep) => {
        if (++steps === when || step === when) stop.abort(new Error("stopped"));
      };
      await expect(copyFrom(sqlite, siteOf().source, onStep, stop.signal)).rejects.toThrow("stopped");
      const left = await sqlite.open(IMPORTED);
      expect(await left.query("select name from sqlite_schema")).toEqual([]);
      await left.close();
    }
  });

  it("because the logbook is empty is not a failure", async () => {
    const document = exported();
    for (const table of Object.keys(document.check.counts)) document.check.counts[table] = 0;
    const { source, paths } = siteOf(document);
    expect(await copyFrom(await newSqlite(), source)).toBe(null);
    expect(paths).toEqual(["/export"]);
  });
});

describe("In place", () => {
  it("everything of the app gives way to the copy, and the triggers go on", async () => {
    const sqlite = await newSqlite();
    const file = await openFile(sqlite);
    const database = new Database(file);
    await fill(database);
    await database.copyTo((await emptied(sqlite, COPY)).path);
    await copyFrom(sqlite, siteOf().source);
    const copied = await held(sqlite, IMPORTED);

    await database.replaceWith(sqlite, IMPORTED);
    expect(await everything(file)).toEqual(copied);
    // The same connection goes on, foreign keys and marks of deletion included.
    expect((await file.query("pragma foreign_keys"))[0]?.foreign_keys).toBe(1);
    await file.run([statement("delete from nights")]);
    expect((await file.query("select * from deletions")).length).toBe(1);
    await database.close();
    // Nothing is left of the former logbook, nor of what was made aside.
    for (const name of [COPY, IMPORTED]) {
      const left = await sqlite.open(name);
      expect(await left.query("select name from sqlite_schema")).toEqual([]);
      await left.close();
      await sqlite.remove(name);
    }
    await (await openFile(sqlite)).close();
  });

  it("a failure leaves everything as it was", async () => {
    const sqlite = await newSqlite();
    const file = await openFile(sqlite);
    const database = new Database(file);
    await fill(database);
    const before = await everything(file);
    await copyFrom(sqlite, siteOf().source);
    // A table that holds what the tables of the app refuse: the transaction fails near its end.
    const made = await sqlite.open(IMPORTED);
    await made.runAlone(statement("pragma ignore_check_constraints = on"));
    await made.run([statement("update workouts set provider = 'other'")]);
    await made.close();
    await expect(database.replaceWith(sqlite, IMPORTED)).rejects.toThrow();
    expect(await everything(file)).toEqual(before);
    expect((await file.query("pragma foreign_keys"))[0]?.foreign_keys).toBe(1);
    // One of another version is not even tried.
    const older = await sqlite.open(IMPORTED);
    await older.run([statement("pragma user_version = 1")]);
    await older.close();
    await expect(database.replaceWith(sqlite, IMPORTED)).rejects.toThrow();
    expect(await everything(file)).toEqual(before);
    await database.close();
    expect((await held(sqlite, NAME)).rows).toEqual(before.rows);
  });
});

it("what was aside when the app was stopped is deleted at the next opening", async () => {
  const sqlite = await newSqlite();
  const file = await openImported(sqlite);
  const database = new Database(file);
  await fill(database);
  await database.close();
  await removeUnfinished(sqlite);
  const left = await sqlite.open(IMPORTED);
  expect((await left.query("select name from sqlite_schema")).length).toBe(0);
  await left.close();
});

async function emptied(sqlite: Sqlite, name: string) {
  await sqlite.remove(name);
  const file = await sqlite.open(name);
  await file.close();
  await sqlite.remove(name);
  return file;
}

describe("What was noted in the app since", () => {
  it("is counted, and nothing that the copy brought", async () => {
    const sqlite = await newSqlite();
    const database = new Database(await openFile(sqlite));
    const copy = await copyFrom(sqlite, siteOf().source);
    await database.replaceWith(sqlite, IMPORTED);
    const since = copy?.copiedAt ?? "";
    const count = () => entriesSince(database, since);
    expect(await count()).toMatchObject({ sessions: 0, others: 0, drafts: 0, run: false });
    await new Promise((resolve) => setTimeout(resolve, 5));
    const now = new Date().toISOString();

    // What the app does by itself: a PR announced, a workout associated.
    const [first] = await database.all(records);
    const [workout] = await database.all(workouts);
    if (!first || !workout) throw new Error("The copy has none");
    await database.write(save(records, { ...first, notifiedAt: now }), save(workouts, { ...workout, device: null }));
    expect(await count()).toMatchObject({ sessions: 0, others: 0, drafts: 0, run: false });

    const [session] = await database.all(sessions, "is_planned = 0");
    if (!session) throw new Error("The copy has none");
    const empty = { ...session, parts: [], plannedSets: [], createdAt: now, updatedAt: now };
    const { movementId } = first;
    await database.write(
      save(sessions, { ...empty, id: newId() }),
      save(sessions, { ...empty, id: "noted-here" }),
      // The record of a session noted here goes with it; the other is one more.
      save(records, { ...record, id: newId(), movementId, sessionId: "noted-here", createdAt: now, updatedAt: now }),
      save(records, { ...record, id: newId(), movementId, sessionId: null, createdAt: now, updatedAt: now }),
      save(bodyWeights, { ...weight, id: newId(), measuredOn: "2027-01-01", createdAt: now, updatedAt: now }),
    );
    expect(await count()).toMatchObject({ sessions: 2, others: 2, drafts: 0, run: false });
    // One of the copy, corrected.
    await database.write(save(sessions, { ...session, rpe: 9, updatedAt: now }));
    expect(await count()).toMatchObject({ sessions: 2, others: 3, drafts: 0, run: false });
    // A session being typed has no time: the copy erases it whenever it was begun.
    await database.write(save(sessionDrafts, { id: "new", content: "{}" }));
    expect(await count()).toMatchObject({ sessions: 2, others: 3, drafts: 1, run: false });
    await database.write(save(sessionDrafts, { id: runDraft(session.id), content: "{}" }));
    expect(await count()).toMatchObject({ sessions: 2, others: 3, drafts: 1, run: true });
    await database.close();
  });

  it("is nothing in a new logbook", async () => {
    const database = new Database(await openFile(await newSqlite()));
    expect(await entriesSince(database, null)).toMatchObject({ sessions: 0, others: 0, drafts: 0, run: false });
    await database.addSeed(copyCatalogues.movements, copyCatalogues.aliases, new Date().toISOString());
    expect(await entriesSince(database, null)).toMatchObject({ sessions: 0, others: 0, drafts: 0, run: false });
    await database.close();
  });

  it("is all there is, before a first copy", async () => {
    const database = new Database(await openFile(await newSqlite()));
    await fill(database);
    expect((await entriesSince(database, null)).sessions).toBeGreaterThan(5);
    await database.close();
  });
});

it("every table is counted by the check, or said not to be", async () => {
  const { counts } = exported().check;
  // The site has no fatigue nor soreness (#1256): they are of sessions run on this phone, which the check counts.
  const counted = [...Object.keys(counts), "athletes", "movements", "session_feelings"];
  expect(counted.toSorted()).toEqual([...followedTables].toSorted());
});
