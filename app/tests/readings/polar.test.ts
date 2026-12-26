import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { AskBrand } from "../../src/readings/brand";
import { brandReading, missedDaysSeen, readBrand } from "../../src/readings/reading";
import { newAthlete } from "../../src/rules/athlete";
import { Database, remove, save } from "../../src/storage/database";
import { erasure } from "../../src/storage/erase";
import { IMPORTED, openFile, openImported } from "../../src/storage/open";
import { athletes, nights, sessions, type WearableRecord, wearableRecords, workouts } from "../../src/storage/tables";
import { allSessions, fill } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { newBrand, newData, ok, read, status } from "./brands";

const NOW = "2026-12-20T07:58:00.000Z";

/** The night that ends on a day of December, 23:00 to 07:00. */
const sleep = (day: number, more: object = {}) => {
  const two = (n: number) => String(n).padStart(2, "0");
  return {
    polar_user: "https://www.polaraccesslink/v3/users/1",
    date: `2026-12-${two(day)}`,
    sleep_start_time: `2026-12-${two(day - 1)}T23:00:00+01:00`,
    sleep_end_time: `2026-12-${two(day)}T07:00:00+01:00`,
    heart_rate_samples: { "23:05": 60, "02:00": 50 },
    ...more,
  };
};
const recharge = (day: number, rmssd = 60 + day) => ({
  date: sleep(day).date,
  heart_rate_avg: 51,
  heart_rate_variability_avg: rmssd,
});

/** An exercise of a day of December, as the list gives it. */
const exercise = (day: number, more: object = {}) => ({
  id: `ex-${day}`,
  start_time: `2026-12-${String(day).padStart(2, "0")}T18:30:00`,
  start_time_utc_offset: 60,
  duration: "PT52M",
  distance: 0,
  heart_rate: { average: 141, maximum: 182 },
  sport: "STRENGTH_TRAINING",
  detailed_sport_info: "STRENGTH_TRAINING",
  ...more,
});
const detailed = (listed: object) => ({
  ...listed,
  heart_rate_zones: [0, 1, 2, 3, 4].map((index) => ({
    index,
    "lower-limit": 90 + index * 20,
    "upper-limit": 110 + index * 20,
    "in-zone": "PT10M",
  })),
  samples: [{ "recording-rate": 5, "sample-type": "0", data: "100,110,null,120" }],
  route: [{ latitude: 1, longitude: 2 }],
});

/** Polar with these nights and exercises, registered or not. */
const polar = (
  given: { sleeps?: unknown[]; recharges?: unknown[]; exercises?: ReturnType<typeof exercise>[] },
  more: Parameters<typeof newBrand>[0] = {},
) =>
  newBrand({
    "/v3/users/sleep": ok({ nights: given.sleeps ?? [] }),
    "/v3/users/nightly-recharge": ok({ recharges: given.recharges ?? [] }),
    "/v3/exercises": ok(given.exercises ?? []),
    ...Object.fromEntries((given.exercises ?? []).map((e) => [`/v3/exercises/${e.id}`, ok(detailed(e))])),
    ...more,
  });

const LISTS = ["/v3/users/sleep", "/v3/users/nightly-recharge", "/v3/exercises"];

const record = (more: Partial<WearableRecord>): WearableRecord => ({
  id: "record",
  provider: "polar",
  kind: "night",
  sourceId: "00000000-0000-0000-0000-0000000000aa",
  startsAt: "2026-12-14T22:00:00.000Z",
  fetchedAt: "2026-12-15T08:00:00.000Z",
  data: '{"sleep":{}}',
  ...more,
});

/** What the site made of the night of the 15th, under the identifier of the service it reads. */
const fromTheSite = {
  id: "night-of-the-site",
  provider: "polar",
  wakeDate: "2026-12-15",
  sourceIds: [record({}).sourceId],
  startsAt: "2026-12-14T22:00:00.000Z",
  endsAt: "2026-12-15T06:00:00.000Z",
  durationSeconds: 28_800,
  meanRmssd: 75,
  meanHeartRate: 54.2,
};

beforeEach(() => vi.useFakeTimers({ now: new Date(NOW), toFake: ["Date"] }));
afterEach(() => vi.useRealTimers());

const all = async (database: Database) => ({
  nights: await database.all(nights),
  workouts: await database.all(workouts),
  records: await database.all(wearableRecords),
});

it("reads the nights, then each workout with its details", async () => {
  const database = await newData();
  const told: string[] = [];
  const brand = polar({
    sleeps: [sleep(14), sleep(15)],
    recharges: [recharge(15)],
    exercises: [exercise(14), exercise(16)],
  });
  const reading = await read("polar", database, brand, {
    onReceived: (r) => told.push(`${r.nights} ${r.workouts}`),
  });
  expect(reading).toEqual({
    nights: 2,
    workouts: 2,
    weighIns: 0,
    corrected: 0,
    unread: 0,
    stopped: null,
    cause: null,
  });
  expect(told).toEqual(["2 0", "2 1", "2 2"]);
  expect(brand.paths).toEqual([...LISTS, "/v3/exercises/ex-14", "/v3/exercises/ex-16"]);
  expect(brand.asked[3]).toEqual({ path: "/v3/exercises/ex-14", fields: { samples: "true", zones: "true" } });

  const kept = await all(database);
  expect(kept.nights.map((n) => [n.wakeDate, n.durationSeconds, n.meanRmssd, n.meanHeartRate])).toEqual([
    ["2026-12-14", 28_800, null, 55],
    ["2026-12-15", 28_800, 75, 55],
  ]);
  expect(kept.workouts[0]).toMatchObject({
    sourceId: "ex-14",
    sport: "strength_training",
    startsAt: "2026-12-14T17:30:00.000Z",
    durationSeconds: 3120,
    zoneSeconds: [600, 600, 600, 600, 600],
    heartRate: [100, 110, null, 120],
  });
  const byId = new Map(kept.records.map(({ sourceId, data }) => [sourceId, JSON.parse(data)]));
  expect(byId.get("2026-12-15")).toEqual({ sleep: sleep(15), recharge: recharge(15) });
  const { route: _, ...withoutRoute } = detailed(exercise(14)) as Record<string, unknown>;
  expect(byId.get("ex-14")).toEqual(withoutRoute);
});

it("then asks for the lists only, and changes nothing that is the same", async () => {
  const database = await newData();
  const given = { sleeps: [sleep(15)], recharges: [recharge(15)], exercises: [exercise(14)] };
  await read("polar", database, polar(given));
  const before = await all(database);
  const changes = database.changes.get();
  vi.setSystemTime("2026-12-21T07:00:00Z");
  const brand = polar(given);
  expect(await read("polar", database, brand)).toMatchObject({ stopped: null, nights: 0, workouts: 0, corrected: 0 });
  expect(brand.paths).toEqual(LISTS);
  expect(await all(database)).toEqual(before);
  expect(database.changes.get()).toBe(changes + 1); // the time of the reading alone
  expect(await brandReading(database, "polar")).toMatchObject({ readAt: "2026-12-21T07:00:00.000Z" });
});

it("a night corrected by Polar keeps its row", async () => {
  const database = await newData();
  await read("polar", database, polar({ sleeps: [sleep(14), sleep(15)], recharges: [recharge(14)] }));
  const [first, second] = await database.all(nights);
  const longer = sleep(15, { sleep_end_time: "2026-12-15T08:00:00+01:00" });
  const reading = await read("polar", database, polar({ sleeps: [sleep(14), longer], recharges: [recharge(15, 70)] }));
  expect(reading).toMatchObject({ nights: 0, corrected: 1 });
  expect(await database.all(nights)).toEqual([
    first, // its RMSSD stays, although Polar no longer gives it
    { ...second, endsAt: "2026-12-15T07:00:00.000Z", durationSeconds: 32_400, meanRmssd: 70 },
  ]);
  expect(await database.count("wearable_records")).toBe(2);
});

it("a night that Polar moves to another day does not stay under the former one", async () => {
  const database = await newData();
  await read("polar", database, polar({ sleeps: [sleep(15)] }));
  const [before] = await database.all(nights);
  await read("polar", database, polar({ sleeps: [{ ...sleep(15), date: "2026-12-16" }] }));
  expect(await database.all(nights)).toEqual([{ ...before, sourceIds: ["2026-12-16"] }]);
  expect((await database.all(wearableRecords)).map(({ sourceId }) => sourceId)).toEqual(["2026-12-16"]);
});

it("two sleeps that end the same day are one night, as on the site", async () => {
  const database = await newData();
  const nap = {
    ...sleep(16),
    sleep_start_time: "2026-12-15T13:00:00+01:00",
    sleep_end_time: "2026-12-15T14:00:00+01:00",
    heart_rate_samples: {},
  };
  const given = { sleeps: [sleep(15), nap] };
  expect(await read("polar", database, polar(given))).toMatchObject({ nights: 1 });
  expect(await database.all(nights)).toMatchObject([
    { wakeDate: "2026-12-15", sourceIds: ["2026-12-15", "2026-12-16"], durationSeconds: 32_400 },
  ]);
  expect(await read("polar", database, polar(given))).toMatchObject({ nights: 0, corrected: 0 });
});

it("a night that comes when the phone has changed its time zone is not doubled", async () => {
  const database = await newData();
  const given = { sleeps: [sleep(14), sleep(15)] };
  await read("polar", database, polar(given));
  const before = await database.all(nights);
  const there = { zone: "Pacific/Honolulu" }; // the night of the 15th ended there on the 14th
  expect(await read("polar", database, polar(given), there)).toMatchObject({ corrected: 0 });
  expect(await database.all(nights)).toEqual(before);
  const corrected = { sleeps: [sleep(14, { x: 1 }), sleep(15, { x: 1 })] };
  expect(await read("polar", database, polar(corrected), there)).toMatchObject({ stopped: null, corrected: 2 });
  expect((await database.all(nights)).map((n) => [n.wakeDate, n.id])).toEqual([
    ["2026-12-13", before[0]?.id],
    ["2026-12-14", before[1]?.id],
  ]);
});

it("a night copied from the site stays as it is when Polar says the same", async () => {
  const database = await newData();
  await database.write(save(wearableRecords, record({})), save(nights, fromTheSite));
  const given = { sleeps: [sleep(15)], recharges: [recharge(15)] };
  expect(await read("polar", database, polar(given))).toMatchObject({ nights: 0, corrected: 0 });
  expect(await all(database)).toEqual({ nights: [fromTheSite], workouts: [], records: [record({})] });
});

it.each([
  ["an end that is not the same", { endsAt: "2026-12-15T05:30:00.000Z" }],
  ["no RMSSD yet", { meanRmssd: null }],
  ["no heart rate yet", { meanHeartRate: null }],
])("a night copied from the site with %s takes what Polar says, in the same row", async (_, more) => {
  const database = await newData();
  await database.write(save(wearableRecords, record({})), save(nights, { ...fromTheSite, ...more }));
  const given = { sleeps: [sleep(15)], recharges: [recharge(15)] };
  expect(await read("polar", database, polar(given))).toMatchObject({ nights: 0, corrected: 1 });
  expect(await database.all(nights)).toEqual([
    { ...fromTheSite, sourceIds: ["2026-12-15"], meanRmssd: 75, meanHeartRate: 55 },
  ]);
  expect((await database.all(wearableRecords)).map(({ sourceId }) => sourceId)).toEqual(["2026-12-15"]);
  expect(await read("polar", database, polar(given))).toMatchObject({ nights: 0, corrected: 0 });
});

it("a workout copied from the site is not doubled, whether Polar gives it the same identifier or not", async () => {
  const listed = [exercise(14), exercise(16)];
  const first = await newData();
  await read("polar", first, polar({ exercises: listed }));
  const [one, two] = await first.all(workouts);
  if (!one || !two) throw new Error("Two workouts");
  const database = await newData();
  const { route: _, ...data } = detailed(exercise(16)) as Record<string, unknown>;
  await database.write(
    ...(await first.all(wearableRecords)).slice(0, 1).map((row) => save(wearableRecords, row)),
    save(workouts, one),
    save(
      wearableRecords,
      record({ kind: "workout", sourceId: "other", startsAt: two.startsAt, data: JSON.stringify(data) }),
    ),
    save(workouts, { ...two, sourceId: "other" }),
  );
  const before = await all(database);
  const brand = polar({ exercises: listed });
  expect(await read("polar", database, brand)).toMatchObject({ workouts: 0, corrected: 0 });
  expect(brand.paths).toEqual(LISTS);
  expect(await all(database)).toEqual(before);
});

it("a workout corrected at Polar is read again, and stays linked to its session", async () => {
  const database = await newData();
  await fill(database);
  for (const { id } of await database.all(workouts)) await database.write(remove(workouts, id));
  await read("polar", database, polar({ exercises: [exercise(14), exercise(16)] }));
  const [first, second] = await database.all(workouts);
  const session = [...allSessions.values()][0]?.id;
  if (!first || !second || !session) throw new Error("Two workouts and a session");
  await database.write(save(workouts, { ...first, sessionId: session, device: "Made-up 2" }));

  const brand = polar({ exercises: [exercise(14, { sport: "RUNNING", duration: "PT40M" }), exercise(16)] });
  expect(await read("polar", database, brand)).toMatchObject({ workouts: 0, corrected: 1 });
  expect(brand.paths).toEqual([...LISTS, "/v3/exercises/ex-14"]);
  expect(await database.all(workouts)).toEqual([
    {
      ...first,
      sport: "running",
      durationSeconds: 2400,
      endsAt: "2026-12-14T18:10:00.000Z",
      sessionId: session,
      device: "Made-up 2",
    },
    second,
  ]);
  expect(await database.find(sessions, session)).not.toBeNull();
});

it.each([
  ["start_time", "2026-12-14T18:31:00"],
  ["start_time_utc_offset", 120],
  ["duration", "PT53M"],
  ["distance", 10],
  ["heart_rate", { average: 142, maximum: 182 }],
  ["sport", "RUNNING"],
  ["detailed_sport_info", "OTHER"],
])("a workout whose %s alone is corrected is read again", async (name, value) => {
  const database = await newData();
  await read("polar", database, polar({ exercises: [exercise(14)] }));
  const [before] = await database.all(workouts);
  const given = { exercises: [exercise(14, { [name]: value })] };
  expect(await read("polar", database, polar(given))).toMatchObject({ workouts: 0, corrected: 1 });
  expect((await database.all(workouts)).map(({ id }) => id)).toEqual([before?.id]);
  expect(await read("polar", database, polar(given))).toMatchObject({ corrected: 0 });
});

it("two workouts of the list that start at the same instant are two", async () => {
  const database = await newData();
  const given = { exercises: [exercise(14), exercise(14, { id: "ex-14-b" })] };
  expect(await read("polar", database, polar(given))).toMatchObject({ workouts: 2, corrected: 0 });
  expect(await database.count("workouts")).toBe(2);
});

it("cut in the middle of the workouts, keeps those that came whole and goes on with the others", async () => {
  const database = await newData();
  const given = { sleeps: [sleep(15)], exercises: [exercise(14), exercise(16), exercise(17)] };
  const cut = polar(given, { "/v3/exercises/ex-16": new Error("no network") });
  expect(await read("polar", database, cut)).toMatchObject({ stopped: "unanswered", nights: 1, workouts: 1 });
  const kept = await all(database);
  expect(kept.workouts.map(({ sourceId }) => sourceId)).toEqual(["ex-14"]);
  expect(kept.records).toHaveLength(2);
  expect((await brandReading(database, "polar")).readAt).toBeNull();

  const brand = polar(given);
  expect(await read("polar", database, brand)).toMatchObject({ stopped: null, nights: 0, workouts: 2 });
  expect(brand.paths).toEqual([...LISTS, "/v3/exercises/ex-16", "/v3/exercises/ex-17"]);
  expect((await brandReading(database, "polar")).readAt).toBe(NOW);
});

it("cut between the nights and their RMSSD, writes none of them", async () => {
  const database = await newData();
  const given = { sleeps: [sleep(15)], recharges: [recharge(15)] };
  const cut = polar(given, { "/v3/users/nightly-recharge": status(503) });
  expect(await read("polar", database, cut)).toMatchObject({ stopped: "unavailable", nights: 0 });
  expect(await all(database)).toEqual({ nights: [], workouts: [], records: [] });
});

it("a write that fails leaves neither the archive nor the workout", async () => {
  const database = await newData();
  const failing = polar({ exercises: [exercise(14)] });
  const changeIn = database.changeIn.bind(database);
  // The archive, the workout, then a statement that fails.
  vi.spyOn(database, "changeIn").mockImplementation((logbook, work) =>
    changeIn(logbook, async (query) => {
      const changes = await work(query);
      return changes.length > 1 ? [...changes, [{ sql: "insert into nowhere values (1)", values: [] }]] : changes;
    }),
  );
  await expect(read("polar", database, failing)).rejects.toThrow("nowhere");
  vi.restoreAllMocks();
  expect(await all(database)).toEqual({ nights: [], workouts: [], records: [] });
  expect(await read("polar", database, polar({ exercises: [exercise(14)] }))).toMatchObject({ workouts: 1 });
});

it("takes the workouts of a person who does not give their nights, and says that it is a part", async () => {
  const database = await newData();
  const brand = polar({ exercises: [exercise(14)] }, { "/v3/users/sleep": status(403) });
  expect(await read("polar", database, brand)).toMatchObject({ stopped: "partial", nights: 0, workouts: 1 });
  expect(await brandReading(database, "polar")).toMatchObject({ readAt: null });
});

it.each([
  ["not JSON", status(200, "<html>")],
  ["another form", ok([])],
  ["an empty body", status(200)],
])("nights that are %s are malformed; the workouts still come", async (_, answer) => {
  const database = await newData();
  const brand = polar({ exercises: [exercise(14)] }, { "/v3/users/sleep": answer });
  expect(await read("polar", database, brand)).toMatchObject({ stopped: "malformed", workouts: 1 });
  expect((await brandReading(database, "polar")).readAt).toBeNull();
});

it.each([
  ["refused", 401],
  ["tooMany", 429],
  ["unavailable", 500],
] as const)("%s: %i stops the reading at once", async (stopped, code) => {
  const database = await newData();
  const brand = polar({ exercises: [exercise(14)] }, { "/v3/users/sleep": status(code) });
  expect(await read("polar", database, brand)).toMatchObject({ stopped });
  expect(brand.paths).toEqual(["/v3/users/sleep"]);
});

it.each([204, 404])("%i is a list with nothing in it", async (code) => {
  const database = await newData();
  const none = Object.fromEntries(LISTS.map((path) => [path, status(code)]));
  expect(await read("polar", database, polar({}, none))).toMatchObject({ stopped: null, nights: 0, workouts: 0 });
});

it("leaves out what misses the essential, counts it, and takes the rest", async () => {
  const database = await newData();
  const brand = polar(
    {
      sleeps: [null, sleep(13, { sleep_end_time: null }), sleep(15)],
      exercises: [
        exercise(13, { start_time: null }),
        exercise(13, { id: "../users" }),
        exercise(14),
        exercise(16),
        exercise(17),
        exercise(18, { duration: "?" }),
      ],
    },
    { "/v3/exercises/ex-14": status(200, "{"), "/v3/exercises/ex-16": status(404) },
  );
  expect(await read("polar", database, brand)).toMatchObject({ stopped: null, nights: 1, workouts: 1, unread: 6 });
  expect((await database.all(workouts)).map(({ sourceId }) => sourceId)).toEqual(["ex-17"]);
  // The one that came cut is asked again; the one without a duration is in the archive, and is not.
  const next = polar({ exercises: [exercise(14), exercise(18, { duration: "?" })] });
  expect(await read("polar", database, next)).toMatchObject({ workouts: 1 });
  expect(next.paths).toEqual([...LISTS, "/v3/exercises/ex-14"]);
});

it("puts nothing in another logbook, put in place while it reads", async () => {
  const sqlite = await newSqlite();
  const database = new Database(await openFile(sqlite));
  await database.write(save(athletes, newAthlete()));
  await (await openImported(sqlite)).close();
  const brand = polar({ sleeps: [sleep(15)] });
  const ask: AskBrand = async (...request) => {
    if (request[1] === "/v3/users/sleep") await database.replaceWith(sqlite, IMPORTED);
    return brand.ask(...request);
  };
  expect(await read("polar", database, { ask })).toMatchObject({ stopped: "replaced", nights: 0 });
  expect(brand.paths).toEqual(LISTS.slice(0, 2));
  expect(await all(database)).toEqual({ nights: [], workouts: [], records: [] });
  expect(await database.count("brand_readings")).toBe(0);
});

it("puts nothing in a logbook that the athlete erased while Polar answered", async () => {
  const database = await newData();
  const brand = polar({ sleeps: [sleep(15)] });
  const ask: AskBrand = async (...request) => {
    if (request[1] === "/v3/users/nightly-recharge") await database.write(erasure);
    return brand.ask(...request);
  };
  expect(await read("polar", database, { ask })).toMatchObject({ stopped: "replaced", nights: 0 });
  expect(await all(database)).toEqual({ nights: [], workouts: [], records: [] });
  expect(await database.count("brand_readings")).toBe(0);
});

it("asked again while it reads, gives the reading under way", async () => {
  const database = await newData();
  const { ask } = polar({ sleeps: [sleep(15)] });
  const context = { database, ask, zone: "Europe/Paris" };
  const both = [readBrand("polar", context), readBrand("polar", context)];
  expect(both[0]).toBe(both[1]);
  await Promise.all(both);
  expect(await database.count("nights")).toBe(1);
});

it("says once which days came too late, until the athlete has seen them", async () => {
  const database = await newData();
  const at = async (now: string, brand = polar({})) => {
    vi.setSystemTime(`${now}T07:58:00Z`);
    await read("polar", database, brand);
    const { missedFrom, missedTo } = await brandReading(database, "polar");
    return missedFrom === null ? null : `${missedFrom} ${missedTo}`;
  };
  expect(await at("2026-11-03")).toBeNull();
  expect(await at("2026-12-25", polar({}, { "/v3/exercises": status(500) }))).toBeNull();
  expect(await at("2026-12-25")).toBe("2026-11-03 2026-11-27");
  expect(await at("2026-12-26")).toBe("2026-11-03 2026-11-27");
  expect(await at("2027-02-01")).toBe("2026-11-03 2027-01-04"); // not seen yet: both gaps at once
  await missedDaysSeen(database, "polar", "2026-11-27"); // of a page that was open before
  expect((await brandReading(database, "polar")).missedTo).toBe("2027-01-04");
  await missedDaysSeen(database, "polar", "2027-01-04");
  expect(await at("2027-02-02")).toBeNull();
});
