import { describe, expect, it } from "vitest";
import type { BodyWeight } from "../../src/rules/body-weight";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { liftListOf } from "../../src/rules/lift-list";
import { liftPageOf } from "../../src/rules/lift-page";
import { type Movement, movementKeyOf } from "../../src/rules/movement";
import { prAttemptsPageOf } from "../../src/rules/pr-attempts-page";
import { prAttemptsReaderLoad } from "../../src/rules/pr-attempts-reader";
import { prBoardOf } from "../../src/rules/pr-board";
import { progressPageOf } from "../../src/rules/progress-page";
import { retestCandidatesTrainings } from "../../src/rules/retest-candidates";
import { weightChartSummary } from "../../src/rules/weight-chart";
import {
  amrap,
  CREATED,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  record,
  session,
  set,
  strength,
} from "../comparison/made-up";

// The pages of « Haltéro » read the database on the site: the C# cannot be called without one, so they have no
// comparison. The rules they call are compared in the tests of their own names.

const TODAY = "2026-12-21";
const before = (days: number) => addDays(TODAY, -days);
const all = [...movements.values()];
const squat = movement("Back squat");
const deadlift = movement("Deadlift");
const clean = movement("Clean");

const added = (name: string): Movement => ({
  ...squat,
  id: newId(),
  name,
  nameKey: movementKeyOf(name),
  createdByAthleteId: "someone",
});

const weighed = (day: string, kg: number): BodyWeight => ({
  id: newId(),
  weightKg: Decimal.of(kg),
  source: "typed",
  sourceAt: null,
  fatMassKg: null,
  muscleMassKg: null,
  measuredOn: day,
  measuredAt: null,
  createdAt: CREATED,
  updatedAt: CREATED,
});

describe("the PR board", () => {
  const mine = added("Atlas stone");
  const records = [
    { ...record("Back squat", 1, 90, before(5)), movementId: mine.id },
    record("Deadlift", 3, 120, before(300)),
    record("Clean", 1, 60, before(200)),
    record("Back squat", 1, 100, before(200)),
    record("Back squat", 1, 105, before(100)),
    record("Back squat", 3, 90, before(200)),
  ];
  const data = {
    sessions: [
      session(before(9), [strength([set("Back squat", 3, 105)])]),
      session(before(2), [amrap(600, [line("Back squat", [5], [quantity("kg", 100)])])]),
    ],
    records,
    movements: [...all, mine],
    dismissals: [],
  };
  const board = prBoardOf(
    records,
    data.movements,
    movementCatalogue,
    prAttemptsReaderLoad(data, movementCatalogue, TODAY),
  );

  it("has one card per family in the order of the catalogue, then the lifts without one", () => {
    expect(board.map((g) => [g.family, g.rows.map((r) => r.name)])).toEqual([
      ["squat", ["Back squat"]],
      ["deadlift", ["Deadlift"]],
      ["clean", ["Clean"]],
      [null, ["Atlas stone"]],
    ]);
  });

  it("shows the current PR of each rep count, and names the newest set an estimate comes from", () => {
    const row = board[0]?.rows[0];
    expect(row?.prs.map((r) => r?.loadKg.toString() ?? null)).toEqual(["105", "90", null]);
    expect(row?.attempts.map((a) => a.reps)).toEqual([1, 3]);
    expect(row?.source?.on).toBe(before(2));
    expect(board[1]?.rows[0]?.source).toBeNull();
  });
});

describe("the page « PR à tenter »", () => {
  const planned = session(addDays(TODAY, 3), [strength([set("Back squat", 1, 110)])], { isPlanned: true });
  const data = {
    sessions: [
      session(before(2), [strength([set("Back squat", 5, 100)])]),
      ...[30, 40, 50].map((days) => session(before(days), [strength([set("Deadlift", 1, 100)])])),
      planned,
    ],
    records: [
      record("Back squat", 1, 100, before(200)),
      record("Back squat", 3, 100, before(200)),
      record("Deadlift", 1, 150, before(150)),
    ],
    movements: all,
    dismissals: [],
  };
  const page = prAttemptsPageOf(
    { ...data, trainings: retestCandidatesTrainings(data.sessions, TODAY) },
    movementCatalogue,
    TODAY,
  );

  it("has a card per lift with what to attempt, the best rep count and the plan that holds it", () => {
    expect(page.cards.map((c) => [c.name, c.attempts.map((a) => a.reps), c.best.reps, c.planned?.id])).toEqual([
      ["Back squat", [1, 3], 1, planned.id],
    ]);
  });

  it("lists the lifts to test again with the age of their PR in months", () => {
    expect(page.retests.map((r) => [r.name, r.reps, r.loadKg.toString(), r.months])).toEqual([
      ["Deadlift", 1, "150", 5],
    ]);
  });
});

describe("the page of a lift", () => {
  const data = {
    sessions: [session(before(2), [strength([set("Back squat", 3, 100)])])],
    records: [
      record("Back squat", 1, 90, before(400)),
      record("Back squat", 1, 100, before(10)),
      record("Back squat", 3, 80, before(10)),
      record("Deadlift", 1, 200, before(10)),
    ],
    movements: all,
    dismissals: [],
    weights: [weighed(before(12), 80)],
    showsWeight: true,
  };
  const page = (reps: number | null, more = {}) =>
    liftPageOf({ ...data, ...more }, movementCatalogue, TODAY, squat.id, reps);

  it("reads one rep count, the first when the one asked is no choice", () => {
    expect(page(null)?.reps).toBe(1);
    expect(page(2)?.reps).toBe(1);
    expect(page(3)?.history.map((h) => h.record.loadKg.toString())).toEqual(["80"]);
  });

  it("has the history, the attempt, the curve with a point per weighed record and the days without", () => {
    const shown = page(1);
    expect(shown?.history.map((h) => [h.record.loadKg.toString(), h.isCurrentPr, h.ratio?.toString() ?? null])).toEqual(
      [
        ["100", true, "1.25"],
        ["90", false, null],
      ],
    );
    expect(shown?.attempt?.estimateKg.toString()).toBe("110");
    expect(shown?.curve[0]?.day).toBe(before(12));
    expect(shown?.points.map((p) => [p.day, p.loadKg.toString()])).toEqual([[before(10), "100"]]);
    expect(shown?.withoutWeight).toEqual([before(400)]);
    expect(shown?.muscles?.principal).toContain("quads");
  });

  it("has no weight when the athlete hid it", () => {
    const shown = page(1, { showsWeight: false });
    expect(shown?.curve).toEqual([]);
    expect(shown?.history[0]?.ratio).toBeNull();
  });

  it("is not there for what is no lift", () => {
    expect(liftPageOf(data, movementCatalogue, TODAY, "nothing", 1)).toBeNull();
    const other = all.find((m) => !m.isLift);
    expect(liftPageOf(data, movementCatalogue, TODAY, other?.id ?? "", 1)).toBeNull();
  });

  it("has no muscles for a lift that an athlete added", () => {
    const mine = added("Atlas stone");
    expect(liftPageOf({ ...data, movements: [mine] }, movementCatalogue, TODAY, mine.id, 1)?.muscles).toBeNull();
  });
});

describe("the list of the lifts", () => {
  const some = [deadlift, squat, clean, all.find((m) => !m.isLift) ?? squat];

  it("has the lifts alone, by name, filtered by a part of it", () => {
    expect(liftListOf(some, "").lifts.map((m) => m.name)).toEqual(["Back squat", "Clean", "Deadlift"]);
    const found = liftListOf(some, "  SQU ");
    expect([found.total, found.filter, found.lifts.map((m) => m.name)]).toEqual([3, "SQU", ["Back squat"]]);
  });

  it("cuts a filter to the length of a name", () => {
    expect(liftListOf(some, "a".repeat(80)).filter).toHaveLength(60);
  });
});

describe("« Progrès »", () => {
  const records = [
    record("Deadlift", 1, 150, before(3)),
    record("Deadlift", 3, 130, before(2)),
    record("Back squat", 1, 100, before(3)),
    record("Back squat", 1, 110, before(1)),
    record("Clean", 1, 80, before(3)),
  ];

  it("has the lifts with two ratios, in the order of the board", () => {
    const page = progressPageOf(records, all, movementCatalogue, [weighed(before(4), 80)]);
    expect(page.cards.map((c) => c.name)).toEqual(["Back squat", "Deadlift"]);
    expect(page.days.map((d) => d.day)).toEqual([before(3), before(2), before(1)]);
    expect(page.curve).toHaveLength(3);
  });

  it("is empty without a weigh-in", () => {
    expect(progressPageOf(records, all, movementCatalogue, [])).toEqual({ cards: [], days: [], curve: [] });
  });
});

it("says where a curve starts, ends and how far it goes", () => {
  const summary = weightChartSummary([
    { day: before(2), kg: Decimal.of("80") },
    { day: before(1), kg: Decimal.of("82.5") },
    { day: TODAY, kg: Decimal.of("79") },
  ]);
  expect([
    summary?.from,
    summary?.to,
    String(summary?.lowest),
    String(summary?.highest),
    String(summary?.first),
    String(summary?.last),
  ]).toEqual([before(2), TODAY, "79", "82.5", "80", "79"]);
  expect(weightChartSummary([])).toBeNull();
});
