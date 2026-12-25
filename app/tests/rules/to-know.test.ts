import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { MOVEMENT_CATALOGUE_MUSCLES } from "../../src/rules/movement-catalogue-rules";
import type { SessionPart } from "../../src/rules/session";
import type { SessionMap } from "../../src/rules/session-map";
import type { MuscleScores } from "../../src/rules/session-muscles";
import { toKnowLoad, toKnowMuscles, toKnowOf } from "../../src/rules/to-know";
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

describe("the muscles still fatigued", () => {
  it("are those of a high fatigue that the plan works, in the order of the map, with the movement", () => {
    expect(muscles([squat()], tired({ glutes: 12, quads: 10, pecs: 20 }))).toEqual({
      kind: "muscles",
      muscles: ["quads", "glutes"],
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
      movements: ids("Back squat", "Push-up"),
    });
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
    const found = toKnowOf([squat()], map, { fatigue: tired({ quads: 30 }), load }, MOVEMENT_CATALOGUE_MUSCLES);
    expect(found.map(({ kind }) => kind)).toEqual(["muscles", "load"]);
    expect(
      toKnowOf([squat()], map, { fatigue: {}, load: { ...load, mean: null } }, MOVEMENT_CATALOGUE_MUSCLES),
    ).toEqual([]);
  });
});
