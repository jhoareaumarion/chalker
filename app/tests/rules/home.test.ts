import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { homeGainPercent, homeMusclesOf, homeSkillOf } from "../../src/rules/home-progression";
import { homeToDoOf, toDoCardResult } from "../../src/rules/home-to-do";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { accessory, movements, rest, restLine, session, set, skillCatalogue, strength } from "../comparison/made-up";
import { keyedPartText } from "./part-text-written";

// Not compared with the C#: the selection of « À faire » reads the database of the site, and the line of a card is
// markup there.

const TODAY = "2026-12-24";
const done = (on: string, at: string, rpe: number | null = null) => session(on, [], { performedAt: at, rpe });
const plan = (on: string, at: string) => session(on, [], { performedAt: at, isPlanned: true });

it("shows first the earliest plan of today, and rates the done sessions of today and yesterday", () => {
  const morning = done(TODAY, "08:00:00");
  const yesterday = done("2026-12-23", "19:00:00");
  const early = plan(TODAY, "12:00:00");
  const old = done("2026-12-22", "19:00:00");
  const past = plan("2026-12-20", "19:00:00");
  const older = plan("2026-12-10", "19:00:00");
  const found = homeToDoOf(
    [plan(TODAY, "20:00:00"), yesterday, older, morning, early, old, past, plan("2026-12-25", "09:00:00")],
    TODAY,
  );

  expect(found.shown).toBe(early);
  expect(found.toRate).toEqual([morning, yesterday]);
  expect(found.pastPlans).toEqual([past, older]);
});

it("shows without a plan the latest done today without a rating, else the latest done today", () => {
  const unrated = done(TODAY, "08:00:00");
  const rated = done(TODAY, "18:00:00", 7);
  expect(homeToDoOf([rated, unrated], TODAY)).toMatchObject({ shown: unrated, toRate: [] });
  expect(homeToDoOf([rated, done(TODAY, "07:00:00", 5)], TODAY).shown).toBe(rated);
  expect(homeToDoOf([done("2026-12-23", "07:00:00")], TODAY).shown).toBeNull();
});

it("writes on a card the result of the first part that has one", () => {
  const force = strength([set("Back squat", 5, 90)]);
  const resting = [
    { ...rest(60), position: 0 },
    { ...force, position: 1 },
  ];
  expect(toDoCardResult(keyedPartText, resting, movements)).toBe("Score.Strength(Back squat|Load(90))");
  expect(toDoCardResult(keyedPartText, [accessory([restLine(30)])], movements)).toBeNull();
});

it("rounds the gain to the whole percent, a half away from zero", () => {
  const best = {
    reps: 1,
    prKg: Decimal.of(200),
    estimateKg: Decimal.of(205),
    source: { on: TODAY },
  } as Parameters<typeof homeGainPercent>[0];
  expect(homeGainPercent(best)).toBe(3);
});

it("counts the skills, and names the next one with its best set", () => {
  const nothing = homeSkillOf(
    newSkillProgress(skillCatalogue, {}),
    skillCatalogue.skillsets,
    skillCatalogue.all.length,
  );
  expect(nothing).toMatchObject({ achieved: 0, total: skillCatalogue.all.length, best: null });
  expect(nothing.next).not.toBeNull();
  const all = Object.fromEntries(skillCatalogue.all.map((s) => [s.key, s.levels.at(-1) ?? 1]));
  const full = homeSkillOf(newSkillProgress(skillCatalogue, all), skillCatalogue.skillsets, skillCatalogue.all.length);
  expect(full).toMatchObject({ achieved: skillCatalogue.all.length, next: null, best: null });
});

it("has no priority without a session, and is provisional on a short history", () => {
  const review = { hasSessions: false, historyDays: 0, volume: {}, fatigue: {}, worked: {} };
  expect(homeMusclesOf(review, ["quads"])).toMatchObject({ provisional: false, priority: null, toStrengthen: null });
  expect(homeMusclesOf({ ...review, hasSessions: true, historyDays: 9 }, ["quads"]).provisional).toBe(true);
});
