import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { type Brand, type ConnectEnd, ConnectionError, type Connections } from "../../src/connections/connections";
import { automaticReadings } from "../../src/readings/automatic";
import type { BrandAnswer } from "../../src/readings/brand";
import { brandReading } from "../../src/readings/reading";
import { readingWarnings } from "../../src/readings/warnings";
import { reminderList } from "../../src/reminders/list";
import { type Database, save } from "../../src/storage/database";
import { brandReadings } from "../../src/storage/tables";
import { store } from "../../src/store";
import { newData, ok, status } from "./brands";

const NOW = "2026-12-24T07:58:00.000Z";
const none: Connections = { polar: "none", withings: "none" };

/** A night of Polar, that ends on a day of December. */
const night = (day: string, before: string) => ({
  date: `2026-12-${day}`,
  sleep_start_time: `2026-12-${before}T23:00:00+01:00`,
  sleep_end_time: `2026-12-${day}T07:00:00+01:00`,
});

const answers: Record<string, () => BrandAnswer | Promise<BrandAnswer>> = {};
const polarAnswers = {
  "/v3/users/sleep": () => ok({ nights: [night("23", "22"), night("24", "23")] }),
  "/v3/users/nightly-recharge": () => ok({ recharges: [] }),
  "/v3/exercises": () => ok([]),
};
const page = (measuregrps: readonly unknown[], more = {}) =>
  ok({ status: 0, body: { updatetime: 1, timezone: "Europe/Paris", measuregrps, more: 0, offset: 0, ...more } });
const weighIn = (id: number) => ({
  grpid: id,
  date: 1_797_000_000 + id * 86_400,
  category: 1,
  measures: [{ value: 78_000, type: 1, unit: -3 }],
});

let data: Database;
let asked: string[];
let underWay: number;
let atOnce: number;
const connections = store<Connections | null>(none);
const connect = vi.fn(async (): Promise<ConnectEnd> => ({ end: "connected" }));
const disconnect = vi.fn(async () => {
  connections.set(none);
  return "done" as const;
});

const automatic = () =>
  automaticReadings({
    database: async () => data,
    connections,
    connect,
    disconnect,
    zone: () => "Europe/Paris",
    async ask(brand, path) {
      asked.push(`${brand} ${path}`);
      atOnce = Math.max(atOnce, ++underWay);
      try {
        await new Promise((done) => setTimeout(done, 1));
        if (connections.get()?.[brand] === "none") throw new ConnectionError("not-connected");
        const answer = answers[path];
        if (!answer) throw new ConnectionError("offline");
        return await answer();
      } finally {
        underWay--;
      }
    },
  });

const readOn = (brand: Brand, readAt: string) =>
  data.write(save(brandReadings, { id: brand, cursor: null, readAt, missedFrom: null, missedTo: null }));

beforeEach(async () => {
  vi.useFakeTimers({ now: new Date(NOW), toFake: ["Date"] });
  data = await newData();
  asked = [];
  underWay = 0;
  atOnce = 0;
  connections.set({ polar: "connected", withings: "connected" });
  for (const path of Object.keys(answers)) delete answers[path];
  Object.assign(answers, polarAnswers, { "/measure": () => page([weighIn(1)]) });
});
afterEach(() => vi.useRealTimers());

it("reads what is connected one thing at a time, and nothing twice", async () => {
  const readings = automatic();
  await Promise.all([readings.all(), readings.all(), readings.now("polar")]);
  expect(atOnce).toBe(1);
  expect(asked.filter((one) => one.endsWith("sleep"))).toHaveLength(1);
  expect(asked.filter((one) => one.endsWith("measure"))).toHaveLength(1);
  expect(readings.get().polar).toMatchObject({ running: null, ended: { nights: 2, occasion: "first", cut: null } });

  connections.set({ polar: "none", withings: "none" });
  asked = [];
  await readings.all();
  expect(asked).toEqual([]);
});

it("reads the brand that a screen waits for, and only if it was not asked a moment ago", async () => {
  const readings = automatic();
  await readings.awaited("polar");
  expect(asked.filter((one) => one.startsWith("withings"))).toEqual([]);
  expect(asked).toContain("polar /v3/users/sleep");

  asked = [];
  await readings.awaited("polar");
  expect(asked).toEqual([]);

  connections.set({ polar: "none", withings: "connected" });
  await readings.awaited("polar");
  expect(asked).toEqual([]);
});

it("does not ask again at each return to the front, but for what the network cut", async () => {
  const readings = automatic();
  await readings.all();
  delete answers["/measure"];
  await readings.now("withings");
  expect(readings.get().withings.ended).toMatchObject({ cut: "offline", asked: true });
  asked = [];
  await readings.all();
  expect(asked).toEqual(["withings /measure"]);
  expect(readings.get().withings.ended?.asked).toBe(false);

  vi.setSystemTime(Date.parse(NOW) + 6 * 60_000);
  asked = [];
  await readings.all();
  expect(asked).toContain("polar /v3/users/sleep");
});

it("tells the first reading, with what came before it was cut, then the one after connecting again", async () => {
  connections.set({ polar: "none", withings: "connected" });
  const readings = automatic();
  let pages = 0;
  answers["/measure"] = () => {
    if (++pages === 1) return page([weighIn(1), weighIn(2)], { more: 1, offset: 2 });
    throw new ConnectionError("offline");
  };
  expect(await readings.connect("withings")).toEqual({ end: "connected" });
  expect(readings.get().withings.running).toEqual({ nights: 0, workouts: 0, weighIns: 0 });
  await vi.waitFor(() => expect(readings.get().withings.ended).toMatchObject({ weighIns: 2, cut: "offline" }));
  readings.seen("withings"); // still true
  expect(readings.get().withings.ended).toMatchObject({ occasion: "first" });

  answers["/measure"] = () => page([weighIn(1), weighIn(2), weighIn(3)]);
  await readings.all();
  expect(readings.get().withings.ended).toMatchObject({ weighIns: 3, cut: null, occasion: "first" });
  readings.seen("withings");
  expect(readings.get().withings.ended).toMatchObject({ occasion: "usual" });

  answers["/measure"] = () => page([weighIn(3), weighIn(4)]);
  await readings.connect("withings");
  await vi.waitFor(() => expect(readings.get().withings.ended).toMatchObject({ weighIns: 1, occasion: "again" }));
});

it("does not read a second time, at the opening, what a sign-in that has just ended reads", async () => {
  const readings = automatic();
  await Promise.all([readings.connected("polar"), readings.all()]);
  await readings.all();
  expect(asked.filter((one) => one.endsWith("sleep"))).toHaveLength(1);
  expect(readings.get().polar.ended).toMatchObject({ nights: 2, occasion: "first" });
});

it("keeps what the first reading brought until the athlete has read it", async () => {
  const readings = automatic();
  await readings.connected("polar");
  const later = async (minutes: number, sleep: () => BrandAnswer) => {
    vi.setSystemTime(Date.parse(NOW) + minutes * 60_000);
    answers["/v3/users/sleep"] = sleep;
    await readings.all();
    return readings.get().polar.ended;
  };
  expect(await later(6, () => status(500))).toMatchObject({ nights: 2, occasion: "first", cut: null });
  const three = () => ok({ nights: [night("22", "21"), night("23", "22"), night("24", "23")] });
  expect(await later(12, three)).toMatchObject({ nights: 3, occasion: "first", cut: null });
  readings.seen("polar");
  expect(await later(18, three)).toMatchObject({ nights: 0, occasion: "usual" });
});

it("reads nothing by itself of the brand whose page is open", async () => {
  const readings = automatic();
  let come = (_: ConnectEnd) => {};
  connect.mockImplementationOnce(() => new Promise((done) => (come = done)));
  const connecting = readings.connect("polar");
  await readings.all();
  expect(asked).toEqual(["withings /measure"]);
  come({ end: "left" });
  expect(await connecting).toEqual({ end: "left" });
  await readings.all();
  expect(asked).toContain("polar /v3/users/sleep");
});

it("says what the athlete can do about a reading that was cut, and nothing of the rest", async () => {
  const readings = automatic();
  const cut = async (sleep: () => BrandAnswer, exercises = polarAnswers["/v3/exercises"]) => {
    Object.assign(answers, { "/v3/users/sleep": sleep, "/v3/exercises": exercises });
    await readings.now("polar");
    return readings.get().polar.ended?.cut;
  };
  const refused = () => status(403);
  expect(await cut(refused, refused)).toBe("nothing");
  expect(await cut(refused)).toBe("partial");
  expect(await cut(() => status(429))).toBe("unavailable");
  expect(await cut(() => status(500))).toBe("unavailable");
  for (const [problem, said] of [
    ["paused", "state"],
    ["lost", "state"],
    ["unavailable", "unavailable"],
  ] as const) {
    const fails = () => {
      throw new ConnectionError(problem);
    };
    expect(await cut(fails)).toBe(said);
  }
});

it("says that everything came in time after three weeks, and not once days are missing", async () => {
  await readOn("polar", "2026-12-02T08:00:00.000Z");
  const readings = automatic();
  await readings.all();
  expect(readings.get().polar.ended).toMatchObject({ occasion: "inTime", nights: 2 });
  await readOn("polar", "2026-11-20T08:00:00.000Z");
  await readings.now("polar");
  expect(readings.get().polar.ended?.occasion).toBe("usual");
  expect(await brandReading(data, "polar")).toMatchObject({ missedFrom: "2026-11-20", missedTo: "2026-11-26" });
});

it("forgets where the reading was once disconnected, also when one was under way", async () => {
  const readings = automatic();
  await readings.all();
  const reading = readings.now("polar");
  expect(await readings.leave("polar")).toBe("done");
  await reading;
  expect(await data.find(brandReadings, "polar")).toBeNull();
  expect(await data.find(brandReadings, "withings")).not.toBeNull();
  expect(readings.get().polar).toEqual({ running: null, ended: null, leaving: true });

  disconnect.mockRejectedValueOnce(new Error("kept"));
  connections.set({ polar: "none", withings: "connected" });
  await expect(readings.leave("withings")).rejects.toThrow();
  expect(readings.get().withings.leaving).toBe(false);
  expect(await data.find(brandReadings, "withings")).not.toBeNull();
});

it("plans one warning three weeks after the last reading, for a brand that does not keep everything", async () => {
  await readOn("polar", "2026-12-03T08:00:00.000Z");
  await readOn("withings", "2026-12-03T08:00:00.000Z");
  const list = reminderList([], null, await readingWarnings(data));
  expect(list.bodies.brand).toEqual(["Sinon, tes plus anciennes nuits Polar seront perdues."]);
  expect(list.reminders).toEqual([
    {
      key: "polar|2026-12-24",
      session: "",
      kind: "brand",
      date: "2026-12-24",
      time: "10:00:00",
      from: 0,
      until: 7 * 86_400_000,
      title: "Ouvre Chalker avant le 31 déc. 2026",
      address: "/profile/apps/polar",
      always: true,
    },
  ]);
});
