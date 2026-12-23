import { describe, expect, it } from "vitest";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import {
  type MuscleReview,
  muscleReviewLoad,
  muscleReviewPriority,
  muscleReviewProvisional,
  musclesModelUntouched,
  progressionMusclesToStrengthen,
} from "../../src/rules/muscle-review";
import { muscleVolumeLevels } from "../../src/rules/muscle-volume";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session, SessionPart } from "../../src/rules/session";
import type { SessionMap } from "../../src/rules/session-map";
import { compare } from "../comparison/compare";
import {
  accessory,
  forTime,
  line,
  movementCatalogue,
  movements,
  record,
  session,
  set,
  strength,
} from "../comparison/made-up";

compare("muscle-review", ({ review, muscles }: { review: MuscleReview; muscles: string[] }) => ({
  provisional: muscleReviewProvisional(review),
  priority: muscleReviewPriority(review, muscles),
}));

// MuscleReview.Load reads the database of the site: the cases of MuscleReviewTests, and the branches they leave.
describe("the muscle review of a day", () => {
  const today = "2026-12-15";
  const muscles = [
    "quads",
    "glutes",
    "hamstrings",
    "calves",
    "erectors",
    "abs",
    "lats",
    "traps",
    "pecs",
    "delts",
    "biceps",
    "triceps",
    "forearms",
  ];
  const map = (records: readonly RepMaxRecord[] = [], withWarmups = true): SessionMap => ({
    catalogue: movementCatalogue,
    movements,
    records,
    withWarmups,
    ratiosFor: () => ({}),
  });
  const on = (age: number, parts: readonly SessionPart[], more: Partial<Session> = {}) =>
    session(addDays(today, -age), parts, more);
  const tenSquats = () => strength(Array.from({ length: 10 }, () => set("Back squat", 5, 80)));
  const squats = (age: number, more: Partial<Session> = {}) => on(age, [tenSquats()], more);
  const load = (firstAge: number | null, sessions: readonly Session[], of = map()) =>
    muscleReviewLoad(firstAge === null ? null : addDays(today, -firstAge), sessions, of, today, muscles);

  it("is empty without a done session, and has no priority", () => {
    const review = load(null, [squats(0, { isPlanned: true })]);
    expect(review).toStrictEqual({ hasSessions: false, historyDays: 0, volume: {}, fatigue: {}, worked: {} });
    expect(muscleReviewPriority(review, muscles)).toBeNull();
    expect(muscleReviewProvisional(review)).toBe(true);
  });

  it("averages a first day over a week, provisionally", () => {
    const review = load(0, [squats(0)]);
    expect(review.historyDays).toBe(7);
    expect(muscleReviewProvisional(review)).toBe(true);
    expect(review.volume).toStrictEqual({
      quads: Decimal.of(10),
      glutes: Decimal.of(10),
      hamstrings: Decimal.of(5),
      erectors: Decimal.of(5),
    });
    expect(review.fatigue).toStrictEqual(review.volume);
    const volume = muscleVolumeLevels(review.volume, muscles);
    const others = ["calves", "abs", "lats", "traps", "pecs", "delts", "biceps", "triceps", "forearms"];
    expect(volume).toEqual({ principal: ["quads", "glutes"], secondary: ["hamstrings", "erectors"], support: [] });
    expect(musclesModelUntouched(volume, muscles)).toEqual(others);
    expect(progressionMusclesToStrengthen(muscleReviewPriority(review, muscles))).toEqual(others);
  });

  it("divides by the days since the first session", () => {
    const review = load(10, [squats(10)]);
    expect(review.historyDays).toBe(11);
    expect(review.volume.quads).toStrictEqual(Decimal.of(10).dividedBy(Decimal.of(11).dividedBy(7)));
    expect(review.fatigue).toStrictEqual({});
  });

  it("counts neither a plan, nor a session of tomorrow, nor one of 21 days ago", () => {
    const review = load(25, [squats(25), squats(21), squats(-1), squats(3, { isPlanned: true })]);
    expect(review.volume).toStrictEqual({});
    expect(Object.values(review.worked).flat()).toEqual([]);
    expect(Object.keys(review.worked)).toEqual(muscles);
    expect(muscleReviewProvisional(review)).toBe(false);
    expect(musclesModelUntouched(muscleVolumeLevels(review.volume, muscles), muscles)).toEqual(muscles);
    expect(muscleReviewPriority(review, muscles)?.principal).toEqual(muscles);
  });

  it("lists the sessions of a muscle by day then time, the most recent first", () => {
    const sessions = [
      squats(20, { id: "oldest" }),
      squats(2, { id: "morning", performedAt: "07:00:00" }),
      squats(0, { id: "today", performedAt: "06:00:00" }),
      squats(2, { id: "evening", performedAt: "19:30:00" }),
      squats(2, { id: "evening too", performedAt: "19:30:00" }),
    ];
    const review = load(20, sessions);
    expect(review.worked.quads?.map((s) => s.id)).toEqual(["today", "evening", "evening too", "morning", "oldest"]);
    expect(review.worked.quads?.[3]).toStrictEqual({
      id: "morning",
      performedOn: addDays(today, -2),
      performedAt: "07:00:00",
      score: Decimal.of(10),
      movements: [{ name: "Back squat", principal: true, score: Decimal.of(10) }],
    });
    expect(review.worked.pecs).toEqual([]);
  });

  it("lists the movements that gave the score, the most first, principal as the catalogue says", () => {
    const review = load(1, [
      on(1, [
        accessory([line("Back squat", [5])], { times: 2 }),
        accessory([line("Deadlift", [5])], { times: 3 }),
        accessory([line("Bench press", [5])]),
        // Neither a cap nor a time: it gives 0, and is not listed.
        forTime(null, [line("Romanian deadlift", [10])]),
      ]),
    ]);
    const [worked] = review.worked.hamstrings ?? [];
    expect(worked).toStrictEqual({
      id: expect.any(String),
      performedOn: addDays(today, -1),
      performedAt: "18:30:00",
      score: Decimal.of(4),
      movements: [
        { name: "Deadlift", principal: true, score: Decimal.of(3) },
        { name: "Back squat", principal: false, score: Decimal.of(1) },
      ],
    });
  });

  it("scores each session with the records of its day", () => {
    const heavy = [record("Back squat", 1, 200, addDays(today, -2))];
    const review = load(3, [squats(3), squats(1)], map(heavy));
    // 80 kg of 200 leaves 40 reps: a quarter from the day of the record.
    expect(review.worked.quads?.map((s) => s.score.toString())).toEqual(["2.5", "10"]);
  });

  it("counts the warm-ups when the feature is off", () => {
    const warm = on(0, [{ ...tenSquats(), isWarmup: true }]);
    expect(load(0, [warm]).volume).toStrictEqual({});
    expect(load(0, [warm], map([], false)).volume.quads).toStrictEqual(Decimal.of(10));
  });

  it("names the highest level that has muscles", () => {
    const levels = { principal: [], secondary: [], support: [] };
    expect(progressionMusclesToStrengthen(null)).toBeNull();
    expect(progressionMusclesToStrengthen(levels)).toBeNull();
    expect(progressionMusclesToStrengthen({ ...levels, support: ["abs"] })).toEqual(["abs"]);
    expect(progressionMusclesToStrengthen({ ...levels, secondary: ["lats"], support: ["abs"] })).toEqual(["lats"]);
  });
});
