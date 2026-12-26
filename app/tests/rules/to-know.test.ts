import { describe, expect, it } from "vitest";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { MOVEMENT_CATALOGUE_MUSCLES } from "../../src/rules/movement-catalogue-rules";
import type { Night } from "../../src/rules/night";
import { nightBandsRead } from "../../src/rules/night-bands";
import type { SessionPart } from "../../src/rules/session";
import type { SessionMap } from "../../src/rules/session-map";
import type { MuscleScores } from "../../src/rules/session-muscles";
import {
  toKnowHeartRate,
  toKnowLastNight,
  toKnowLoad,
  toKnowMuscles,
  toKnowOf,
  toKnowShortNights,
} from "../../src/rules/to-know";
import type { LoadTrend } from "../../src/rules/trends";
import { accessory, forTime, line, movement, movementCatalogue, movements, set, strength } from "../comparison/made-up";

// « À savoir » of ADR 0070: rules of the app alone, without a case of comparison with the C#.

const map: SessionMap = {
  catalogue: movementCatalogue,
  movements,
  records: [],
  withWarmups: true,
  ratiosFor: () => ({}),
};
const tired = (levels: Readonly<Record<string, number | string>>): MuscleScores =>
  Object.fromEntries(Object.entries(levels).map(([muscle, score]) => [muscle, Decimal.of(score)]));
const muscles = (plan: readonly SessionPart[], fatigue: MuscleScores) =>
  toKnowMuscles(plan, map, fatigue, MOVEMENT_CATALOGUE_MUSCLES);
const ids = (...names: string[]) => names.map((name) => movement(name).id);
const squat = () => strength([set("Back squat", 5, 100)]);
const noNights = { reading: null, shortNights: null };

describe("the muscles still fatigued", () => {
  it("are those of a high fatigue that the plan works, in the order of the map, with the movement", () => {
    expect(muscles([squat()], tired({ glutes: 12, quads: 10, pecs: 20 }))).toEqual({
      kind: "muscles",
      muscles: ["quads", "glutes"],
      title: ["quads", "glutes"],
      movements: ids("Back squat"),
    });
  });

  it("are not said under « Élevée », nor when the plan does not work them", () => {
    expect(muscles([squat()], tired({ quads: "9.9" }))).toBeNull();
    expect(muscles([squat()], tired({ pecs: 30 }))).toBeNull();
    expect(muscles([], tired({ quads: 30 }))).toBeNull();
  });

  it("leave out a muscle that a movement only holds, and the warm-ups", () => {
    const support = (movementCatalogue.all.find((m) => m.name === "Back squat")?.muscles.support ?? [])[0];
    expect(support).toBeDefined();
    expect(muscles([squat()], tired({ [support as string]: 30 }))).toBeNull();
    const warmup = strength([set("Back squat", 5, 60, { isWarmup: true })]);
    expect(muscles([warmup], tired({ quads: 30 }))).toBeNull();
    expect(muscles([accessory([line("Back squat", [10])], { isWarmup: true })], tired({ quads: 30 }))).toBeNull();
  });

  it("are named for a plan without a time yet, and name as few movements as cover them", () => {
    const plan = [squat(), forTime(null, [line("Wall ball", [20]), line("Push-up", [10])])];
    expect(muscles(plan, tired({ quads: 30, pecs: 30 }))).toEqual({
      kind: "muscles",
      muscles: ["quads", "pecs"],
      title: ["quads", "pecs"],
      movements: ids("Back squat", "Push-up"),
    });
  });

  it("have in the title the two of the highest fatigue from three on, the highest first", () => {
    const title = (levels: Readonly<Record<string, number | string>>) => muscles([squat()], tired(levels))?.title;
    // Two stay in the order of the map, whatever their fatigues.
    expect(title({ quads: 10, glutes: 30 })).toEqual(["quads", "glutes"]);
    expect(title({ quads: 11, glutes: 20, hamstrings: 30 })).toEqual(["hamstrings", "glutes"]);
    expect(title({ quads: 11, glutes: 20, hamstrings: 30, erectors: 40 })).toEqual(["erectors", "hamstrings"]);
    expect(muscles([squat()], tired({ quads: 11, glutes: 20, hamstrings: 30 }))?.muscles).toEqual([
      "quads",
      "glutes",
      "hamstrings",
    ]);
  });

  it("keep the order of the map between equal fatigues, those of a share that is not exact included", () => {
    const equal = { quads: 12, glutes: 12, hamstrings: 12, erectors: 12 };
    expect(muscles([squat()], tired(equal))?.title).toEqual(["quads", "glutes"]);
    const near = tired({ quads: "11.9999999", glutes: 11, hamstrings: "12.0000001", erectors: 11 });
    expect(muscles([squat()], near)?.title).toEqual(["quads", "hamstrings"]);
  });
});

/** 8 blocks of 7 days: `before` are the 4 before the last one. */
const trend = (before: readonly number[], load: number, unloaded: readonly number[] = []): LoadTrend => {
  const loads = [0, 0, 0, ...before, load];
  return {
    blocks: loads.map((value, i) => ({
      start: "2026-12-01",
      load: value,
      unloaded: unloaded.includes(i) ? 1 : 0,
      cardioDose: null,
    })),
    mean: before.reduce((sum, value) => sum + value, 0) / before.length,
  };
};

describe("the load of the last 7 days", () => {
  it("is said above each of the 4 blocks before and 20 % above their mean", () => {
    expect(toKnowLoad(trend([1000, 900, 1100, 1000], 1200))).toEqual({
      kind: "load",
      load: 1200,
      gap: expect.closeTo(0.2),
    });
  });

  it("is not said under 20 %, nor under the heaviest of the blocks", () => {
    expect(toKnowLoad(trend([1000, 900, 1100, 1000], 1199))).toBeNull();
    expect(toKnowLoad(trend([400, 2000, 400, 400], 2000))).toBeNull();
    expect(toKnowLoad(trend([400, 2000, 400, 400], 1900))).toBeNull();
  });

  it("is not said before 4 blocks of history, nor when one of them holds a session without a load", () => {
    expect(toKnowLoad({ ...trend([1000, 900, 1100, 1000], 2000), mean: null })).toBeNull();
    expect(toKnowLoad(trend([0, 0, 0, 0], 500))).toBeNull();
    expect(toKnowLoad(trend([1000, 900, 1100, 1000], 2000, [3]))).toBeNull();
  });

  it("does not mind a session without a load in the last 7 days, nor before the 4 blocks", () => {
    expect(toKnowLoad(trend([1000, 900, 1100, 1000], 2000, [2, 7]))).not.toBeNull();
  });
});

describe("the findings", () => {
  const load = trend([1000, 900, 1100, 1000], 1500);

  it("come with the muscles first, and none without anything to say", () => {
    const history = { fatigue: tired({ quads: 30 }), load };
    const found = toKnowOf([squat()], map, history, MOVEMENT_CATALOGUE_MUSCLES, noNights);
    expect(found.map(({ kind }) => kind)).toEqual(["muscles", "load"]);
    expect(
      toKnowOf([squat()], map, { fatigue: {}, load: { ...load, mean: null } }, MOVEMENT_CATALOGUE_MUSCLES, noNights),
    ).toEqual([]);
  });
});

const today = "2026-12-24";

interface Made {
  readonly hours?: number;
  readonly rmssd?: number;
  readonly heartRate?: number | null;
  readonly provider?: string;
}

/** 35 nights of 7 h 30 up to today, the RMSSD and heart rate steady; `change` gives what one differs by, or no night. */
const nightsOf = (change: (age: number) => Made | null = () => ({})): readonly Night[] =>
  Array.from({ length: 35 }, (_, age) => {
    const made = change(age);
    if (made === null) return null;
    const { hours = 7.5, rmssd = 60 + (age % 5) * 3, heartRate = 50 + (age % 2) * 2, provider = "polar" } = made;
    const wakeDate = addDays(today, -age);
    return {
      id: `${provider}-${age}`,
      provider,
      wakeDate,
      sourceIds: [String(age)],
      startsAt: `${addDays(wakeDate, -1)}T23:00:00.000Z`,
      endsAt: `${wakeDate}T07:00:00.000Z`,
      durationSeconds: hours * 3600,
      meanRmssd: rmssd,
      meanHeartRate: heartRate,
    };
  }).filter((n) => n !== null);

/** Nights short by their age, 0 the night of today. */
const short = (...ages: number[]) => nightsOf((age) => (ages.includes(age) ? { hours: 5.5 } : {}));
const read = (nights: readonly Night[]) => ({
  reading: nightBandsRead(nights, today),
  shortNights: toKnowShortNights(nights, today),
});

describe("several short nights", () => {
  it("are 3 of the last 4, oldest first, against the usual duration", () => {
    const nights = nightsOf((age) => ({ hours: [7.5, 6, 5.5, 5][age] ?? 7.5 }));
    expect(toKnowShortNights(nights, today)).toEqual({
      kind: "shortNights",
      seconds: [5 * 3600, 5.5 * 3600, 6 * 3600],
      usualSeconds: 7.5 * 3600,
    });
    expect(toKnowShortNights(short(0, 1, 2, 3), today)?.seconds).toHaveLength(4);
  });

  it("are not said for 2 of the last 4, nor for a short night before them", () => {
    expect(toKnowShortNights(short(1, 2), today)).toBeNull();
    expect(toKnowShortNights(short(1, 2, 4, 5), today)).toBeNull();
  });

  it("pass over a night that is missing or without a duration, within the last 7 dates", () => {
    const missing = (gone: readonly number[]) =>
      nightsOf((age) => (gone.includes(age) ? null : { hours: [3, 4].includes(age) || age === 1 ? 5.5 : 7.5 }));
    expect(toKnowShortNights(missing([2]), today)?.seconds).toHaveLength(3);
    const empty = nightsOf((age) => ({ hours: age === 2 ? 0 : [1, 3, 4].includes(age) ? 5.5 : 7.5 }));
    expect(toKnowShortNights(empty, today)?.seconds).toHaveLength(3);
    const few = nightsOf((age) => ({ hours: age < 3 ? 5.5 : age < 7 ? 0 : 7.5 }));
    expect(toKnowShortNights(few, today)).toBeNull();
  });

  it("mix no watch with another", () => {
    // Three short nights of the watch before: the one worn since 2 days starts again.
    const nights = nightsOf((age) => (age < 2 ? { provider: "garmin" } : { hours: age < 5 ? 5.5 : 7.5 }));
    expect(toKnowShortNights(nights, today)).toBeNull();
  });

  // The nights of the last 7 dates give the RMSSD its place; the 3 short ones are with last night, or before it.
  const suggestions = [
    ["none", "not short", [1, 2, 3], null],
    ["lighten", "short", [0, 1, 2], 63],
    ["lighten", "not short", [1, 2, 3], 63],
    ["recover", "short", [0, 1, 2], 40],
    ["recover", "not short", [1, 2, 3], 40],
    ["lightenWod", "short", [0, 1, 2], null],
  ] as const;

  it.each(suggestions)(
    "with the suggestion %s and last night %s, are said once",
    (suggestion, night, ages: readonly number[], rmssd) => {
      const slept = read(
        nightsOf((age) => ({
          ...(ages.includes(age) && { hours: 5.5 }),
          ...(rmssd !== null && age < 7 && { rmssd }),
        })),
      );
      expect(slept.reading?.suggestion).toBe(suggestion);
      expect(slept.reading?.sleep?.isShort).toBe(night === "short");
      const found = toKnowOf([], map, { fatigue: {}, load: trend([1, 1, 1, 1], 0) }, MOVEMENT_CATALOGUE_MUSCLES, slept);
      expect(toKnowLastNight(slept)).toBe(night === "short" ? 3 : null);
      expect(found.map(({ kind }) => kind)).toEqual(night === "short" ? [] : ["shortNights"]);
    },
  );
});

describe("the heart rate of the nights", () => {
  const rate = (bpm: number) => nightsOf((age) => (age < 7 ? { heartRate: bpm } : {}));
  const found = (nights: readonly Night[]) => {
    const reading = nightBandsRead(nights, today);
    return reading && toKnowHeartRate(reading);
  };
  // The baseline is 28 nights of 50 and 52 in turn: a mean of 51, and a standard deviation of √(28/27).
  const sd = Math.sqrt(28 / 27);

  it("is said above its usual values by more than 1 SD, never below", () => {
    expect(found(rate(56))).toEqual({
      kind: "heartRate",
      value: 56,
      low: expect.closeTo(51 - 0.5 * sd),
      high: expect.closeTo(51 + 0.5 * sd),
    });
    expect(found(rate(40))).toBeNull();
    expect(found(rate(51 + 1.01 * sd))).not.toBeNull();
    expect(found(rate(51 + sd))).toBeNull();
    expect(found(nightsOf((age) => ({ heartRate: age < 7 ? 56 : 51 })))).toBeNull();
    expect(found(nightsOf(() => ({ heartRate: null })))).toBeNull();
  });
});

describe("the four findings at once", () => {
  const load = trend([1000, 900, 1100, 1000], 1500);
  const nights = read(
    nightsOf((age) => ({ ...(age > 0 && age < 4 && { hours: 5.5 }), ...(age < 7 && { heartRate: 58 }) })),
  );
  const kinds = (fatigue: MuscleScores, history: LoadTrend, slept = nights) =>
    toKnowOf([squat()], map, { fatigue, load: history }, MOVEMENT_CATALOGUE_MUSCLES, slept).map(({ kind }) => kind);

  it("keep the first two: muscles, short nights, load, heart rate", () => {
    const none = { ...load, mean: null };
    expect(kinds(tired({ quads: 30 }), load)).toEqual(["muscles", "shortNights"]);
    expect(kinds({}, load)).toEqual(["shortNights", "load"]);
    expect(kinds({}, none)).toEqual(["shortNights", "heartRate"]);
    // Last night decides: the count is in « Pourquoi », and its place goes to the next.
    const last = read(nightsOf((age) => ({ ...(age < 3 && { hours: 5.5 }), ...(age < 7 && { heartRate: 58 }) })));
    expect(kinds({}, load, last)).toEqual(["load", "heartRate"]);
  });

  it("have nothing of the nights before the bands are active", () => {
    const nightsBefore = short(1, 2, 3).slice(0, 10);
    expect(read(nightsBefore).reading).toBeNull();
    expect(kinds({}, load, read(nightsBefore))).toEqual(["load"]);
    expect(toKnowLastNight(read(nightsBefore))).toBeNull();
  });
});
