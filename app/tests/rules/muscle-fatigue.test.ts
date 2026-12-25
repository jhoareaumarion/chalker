import { describe, expect, it } from "vitest";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { muscleFatigueEstimate, muscleFatigueOf } from "../../src/rules/muscle-fatigue";
import { musclePriorityLevels } from "../../src/rules/muscle-priority";
import type { ScoredSession } from "../../src/rules/muscle-volume";
import { compare } from "../comparison/compare";

interface Input {
  sessions: ScoredSession[];
  today: string;
  muscles: string[];
}

// The site keeps a half-life of 1.5 days where the app takes 1 (#1267): the cases are compared at that of the site.
const SITE_HALF_LIFE_DAYS = 1.5;

// Strict, without a tolerance: the power gives the same double as the C# for each of the seven ages that count.
compare("muscle-fatigue", ({ sessions, today, muscles }: Input) => {
  const fatigue = muscleFatigueEstimate(sessions, today, SITE_HALF_LIFE_DAYS);
  return {
    fatigue,
    levels: muscleFatigueOf(sessions, today, muscles, SITE_HALF_LIFE_DAYS),
    priority: musclePriorityLevels({}, fatigue, muscles),
  };
});

describe("the fatigue of the app, with its half-life of 1 day", () => {
  const today = "2026-12-15";
  const scored = (age: number, quads: number) => ({
    performedOn: addDays(today, -age),
    scores: { quads: Decimal.of(quads) },
  });
  const quads = (age: number, score: number) => muscleFatigueEstimate([scored(age, score)], today).quads?.toString();
  const levels = (age: number, score: number) => muscleFatigueOf([scored(age, score)], today, ["quads"]);
  const only = (level: "principal" | "secondary" | "support") => ({
    principal: [],
    secondary: [],
    support: [],
    [level]: ["quads"],
  });

  it("halves a score each day", () => {
    expect([0, 1, 2].map((age) => quads(age, 10))).toEqual(["10", "5", "2.5"]);
  });

  it("counts today and the 6 days before", () => {
    expect(quads(6, 64)).toBe("1");
    expect(quads(7, 64)).toBeUndefined();
    expect(quads(-1, 64)).toBeUndefined();
  });

  it("goes down a level each day, then leaves the map", () => {
    expect([0, 1, 2].map((age) => levels(age, 10))).toEqual([only("principal"), only("secondary"), only("support")]);
    expect(levels(3, 10)).toBeNull();
  });
});
