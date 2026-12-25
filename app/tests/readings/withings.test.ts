import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { BrandAnswer } from "../../src/readings/brand";
import { brandConnected, brandReading } from "../../src/readings/reading";
import { bodyWeightForget } from "../../src/rules/body-weight";
import { Decimal } from "../../src/rules/decimal";
import { type Database, save } from "../../src/storage/database";
import { bodyWeights } from "../../src/storage/tables";
import { newBrand, newData, ok, read, status } from "./brands";

const NOW = 1_797_100_000;
const DAY = 86_400;

/** A weigh-in some days before NOW. */
const weighIn = (daysAgo: number, grams = 78_000, more: object = {}) => ({
  grpid: daysAgo,
  attrib: 0,
  date: NOW - daysAgo * DAY,
  category: 1,
  measures: [
    { value: grams, type: 1, unit: -3 },
    { value: 1520, type: 8, unit: -2 },
    { value: 600, type: 76, unit: -1 },
  ],
  ...more,
});

const page = (measuregrps: readonly unknown[], more: object = {}) =>
  ok({ status: 0, body: { updatetime: NOW, timezone: "Europe/Paris", measuregrps, more: 0, offset: 0, ...more } });

const withings = (...answers: (BrandAnswer | Error)[]) => newBrand({ "/measure": answers });

const kept = async (database: Database) =>
  (await database.all(bodyWeights)).map((w) => `${w.measuredOn} ${w.weightKg ?? "deleted"}`).toSorted();

beforeEach(() => vi.useFakeTimers({ now: NOW * 1000, toFake: ["Date"] }));
afterEach(() => vi.useRealTimers());

it("reads every weigh-in the first time, page after page, then what changed since", async () => {
  const database = await newData();
  const counts: number[] = [];
  const brand = withings(
    page([weighIn(1), weighIn(2)], { more: 1, offset: 2 }),
    page([weighIn(400, 80_120)], { updatetime: NOW + 9 }),
    page([]),
  );
  const first = await read("withings", database, brand, { onReceived: ({ weighIns }) => counts.push(weighIns) });
  expect(first).toMatchObject({ stopped: null, weighIns: 3, corrected: 0, unread: 0 });
  expect(counts).toEqual([2, 3]);
  expect(await kept(database)).toEqual(["2025-11-07 80.12", "2026-12-10 78", "2026-12-11 78"]);
  const [weight] = await database.all(bodyWeights, "measured_on = '2026-12-11'");
  expect(weight).toMatchObject({ source: "withings", measuredAt: "19:26:40", sourceAt: "2026-12-11T18:26:40.000Z" });
  expect([weight?.fatMassKg, weight?.muscleMassKg].map(String)).toEqual(["15.2", "60"]);

  const form = { meastypes: "1,8,76", category: "1" };
  expect(brand.asked.map(({ fields }) => fields)).toEqual([form, { ...form, offset: "2" }]);
  // The next one goes on from the first page, since something may have changed while the others came.
  expect(await read("withings", database, brand)).toMatchObject({ stopped: null, weighIns: 0 });
  expect(brand.asked.at(-1)?.fields).toEqual({ ...form, lastupdate: String(NOW - 1) });
});

it("keeps what arrives twice once, and takes a correction in the row that is there", async () => {
  const database = await newData();
  await read("withings", database, withings(page([weighIn(1), weighIn(1), weighIn(2)])));
  const before = await database.all(bodyWeights);
  expect(before).toHaveLength(2);
  const changes = database.changes.get();
  const again = await read("withings", database, withings(page([weighIn(1), weighIn(2, 77_500)])));
  expect(again).toMatchObject({ weighIns: 0, corrected: 1 });
  const after = await database.all(bodyWeights);
  expect(after.map(({ id }) => id)).toEqual(before.map(({ id }) => id));
  expect(await kept(database)).toEqual(["2026-12-10 77.5", "2026-12-11 78"]);
  expect(database.changes.get()).toBe(changes + 2); // the correction and the time of the reading
});

it("does not double a weigh-in copied from the site, and leaves one that is typed alone", async () => {
  const database = await newData();
  const copied = {
    id: "from-the-site",
    weightKg: Decimal.of("78"),
    source: "withings",
    sourceAt: "2026-12-11T18:26:40.000Z",
    fatMassKg: Decimal.of("15.2"),
    muscleMassKg: Decimal.of("60"),
    measuredOn: "2026-12-11",
    measuredAt: "19:26:40",
    createdAt: "2026-12-11T19:00:00.000Z",
    updatedAt: "2026-12-11T19:00:00.000Z",
  };
  const typed = { ...copied, id: "typed", source: null, sourceAt: null, fatMassKg: null, muscleMassKg: null };
  await database.write(save(bodyWeights, copied), save(bodyWeights, typed));
  expect(await read("withings", database, withings(page([weighIn(1)])))).toMatchObject({ weighIns: 0, corrected: 0 });
  expect(await database.find(bodyWeights, copied.id)).toEqual(copied);
  expect(await database.find(bodyWeights, typed.id)).toEqual(typed);
  expect(await database.count("body_weights")).toBe(2);
});

it("a weigh-in that the athlete deleted does not come back, not even corrected or after another sign-in", async () => {
  const database = await newData();
  await read("withings", database, withings(page([weighIn(1)])));
  const [weight] = await database.all(bodyWeights);
  if (weight) await database.write(save(bodyWeights, bodyWeightForget(weight, new Date())));
  await brandConnected(database, "withings");
  const brand = withings(page([weighIn(1, 77_000)]));
  expect(await read("withings", database, brand)).toMatchObject({ weighIns: 0, corrected: 0 });
  expect(brand.asked[0]?.fields).not.toHaveProperty("lastupdate");
  expect(await kept(database)).toEqual(["2026-12-11 deleted"]);
});

it("cut between two pages, keeps the first one and begins again from the same place", async () => {
  const database = await newData();
  const cut = new Error("no network");
  const first = page([weighIn(1)], { more: 1, offset: 1 });
  expect(await read("withings", database, withings(first, cut))).toMatchObject({
    stopped: "unanswered",
    cause: cut,
    weighIns: 1,
  });
  expect(await kept(database)).toEqual(["2026-12-11 78"]);
  expect(await brandReading(database, "withings")).toMatchObject({ cursor: null, readAt: null });
  const brand = withings(first, page([weighIn(2)]));
  expect(await read("withings", database, brand)).toMatchObject({ stopped: null, weighIns: 1 });
  expect(await kept(database)).toEqual(["2026-12-10 78", "2026-12-11 78"]);
  expect(await brandReading(database, "withings")).toMatchObject({
    cursor: String(NOW - 1),
    readAt: new Date(NOW * 1000).toISOString(),
  });
});

it.each([
  ["refused", ok({ status: 401 })],
  ["refused", ok({ status: 343 })],
  ["refused", status(401)],
  ["partial", ok({ status: 2555 })],
  ["tooMany", ok({ status: 601 })],
  ["tooMany", status(429)],
  ["unavailable", ok({ status: 100 })],
  ["unavailable", ok({ status: 522 })],
  ["unavailable", status(503, "<html>")],
  ["malformed", status(200, "<html>")],
  ["malformed", status(200)],
  ["malformed", ok({ status: "0" })],
  ["malformed", ok({ status: 0 })],
  ["malformed", ok({ status: 0, body: { measuregrps: "none" } })],
  ["malformed", page([weighIn(1)], { more: 1, offset: null })],
] as const)("%s: %o writes nothing and does not move the reading", async (stopped, answer) => {
  const database = await newData();
  await read("withings", database, withings(page([weighIn(3)])));
  const before = await brandReading(database, "withings");
  expect(await read("withings", database, withings(answer))).toMatchObject({ stopped, weighIns: 0 });
  expect(await brandReading(database, "withings")).toEqual(before);
  expect(await kept(database)).toEqual(["2026-12-09 78"]);
});

it("stops when the pages turn round", async () => {
  const brand = withings(page([weighIn(1)], { more: 1, offset: 1 }));
  expect(await read("withings", await newData(), brand)).toMatchObject({ stopped: "malformed" });
  expect(brand.asked).toHaveLength(2);
});

it("leaves out and counts what it cannot read or believe, and takes the rest", async () => {
  const database = await newData();
  const answer = page([weighIn(1), weighIn(2, 5_000), { ...weighIn(3), date: null }, weighIn(4, 0, { measures: [] })]);
  expect(await read("withings", database, withings(answer))).toMatchObject({ stopped: null, weighIns: 1, unread: 2 });
  expect(await kept(database)).toEqual(["2026-12-11 78"]);
});

it("finds again all the weigh-ins of a page that is looked up in several queries", async () => {
  const database = await newData();
  const all = page(Array.from({ length: 1201 }, (_, i) => weighIn(i)));
  expect(await read("withings", database, withings(all))).toMatchObject({ weighIns: 1201 });
  expect(await read("withings", database, withings(all))).toMatchObject({ weighIns: 0, corrected: 0 });
  expect(await database.count("body_weights")).toBe(1201);
});
