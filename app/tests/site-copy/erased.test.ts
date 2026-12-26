import { beforeEach, expect, it } from "vitest";
import { runDraft } from "../../src/data/sessionDrafts";
import { athleteChooseSex } from "../../src/rules/athlete";
import { Decimal } from "../../src/rules/decimal";
import { workoutDismiss } from "../../src/rules/workout";
import { type Erased, entriesSince, erasesNothing } from "../../src/site-copy/check";
import { makeCopy } from "../../src/site-copy/copy";
import { type Change, Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { IMPORTED, openFile } from "../../src/storage/open";
import {
  ATHLETE_ID,
  achievements,
  athletes,
  bodyWeights,
  dismissals,
  movements,
  nights,
  records,
  sessionDrafts,
  sessionFeelings,
  sessions,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import { record, rows, weight } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { copyCatalogues, siteOf } from "./made-up-site";

// What an import takes away, table by table: nothing that the athlete entered since the copy goes without a word.

let database: Database;
let since: string;
let now: string;

beforeEach(async () => {
  const sqlite = await newSqlite();
  database = new Database(await openFile(sqlite));
  const copy = await makeCopy(siteOf().source, sqlite, copyCatalogues, () => {}, new AbortController().signal);
  await database.replaceWith(sqlite, IMPORTED);
  since = copy?.copiedAt ?? "";
  await new Promise((resolve) => setTimeout(resolve, 5));
  now = new Date().toISOString();
  return () => database.close();
});

const erased = () => entriesSince(database, since);
const nothing: Erased = {
  sessions: 0,
  others: 0,
  drafts: 0,
  run: false,
  deletedSessions: 0,
  deletedOthers: 0,
  received: false,
};
const first = async <T>(all: Promise<readonly T[]>): Promise<T> => {
  const [one] = await all;
  if (!one) throw new Error("The copy has none");
  return one;
};
const doneSession = () => first(database.all(sessions, "is_planned = 0"));
const lift = async () => (await first(database.all(records))).movementId;
const newSession = async () => ({
  ...(await doneSession()),
  id: newId(),
  parts: [],
  plannedSets: [],
  createdAt: now,
  updatedAt: now,
});
const newSessionsPart = async () => {
  const session = await doneSession();
  return [save(sessions, { ...session, updatedAt: now })];
};

/** What the athlete does since the copy, in each table of the app, and what is then said. */
const does: Readonly<Record<string, () => Promise<readonly [readonly Change[], Partial<Erased>]>>> = {
  athletes: async () => [[save(athletes, athleteChooseSex(await database.athlete(), "men"))], { others: 1 }],
  movements: async () => {
    const one = await first(database.all(movements));
    const added = { ...one, id: newId(), name: "Tirage", nameKey: "tirage", createdByAthleteId: ATHLETE_ID };
    return [[save(movements, { ...added, createdAt: now })], { others: 1 }];
  },
  sessions: async () => [[save(sessions, await newSession())], { sessions: 1 }],
  // All that a session holds is saved with it.
  session_parts: async () => [await newSessionsPart(), { others: 1 }],
  strength_sets: async () => [await newSessionsPart(), { others: 1 }],
  part_movements: async () => [await newSessionsPart(), { others: 1 }],
  part_movement_quantities: async () => [await newSessionsPart(), { others: 1 }],
  planned_sets: async () => [await newSessionsPart(), { others: 1 }],
  rep_max_records: async () => {
    const one = { ...record, id: newId(), movementId: await lift(), sessionId: null };
    return [[save(records, { ...one, createdAt: now, updatedAt: now })], { others: 1 }];
  },
  pr_attempt_dismissals: async () => {
    const movementId = await lift();
    const one = { movementId, estimateKg: Decimal.of("90"), createdAt: now };
    // « Ignorer » the lift is one answer, at all its rep counts.
    const former = (await database.all(dismissals)).map(({ id }) => remove(dismissals, id));
    return [[...former, ...[1, 3, 5].map((reps) => save(dismissals, { ...one, id: newId(), reps }))], { others: 1 }];
  },
  skill_achievements: async () => {
    const one = await first(database.all(achievements));
    return [[save(achievements, { ...one, note: "Enfin", updatedAt: now })], { others: 1 }];
  },
  body_weights: async () => [
    [save(bodyWeights, { ...weight, id: newId(), measuredOn: "2027-01-01", createdAt: now, updatedAt: now })],
    { others: 1 },
  ],
  session_feelings: async () => {
    const { id } = await doneSession();
    return [[save(sessionFeelings, { id, fatigue: 4, soreness: null, ratedAt: now })], { others: 1 }];
  },
  workouts: async () => {
    const one = await first(database.all(workouts));
    const { id } = await doneSession();
    return [[save(workouts, workoutDismiss({ ...one, sessionId: null }, id))], { received: true }];
  },
  nights: async () => [[save(nights, { ...rows.nights[0], id: newId(), wakeDate: "2027-01-02" })], { received: true }],
  wearable_records: async () => [
    [save(wearableRecords, { ...rows.wearableRecords[0], id: newId(), sourceId: "exercise-99" })],
    { received: true },
  ],
  session_drafts: async () => [[save(sessionDrafts, { id: "new", content: "{}" })], { drafts: 1 }],
  deletions: async () => {
    const { id } = await doneSession();
    return [[remove(sessions, id)], { deletedSessions: 1 }];
  },
};

/** Nothing of these is the athlete's. */
const notEntered = [
  "site_copies", // it is what is compared
  "site_switches", // a passage that is not over: another copy begins it again
  "brand_readings", // where a reading is: the next one begins again
  "bookings", // of the calendar of the phone: the next reading fills it again
];

it("every table is counted, or said not to be an entry", async () => {
  const tables = await database.query("select name from sqlite_schema where type = 'table'");
  expect([...Object.keys(does), ...notEntered].toSorted()).toEqual(tables.map(({ name }) => name).toSorted());
});

it("a fresh copy holds nothing of its own", async () => {
  expect(await erased()).toEqual(nothing);
  expect(erasesNothing(await erased())).toBe(true);
});

it.each(Object.keys(does))("what the athlete does in %s is said", async (table) => {
  const [changes, said] = await (does[table] as () => ReturnType<NonNullable<(typeof does)[string]>>)();
  await database.write(...changes);
  const counted = await erased();
  expect(counted).toEqual({ ...nothing, ...said });
  expect(erasesNothing(counted)).toBe(false);
});

it("a deletion counts when the site still has the row, and once with what goes with it", async () => {
  const here = await newSession();
  await database.write(save(sessions, here));
  await database.write(remove(sessions, here.id));
  expect(await erased()).toEqual(nothing); // made and deleted here: the site never had it

  const linked = await first(database.all(records));
  const session = await doneSession();
  await database.write(save(records, { ...linked, sessionId: session.id }));
  await database.write(remove(sessions, session.id));
  expect(await erased()).toEqual({ ...nothing, deletedSessions: 1 });

  const skill = await first(database.all(achievements));
  await new Promise((resolve) => setTimeout(resolve, 5));
  await database.write(remove(achievements, skill.id));
  expect(await erased()).toEqual({ ...nothing, deletedSessions: 1, deletedOthers: 1 });
});

it("a weigh-in of an application that was deleted here comes back", async () => {
  const one = { ...weight, id: newId(), source: "withings", sourceAt: "2026-12-10T06:12:09.000Z", weightKg: null };
  await database.write(save(bodyWeights, { ...one, updatedAt: now }));
  expect(await erased()).toEqual({ ...nothing, deletedOthers: 1 });
});

it("a run counts while its session is there", async () => {
  const { id } = await doneSession();
  await database.write(save(sessionDrafts, { id: runDraft(id), content: "{}" }));
  expect((await erased()).run).toBe(true);
  await database.write(remove(sessions, id));
  expect((await erased()).run).toBe(false); // nobody could end it
});
