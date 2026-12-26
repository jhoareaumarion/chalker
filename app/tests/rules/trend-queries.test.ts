import { describe, expect, it } from "vitest";
import {
  trendQueriesFirstDone,
  trendQueriesLoad,
  trendQueriesNightsSince,
  trendsPageClock,
  trendsPageHours,
  trendsPageIsLastWeek,
  trendsPageOf,
  trendsPageRange,
  trendsPageSources,
  trendsPageSpread,
} from "../../src/rules/trend-queries";
import { loadTrendCurrent } from "../../src/rules/trends";
import { ago, loaded, night, nights, TODAY, workout } from "./watch-data";

// Not compared with the C#: TrendQueries.cs reads its database.

const ZONES = [600, 0, 0, 0, 600];

describe("the loads", () => {
  it("counts the done sessions of the 56 days up to today", () => {
    const sessions = [
      loaded(0),
      loaded(0, { isPlanned: true }),
      loaded(-1),
      loaded(55, { rpe: 1 }),
      loaded(56, { rpe: 10 }),
      loaded(10, { rpe: null }),
    ];
    const { trend, watched } = trendQueriesLoad(sessions, [], TODAY, false);
    expect(trend.blocks.map((block) => block.load)).toEqual([60, 0, 0, 0, 0, 0, 0, 300]);
    expect(trend.blocks.map((block) => block.unloaded)).toEqual([0, 0, 0, 0, 0, 0, 1, 0]);
    expect(trend.mean).toBe(0);
    expect(watched).toEqual([]);
  });

  it("knows the first done session ever, older than the blocks", () => {
    expect(trendQueriesFirstDone([loaded(3), loaded(90), loaded(100, { isPlanned: true })], TODAY)).toBe(ago(90));
    expect(trendQueriesFirstDone([loaded(-1), loaded(2, { isPlanned: true })], TODAY)).toBeNull();
    expect(trendQueriesLoad([loaded(3)], [], TODAY, true).trend.mean).toBeNull();
    expect(trendQueriesLoad([loaded(3), loaded(90)], [], TODAY, true).trend.mean).toBe(0);
  });

  it("takes the duration of the linked workout, and its dose with a watch app only", () => {
    const [typed, watch, unrated] = [
      loaded(1),
      loaded(2, { durationSeconds: null, durationSource: null }),
      loaded(3, { rpe: null, durationSeconds: null, durationSource: null }),
    ];
    const workouts = [
      workout("2026-12-21T17:30:00Z", { sessionId: typed.id, zoneSeconds: ZONES }),
      workout("2026-12-20T17:30:00Z", { sessionId: watch.id, durationSeconds: 1800, provider: "garmin" }),
      workout("2026-12-19T17:30:00Z", { sessionId: unrated.id, zoneSeconds: ZONES }),
      workout("2026-12-19T17:30:00Z", { zoneSeconds: ZONES }),
    ];
    const connected = trendQueriesLoad([typed, watch, unrated], workouts, TODAY, true);
    expect(loadTrendCurrent(connected.trend)).toMatchObject({ load: 450, unloaded: 1, cardioDose: 120 });
    expect(connected.watched).toEqual([
      { day: ago(1), provider: "polar", inLoad: false, inDose: true },
      { day: ago(2), provider: "garmin", inLoad: true, inDose: false },
      { day: ago(3), provider: "polar", inLoad: false, inDose: true },
    ]);
    const alone = trendQueriesLoad([typed, watch, unrated], workouts, TODAY, false);
    expect(loadTrendCurrent(alone.trend)).toMatchObject({ load: 450, cardioDose: null });
    expect(alone.watched.map((w) => w.inDose)).toEqual([false, false, false]);
  });
});

it("reads the nights of the bands of the first day, 34 before it", () => {
  const all = [night(-1), night(0), night(10), night(44), night(45)];
  expect(trendQueriesNightsSince(all, ago(10), TODAY).map((n) => n.wakeDate)).toEqual([ago(0), ago(10), ago(44)]);
});

describe("the page", () => {
  it("names the watches of the loads of the chart, and of the dose of the last 7 days", () => {
    const sessions = [
      loaded(1),
      loaded(6),
      loaded(7),
      loaded(40, { durationSeconds: null, durationSource: null }),
      loaded(41, { durationSeconds: null, durationSource: null }),
    ];
    const by = (i: number, provider: string, zoneSeconds: number[] | null) =>
      workout("2026-12-01T17:30:00Z", { sessionId: sessions[i]?.id ?? null, provider, zoneSeconds });
    const read = (workouts: ReturnType<typeof by>[]) =>
      trendsPageOf(sessions, workouts, [], TODAY, "UTC", true).loadProviders;
    expect(read([by(0, "typed", null)])).toEqual([]);
    expect(read([by(1, "dose", ZONES)])).toEqual(["dose"]);
    expect(read([by(2, "old dose", ZONES)])).toEqual([]);
    expect(read([by(3, "load", null), by(4, "load", null)])).toEqual(["load"]);
  });

  it("shows the nights when the bands are active today, and the sleep, with a watch app only", () => {
    const all = nights(0, 40);
    const page = trendsPageOf([], [], all, TODAY, "Europe/Paris", true);
    expect(page.nights).toHaveLength(56);
    expect(page.nights?.at(-1)?.rmssd).not.toBeNull();
    // The first day reads the 34 nights before the chart.
    expect(trendsPageOf([], [], nights(0, 91), TODAY, "UTC", true).nights?.[0]?.rmssd).not.toBeNull();
    // Bedtimes at 23:30 in Paris.
    expect(page.sleep.map((week) => week.bedtimeMinutes)).toEqual([1410, 1410, 1410, 1410]);
    expect(trendsPageOf([], [], all.slice(0, 10), TODAY, "Europe/Paris", true).nights).toBeNull();
    const without = trendsPageOf([], [], all, TODAY, "Europe/Paris", false);
    expect([without.nights, without.sleep]).toEqual([null, []]);
  });
});

it.each([
  [0, 0, 0],
  [29, 0, 0],
  [30, 0, 1],
  [3569, 0, 59],
  [3570, 1, 0],
  [27029, 7, 30],
  [27030, 7, 31],
])("writes %i s to the nearest minute", (seconds, hours, minutes) => {
  expect(trendsPageHours(seconds)).toEqual({ hours, minutes });
});

// What Pages/Trends/Index.cshtml works out as it writes the page.
it("names 7 days, a week, a spread, a bedtime and the watches as the page does", () => {
  expect(trendsPageRange("2026-12-18")).toEqual({ first: "2026-12-18", last: "2026-12-24", sameMonth: true });
  expect(trendsPageRange("2026-11-30")).toEqual({ first: "2026-11-30", last: "2026-12-06", sameMonth: false });
  expect(trendsPageIsLastWeek("2026-12-14", "2026-12-21")).toBe(true);
  expect(trendsPageIsLastWeek("2026-12-14", "2026-12-27")).toBe(true);
  expect(trendsPageIsLastWeek("2026-12-07", "2026-12-21")).toBe(false);
  expect(trendsPageSpread(59)).toEqual({ hours: 0, minutes: 59 });
  expect(trendsPageSpread(65)).toEqual({ hours: 1, minutes: 5 });
  expect(trendsPageClock(0)).toBe("00:00");
  expect(trendsPageClock(1385)).toBe("23:05");
  const point = { day: TODAY, rmssd: null, heartRate: null };
  const week = { monday: TODAY, meanSeconds: 1, bedtimeMinutes: 0, spreadMinutes: 0 };
  expect(
    trendsPageSources({
      load: { blocks: [], mean: null },
      loadProviders: ["garmin"],
      nights: [
        { ...point, provider: null },
        { ...point, provider: "polar" },
      ],
      sleep: [{ ...week, providers: ["polar", "garmin"] }],
    }),
  ).toEqual({
    load: ["garmin"],
    nights: ["polar"],
    sleep: ["polar", "garmin"],
    all: ["garmin", "polar", "polar", "garmin"],
  });
});
