import { describe, expect, it } from "vitest";
import type { LastNight, NightReading, NightSuggestion } from "../../src/rules/night-bands";
import {
  nightPrepClock,
  nightPrepFindings,
  nightPrepGap,
  nightPrepHours,
  nightPrepMs,
  nightPrepPlace,
  nightPrepReason,
} from "../../src/rules/night-prep";

// Not compared with the C#: these are functions inside the markup of _Prep.cshtml, which nothing can call.

const sleep = (isShort: boolean): LastNight => ({
  seconds: 27000,
  usualSeconds: 27000,
  isShort,
  week: [],
  usualBed: 660,
  usualWake: 1110,
});

const reading = (
  value: number,
  suggestion: NightSuggestion,
  isShort: boolean | null,
  deviations = 0,
): NightReading => ({
  rmssd: { value, gap: 0, low: 52, high: 64, deviations },
  heartRate: null,
  sleep: isShort === null ? null : sleep(isShort),
  suggestion,
  provider: "polar",
});

it.each([
  [40, -1.01, "far"],
  [40, -1, "below"],
  [51.9, -0.6, "below"],
  [52, -0.5, "within"],
  [64, 0.5, "within"],
  [64.1, 0.6, "above"],
] as const)("places %d ms, %d deviations from the usual", (value, deviations, place) => {
  expect(nightPrepPlace(reading(value, "none", null, deviations).rmssd)).toBe(place);
});

describe("the findings", () => {
  const list = (given: NightReading) => nightPrepFindings(given).map((f) => `${f.measure} ${f.place} ${f.isDown}`);

  it("starts with the RMSSD, and leaves out a night without sleep", () => {
    expect(list(reading(58, "none", null))).toEqual(["rmssd within false"]);
    expect(list(reading(70, "none", false))).toEqual(["rmssd above false", "sleep within false"]);
    expect(list(reading(45, "lighten", false, -0.8))).toEqual(["rmssd below true", "sleep within false"]);
    expect(list(reading(45, "lighten", true, -0.8))).toEqual(["rmssd below true", "sleep short true"]);
  });

  it("does not count a short night in a recovery", () => {
    expect(list(reading(40, "recover", true, -2))).toEqual(["rmssd far true", "sleep short false"]);
  });

  it("starts with the sleep when it decides alone", () => {
    expect(list(reading(58, "lightenWod", true))).toEqual(["sleep short true", "rmssd within false"]);
  });
});

it.each([
  [reading(40, "recover", true, -2), "recover"],
  [reading(45, "lighten", false, -0.8), "lighten"],
  [reading(45, "lighten", null, -0.8), "lighten"],
  [reading(45, "lighten", true, -0.8), "lightenShort"],
  [reading(58, "lightenWod", true), "lightenWod"],
  [reading(58, "none", false), "noneWithin"],
  [reading(64, "none", null), "noneWithinNoSleep"],
  [reading(65, "none", false), "noneAbove"],
  [reading(65, "none", null), "noneAboveNoSleep"],
] as const)("gives the reason %#", (given, reason) => {
  expect(nightPrepReason(given)).toBe(reason);
});

it("rounds a half to the even number, and a duration down", () => {
  expect([0.125, 0.135, 0.005, -0.125, -0.375, 0].map(nightPrepGap)).toEqual([
    "+12\u202f%",
    "+14\u202f%",
    "0\u202f%",
    "\u221212\u202f%",
    "\u221238\u202f%",
    "0\u202f%",
  ]);
  expect([58.5, 59.5, 58.51].map(nightPrepMs)).toEqual([58, 60, 59]);
  expect([0, 59, 3599, 3600, 27059].map(nightPrepHours)).toEqual([
    { hours: 0, minutes: 0 },
    { hours: 0, minutes: 0 },
    { hours: 0, minutes: 59 },
    { hours: 1, minutes: 0 },
    { hours: 7, minutes: 30 },
  ]);
});

it.each([
  [0, 12, 0],
  [670, 23, 10],
  [719, 23, 59],
  [720, 0, 0],
  [1125, 6, 45],
  [1441, 12, 1],
])("reads %i minutes from noon on the clock", (minutes, hours, rest) => {
  expect(nightPrepClock(minutes)).toEqual({ hours, minutes: rest });
});
