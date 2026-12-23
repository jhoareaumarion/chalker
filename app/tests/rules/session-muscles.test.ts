import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { movementCatalogueFind } from "../../src/rules/movement-catalogue";
import type { SessionPart } from "../../src/rules/session";
import {
  type EffortOfSet,
  type MuscleScores,
  type MuscleThresholds,
  muscleScoreOf,
  muscleScoresSum,
  SESSION_MUSCLES_THRESHOLDS,
  sessionMusclesLevels,
  sessionMusclesOf,
  sessionMusclesScores,
  sessionMusclesWork,
} from "../../src/rules/session-muscles";
import { compare } from "../comparison/compare";
import {
  accessory,
  amrap,
  line,
  movement,
  movementCatalogue,
  movements,
  rest,
  set,
  strength,
} from "../comparison/made-up";

const seed = (id: string) => movementCatalogueFind(movementCatalogue, movements.get(id)?.nameKey ?? "");
const levelsOf = (id: string) => seed(id)?.muscles ?? null;
const isRest = (id: string) => seed(id)?.isRest === true;

interface Input {
  parts?: SessionPart[];
  /** Null for the made-up effort of the subject, which shows what the rule gives. */
  effort?: Decimal | null;
  scores?: MuscleScores;
  thresholds?: MuscleThresholds;
  muscles: string[];
}

compare("session-muscles", ({ parts, effort, scores, thresholds, muscles }: Input) => {
  if (scores && thresholds) return { levels: sessionMusclesLevels(scores, thresholds, muscles) };
  const effortOf: EffortOfSet = (_, reps, loadKg) =>
    effort ??
    Decimal.of(reps ?? 7)
      .times(loadKg ?? 3)
      .dividedBy(100);
  const result = (skipWarmups: boolean) => ({
    levels: sessionMusclesOf(parts ?? [], levelsOf, isRest, effortOf, muscles, skipWarmups),
    scores: sessionMusclesScores(parts ?? [], levelsOf, isRest, effortOf, skipWarmups),
    work: sessionMusclesWork(parts ?? [], levelsOf, isRest, effortOf, skipWarmups),
  });
  return { withoutWarmups: result(true), withWarmups: result(false) };
});

describe("the muscles of a session", () => {
  const one = () => Decimal.of(1);
  const muscles = ["quads", "glutes", "hamstrings", "erectors", "abs", "lats", "traps", "delts", "biceps", "triceps"];
  const sets = (lift: string, count: number) => Array.from({ length: count }, () => set(lift, 5, 40));
  const of = (parts: readonly SessionPart[]) => sessionMusclesOf(parts, levelsOf, isRest, one, muscles);

  it("uses the thresholds of the site", () => {
    expect(SESSION_MUSCLES_THRESHOLDS).toStrictEqual({
      principal: Decimal.of(5),
      secondary: Decimal.of(3),
      support: Decimal.of(1),
    });
  });

  it("reaches principal at five, and a support muscle counts nothing", () => {
    // Delts: 4 from the presses, 2 from the cleans.
    expect(of([strength([...sets("Clean", 4), ...sets("Strict press", 4)])])).toEqual({
      principal: ["delts"],
      secondary: ["glutes"],
      support: ["quads", "hamstrings", "erectors", "abs", "traps", "triceps"],
    });
  });

  it("counts a set per two minutes of a WOD, shared between its movements", () => {
    const wod = amrap(1200, [
      line("Pull-up", [10]),
      line("Air squat", [10]),
      line("Rest", [null], [], { restSeconds: 60 }),
    ]);
    expect(of([wod])?.principal).toEqual(["quads", "lats", "biceps"]);
  });

  it("gives the movements what adds up to the scores of the session", () => {
    const parts = [
      strength([...sets("Clean", 4), ...sets("Strict press", 4)]),
      amrap(1200, [line("Pull-up", [10]), line("Air squat", [10]), line("Rest", [null], [], { restSeconds: 60 })]),
    ];
    const work = sessionMusclesWork(parts, levelsOf, isRest, one);
    expect(muscleScoresSum(work.map((w) => w.scores))).toStrictEqual(
      sessionMusclesScores(parts, levelsOf, isRest, one),
    );
    expect(work.map((w) => movements.get(w.movementId)?.name)).toEqual([
      "Clean",
      "Strict press",
      "Pull-up",
      "Air squat",
    ]);
  });

  it("counts the rounds of a block for each of its lines", () => {
    const blocks = accessory([line("Back squat", [10]), line("Pull-up", [10], [], { block: 1 })], {
      blockRounds: [3, 2],
    });
    const apart = [
      accessory([line("Back squat", [10])], { times: 3 }),
      accessory([line("Pull-up", [10])], { times: 2 }),
    ];
    const scores = (parts: readonly SessionPart[]) => sessionMusclesScores(parts, levelsOf, isRest, one);
    expect(scores([blocks])).toStrictEqual(scores(apart));
  });

  it("gives nothing for a rest between two parts", () => {
    const renfo = accessory([line("Air squat", [10])]);
    expect(of([renfo, rest(1800)])).toEqual(of([renfo]));
  });

  it("gives the effort the movement, the reps and the load of each set", () => {
    const seen: unknown[] = [];
    const effort: EffortOfSet = (...args) => {
      seen.push(args);
      return Decimal.of(1);
    };
    sessionMusclesScores(
      [strength([set("Clean", 3, "62.5")]), accessory([line("Air squat", [10])])],
      levelsOf,
      isRest,
      effort,
    );
    expect(seen).toStrictEqual([
      [movement("Clean").id, 3, Decimal.of("62.5")],
      [movement("Air squat").id, 10, null],
    ]);
  });

  it("reads 0 for a muscle that is missing, whatever its name", () => {
    expect(muscleScoreOf({}, "constructor")).toStrictEqual(Decimal.of(0));
  });
});
