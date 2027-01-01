import { expect, it } from "vitest";
import { automaticPrsApply } from "../../src/rules/automatic-prs";
import { Decimal } from "../../src/rules/decimal";
import { type PartMovement, type Session, type SessionPart, sessionPartBlocks } from "../../src/rules/session";
import { runStandardOf, sessionAdjustmentLighten, sessionAdjustmentRecover } from "../../src/rules/session-adjustment";
import { sessionTimeRun, sessionTypeDuration } from "../../src/rules/session-rules";
import { newRunResult, type RunExtra, type RunResult, sessionRunFinish } from "../../src/rules/session-run-finish";
import { sessionRunCanScale, sessionRunRounds } from "../../src/rules/session-run-rules";
import { sessionRunSteps } from "../../src/rules/session-run-steps";
import { compare } from "../comparison/compare";
import {
  accessory,
  amrap,
  CREATED,
  emom,
  forTime,
  freeForm,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  rest,
  restLine,
  session,
  set,
  strength,
} from "../comparison/made-up";

interface Input {
  session: Session;
  results?: { step: number; result: RunResult }[];
  extras: RunExtra[];
  scores: SessionPart[];
}

const STARTED = { on: "2026-12-14", at: "18:05:00" };
const NOW = "2026-12-14T19:10:00.000Z";

compare("session-run-finish", ({ session: plan, results, extras, scores }: Input) => {
  if (!results) {
    const parts = plan.parts.toSorted((a, b) => a.position - b.position);
    return { rounds: parts.map(sessionRunRounds), scaled: sessionRunSteps(plan, movements).map(sessionRunCanScale) };
  }
  const done = new Map(results.map(({ step, result }) => [step, result]));
  const byPosition = new Map(scores.map((score) => [score.position, score]));
  const finished = sessionRunFinish(plan, done, STARTED, NOW, extras, byPosition, movements, newId);
  return { finished: finished !== null, session: finished };
});

// The tests of SessionRunTests.cs, RunWodTests.cs, FailedSetsTests.cs, FirstPrSearchTests.cs, RestPartTests.cs,
// BuyInTests.cs, OlderFormatsTests.cs, RenfoBlockTests.cs and SessionAdjustmentTests.cs about the end of a run.

const ROW = movement("Pendlay row").id;

const row = (reps = 12) => line("Pendlay row", [reps], [quantity("kg", 20)]);
const hold = () => line("Plank", [null], [quantity("second", 30)]);
const superset = (times = 3) => accessory([row(), hold(), restLine(90)], { times });
const plan = (...parts: readonly SessionPart[]) => session("2026-12-05", parts, { isPlanned: true });

/** Every step done as planned, by its index. */
const all = (planned: Session) =>
  new Map(
    sessionRunSteps(planned, movements).flatMap((step, i) =>
      step.kind === "rest" ? [] : [[i, newRunResult(step.reps, step.loadKg)] as const],
    ),
  );

function finish(
  planned: Session,
  results: ReadonlyMap<number, RunResult>,
  extras: readonly RunExtra[] = [],
  scores: ReadonlyMap<number, SessionPart> = new Map(),
) {
  return sessionRunFinish(planned, results, STARTED, NOW, extras, scores, movements, newId);
}

function done(...args: Parameters<typeof finish>): Session {
  const finished = finish(...args);
  if (!finished) throw new Error("The run saved nothing");
  return finished;
}

function only<T extends SessionPart["type"]>({ parts }: Session, type: T) {
  const [part, ...others] = parts;
  if (part?.type !== type || others.length > 0) throw new Error(`${parts.map((p) => p.type)} is not one ${type}`);
  return part as Extract<SessionPart, { type: T }>;
}

/** The blocks of a Renfo: "1: R10 H r90 | 2: R12 H r90". */
const told = (part: SessionPart) =>
  sessionPartBlocks(part)
    .map(({ rounds, lines }) => {
      const sets = lines.map((own) =>
        own
          .map((s) =>
            s.restSeconds === null ? `${s.movementId === ROW ? "R" : "H"}${s.reps ?? ""}` : `r${s.restSeconds}`,
          )
          .join("-"),
      );
      return `${rounds}: ${sets.join(" ")}`;
    })
    .join(" | ");

it("a rest line kept by a run keeps all its sets", () => {
  const planned = plan(accessory([row(), restLine(60, 90, 120), hold()], { times: 2 }));
  const results = all(planned);
  results.delete(Math.max(...results.keys()));
  expect(told(only(done(planned, results), "accessory"))).toBe("1: R12 r60-r90-r120 H | 1: R12");
});

it("the sets as planned are kept when the plan is done", () => {
  const planned = plan(superset());
  const results = all(planned).set(0, newRunResult(10, Decimal.of("17.5")));
  results.delete(6);
  const { plannedSets } = done(planned, results);
  expect(plannedSets.map((s) => s.position)).toEqual([0, 1, 2, 3, 4, 5]);
  expect(plannedSets.map((s) => s.reps)).toEqual([12, null, 12, null, 12, null]);
  expect(plannedSets.map((s) => s.loadKg?.toString() ?? null)).toEqual(["20", null, "20", null, "20", null]);
  expect(plannedSets.map((s) => s.seconds)).toEqual([null, 30, null, 30, null, 30]);
});

it("a plan done as written keeps its structure, and the plan received is not changed", () => {
  const planned = plan(superset());
  const finished = done(planned, all(planned));
  expect(finished).toMatchObject({ isPlanned: false, performedOn: STARTED.on, performedAt: "18:05:00" });
  expect(finished.parts).toEqual(planned.parts);
  expect(finished.plannedSets).toHaveLength(6);
  expect(planned).toMatchObject({ isPlanned: true, plannedSets: [] });
});

it("otherwise each line holds the sets done and the part is done once", () => {
  const planned = plan(accessory([row(), restLine(60)], { times: 3 }));
  const part = only(done(planned, all(planned).set(0, newRunResult(10, Decimal.of("17.5")))), "accessory");
  expect([part.times, part.blockRounds]).toEqual([1, null]);
  expect(told(part)).toBe("1: R10-R12-R12");
  expect(part.movements.map((s) => s.quantities[0]?.value.toString())).toEqual(["17.5", "20", "20"]);
});

it.each([
  ["0=10", "1: R10 H r90 | 2: R12 H r90"],
  ["3=10", "1: R12 H r90 | 1: R10 H r90 | 1: R12 H"],
  ["6=10", "2: R12 H r90 | 1: R10 H"],
  ["0=14 3=14 6=14", "3: R14 H r90"],
  ["6=- 7=-", "2: R12 H r90"],
  ["3=- 4=- 6=- 7=-", "1: R12 H"],
  ["4=-", "1: R12 H r90 | 1: R12 r90 | 1: R12 H"],
  ["0=- 1=- 3=0", "1: H r90 | 1: R12 H"],
])("a superset done otherwise keeps its rounds as they were done: %s", (changes, expected) => {
  const planned = plan(superset());
  const results = all(planned);
  for (const [step, reps] of changes.split(" ").map((change) => change.split("="))) {
    if (reps === "-") results.delete(Number(step));
    else results.set(Number(step), newRunResult(Number(reps), Decimal.of(20)));
  }
  const finished = done(planned, results);
  const part = only(finished, "accessory");
  expect(told(part)).toBe(expected);
  expect(part.blockRounds !== null).toBe(expected.includes("|"));
  // Run again, it goes through the same sets in the same order.
  const wereDone = sessionRunSteps(planned, movements).flatMap((step, i) => {
    const result = results.get(i);
    return result && result.reps !== 0 ? [[step.movement, result.reps]] : [];
  });
  const again = sessionRunSteps(finished, movements).filter((step) => step.kind !== "rest");
  expect(again.map((step) => [step.movement, step.reps])).toEqual(wereDone);
});

it("a superset of too many different rounds is told by sets and loses nothing", () => {
  const planned = plan(superset(6));
  const results = all(planned);
  for (let round = 0; round < 6; round++) results.set(round * 3, newRunResult(12 - round, Decimal.of(20)));
  expect(told(only(done(planned, results), "accessory"))).toBe("1: R12-R11-R10-R9-R8-R7 H-H-H-H-H-H");
});

it("a part with nothing done is left out, and a run of nothing saves nothing", () => {
  const planned = plan(superset(1), freeForm("Mobilité"));
  expect(finish(planned, new Map())).toBeNull();
  const last = [...all(planned)].slice(-1);
  expect(only(done(planned, new Map(last)), "free_form").position).toBe(0);
});

it("a Force part done twice keeps every set done", () => {
  const planned = plan(strength([set("Back squat", 5, 80)], { times: 2 }));
  const results = new Map([
    [0, newRunResult(5, Decimal.of(80))],
    [1, newRunResult(3, Decimal.of(85))],
  ]);
  expect(setsOf(done(planned, results))).toEqual(["5 × 80", "3 × 85"]);
});

it("a Force part done keeps the percent it was planned at and the load lifted", () => {
  const at = { prescribedPercent: 75 };
  const planned = plan(
    strength([set("Back squat", 5, 90, at), set("Back squat", 5, 90, at), set("Back squat", 3, 100)]),
  );
  const results = all(planned).set(1, newRunResult(4, Decimal.of("87.5")));
  const { sets } = only(done(planned, results), "strength");
  expect(sets.map((s) => [s.prescribedPercent, s.loadKg?.toString()])).toEqual([
    [75, "90"],
    [75, "87.5"],
    [null, "100"],
  ]);
});

it("a plan has no duration, and a typed one is never overwritten by a run", () => {
  const planned = plan(superset());
  expect(sessionTimeRun(planned, 600, NOW)).toBeNull();
  const timed = sessionTimeRun(done(planned, all(planned)), 3600, NOW);
  expect(timed).toMatchObject({ durationSeconds: 3600, durationSource: "run" });
  const typed = timed && sessionTypeDuration(timed, 1800, NOW);
  expect(typed).toMatchObject({ durationSeconds: 1800, durationSource: "typed" });
  expect(typed && sessionTimeRun(typed, 900, NOW)).toBeNull();
});

// --- A WOD ---

const burpee = movement("Burpee").id;
const round = () => [
  line("Wall ball", [15], [quantity("kg", 9)]),
  line("Burpee", [10]),
  line("Row erg", [null], [quantity("cal", 15)]),
];
const intervals = () => emom(60, 10, [line("Burpee", [5]), line("Wall ball", [6])], { times: 2 });
const renfo = () => accessory([row()]);

it("a WOD done as written keeps its part with its score, and no planned sets", () => {
  const planned = plan(amrap(840, round()), renfo());
  const score = amrap(840, round(), { rounds: 6, extraReps: 12, lastRoundReps: [12, 0, 0] });
  const finished = done(planned, all(planned), [], new Map([[0, score]]));
  expect(finished.isPlanned).toBe(false);
  const [first] = finished.parts;
  expect(first).toMatchObject({ id: planned.parts[0]?.id, durationSeconds: 840, rounds: 6, extraReps: 12 });
  expect(first).toMatchObject({ lastRoundReps: [12, 0, 0], movements: planned.parts[0]?.movements });
  expect(finished.plannedSets.map((s) => s.movementId)).toEqual([ROW]);
});

it("a WOD of a run that differed keeps its type, prescription, lines and mark with its score", () => {
  const fran = { description: "21-15-9", benchmarkKey: "fran", benchmarkVersion: "rx" } as const;
  const planned = plan(forTime(720, [], fran), renfo(), intervals());
  const results = all(planned).set(1, newRunResult(10, Decimal.of("17.5")));
  const scores = new Map<number, SessionPart>([
    [0, forTime(720, [], { outcome: "capped", repsMissing: 38 })],
    [2, emom(60, 10, [], { totalReps: 113 })],
  ]);
  const { parts, plannedSets } = done(planned, results, [], scores);
  expect(parts[0]).toMatchObject({ ...fran, timeCapSeconds: 720, outcome: "capped", repsMissing: 38 });
  expect(parts[2]).toMatchObject({ intervalSeconds: 60, intervalCount: 10, totalReps: 113, times: 2 });
  expect(parts[2]?.movements.map((m) => [m.movementId, m.reps])).toEqual([
    [burpee, 5],
    [movement("Wall ball").id, 6],
  ]);
  expect(plannedSets.map((s) => s.movementId)).toEqual([ROW]);
});

it("a WOD done without its score saves nothing, and one not done needs none", () => {
  const planned = plan(amrap(840, round()), renfo());
  const results = all(planned);
  expect(finish(planned, results)).toBeNull();
  expect(finish(planned, results, [], new Map([[0, emom(60, 10, [], { totalReps: 50 })]]))).toBeNull();
  results.delete(0);
  expect(only(done(planned, results), "accessory").position).toBe(0);
});

it("a planned AMRAP keeps its buy-in through the run", () => {
  const lines = [line("Row erg", [null], [quantity("cal", 15)], { isBuyIn: true }), line("Burpee", [10])];
  const planned = plan(amrap(840, lines));
  const score = amrap(840, lines, { rounds: 6, extraReps: 3, lastRoundReps: [0, 3] });
  const part = only(done(planned, all(planned), [], new Map([[0, score]])), "amrap");
  expect(part).toMatchObject({ rounds: 6, extraReps: 3, lastRoundReps: [0, 3] });
  expect(part.movements.map((m) => m.isBuyIn)).toEqual([true, false]);
});

// --- Failed and added sets ---

const attempt = () =>
  plan(
    strength([
      set("Back squat", 5, 50, { isWarmup: true }),
      set("Back squat", 3, 70, { isWarmup: true }),
      set("Back squat", 1, 100),
      set("Back squat", 1, 105),
      set("Back squat", 1, "107.5"),
    ]),
  );

/** "1 × 105 failed", "3 × 30, 4 left". */
const setsOf = (finished: Session) =>
  only(finished, "strength").sets.map(
    (s) =>
      `${s.reps} × ${s.loadKg}${s.failed ? " failed" : ""}${s.repsInReserve === null ? "" : `, ${s.repsInReserve} left`}`,
  );

const lifted = (reps: number, loadKg: number | string, more: Partial<RunResult> = {}) =>
  newRunResult(reps, Decimal.of(loadKg), more);

const recorded = (finished: Session) =>
  automaticPrsApply(finished, [], NOW, null, newId).added.map((r) => [r.reps, r.loadKg.toString()]);

it("a failed set keeps its load and reps, and is never a record", () => {
  const planned = attempt();
  const results = all(planned)
    .set(3, lifted(1, 105, { failed: true }))
    .set(4, lifted(1, "107.5", { failed: true }));
  const finished = done(planned, results);
  expect(setsOf(finished)).toEqual(["5 × 50", "3 × 70", "1 × 100", "1 × 105 failed", "1 × 107.5 failed"]);
  expect(finished.isPlanned).toBe(false);
  expect(recorded(finished)).toEqual([[1, "100"]]);
});

it("a retry and a lower load are saved after the failed attempt in the order they were done", () => {
  const planned = attempt();
  const results = all(planned).set(3, lifted(1, 105, { failed: true }));
  results.delete(4);
  const extras = [
    { after: 3, result: lifted(1, 105, { failed: true }) },
    { after: 3, result: lifted(1, "102.5") },
  ];
  expect(setsOf(done(planned, results, extras)).slice(2)).toEqual([
    "1 × 100",
    "1 × 105 failed",
    "1 × 105 failed",
    "1 × 102.5",
  ]);
});

it("an extra set is ignored after a warm-up or a step that does not exist", () => {
  const planned = attempt();
  const extras = [
    { after: 0, result: lifted(5, 50) },
    { after: 99, result: lifted(1, 90) },
  ];
  expect(setsOf(done(planned, all(planned), extras))).toHaveLength(5);
});

const search = () =>
  plan(
    strength([set("Bench press", 10, 20, { isWarmup: true }), set("Bench press", 3, 25)], {
      firstPrSearch: true,
      capSeconds: 900,
    }),
  );

it("a search is still one after its run, and keeps the reps in reserve", () => {
  const finished = done(
    search(),
    new Map([
      [0, lifted(10, 20)],
      [1, lifted(3, 25, { repsInReserve: 1 })],
    ]),
  );
  expect(only(finished, "strength").firstPrSearch).toBe(true);
  expect(setsOf(finished)).toEqual(["10 × 20", "3 × 25, 1 left"]);
});

it("the sets a search added keep their order, and its heaviest set of 3 is the record", () => {
  const results = new Map([
    [0, lifted(10, 20)],
    [1, lifted(3, 25, { repsInReserve: 5 })],
  ]);
  const extras = [
    { after: 1, result: lifted(3, 30, { repsInReserve: 4 }) },
    { after: 1, result: lifted(3, "32.5", { repsInReserve: 2 }) },
    { after: 1, result: lifted(3, 35, { repsInReserve: 0 }) },
  ];
  const finished = done(search(), results, extras);
  expect(setsOf(finished)).toEqual([
    "10 × 20",
    "3 × 25, 5 left",
    "3 × 30, 4 left",
    "3 × 32.5, 2 left",
    "3 × 35, 0 left",
  ]);
  expect(recorded(finished)).toEqual([[3, "35"]]);
});

it("a failed set ends the search, and the heaviest completed set of 3 is the record", () => {
  const results = new Map([
    [0, lifted(10, 20)],
    [1, lifted(3, 25, { repsInReserve: 5 })],
  ]);
  const extras = [
    { after: 1, result: lifted(3, 30, { repsInReserve: 3 }) },
    { after: 1, result: lifted(3, "32.5", { failed: true }) },
  ];
  const finished = done(search(), results, extras);
  expect(recorded(finished)).toEqual([[3, "30"]]);
  expect(setsOf(finished).at(-1)).toBe("3 × 32.5 failed");
});

it("a search stopped before any set of 3 records nothing", () => {
  const finished = done(search(), new Map([[0, lifted(10, 20)]]));
  expect(setsOf(finished)).toEqual(["10 × 20"]);
  expect(recorded(finished)).toEqual([]);
});

// --- Rests, older formats and adjusted plans ---

const said = ({ parts }: Session) =>
  parts.map((p) => (p.type === "rest" ? `rest ${p.restSeconds}` : `renfo ${p.movements[0]?.reps}`)).join(", ");

it("done as planned the session keeps its rests", () => {
  const planned = plan(renfo(), rest(120), renfo());
  expect(said(done(planned, all(planned)))).toBe("renfo 12, rest 120, renfo 12");
  expect(finish(planned, new Map())).toBeNull();
});

it.each([
  [[0, 1], "renfo 10, rest 120, renfo 12"],
  [[0, 2], "renfo 10, rest 120, renfo 12"],
  [[1, 2], "renfo 10, rest 60, renfo 12"],
  [[1], "renfo 10"],
])("done otherwise a rest stays between two parts kept: %j", (steps, expected) => {
  const planned = plan(renfo(), rest(120), renfo(), rest(60), renfo());
  const results = new Map(steps.map((step, i) => [step, newRunResult(i === 0 ? 10 : 12, null)]));
  expect(said(done(planned, results))).toBe(expected);
});

it("rounds partly done become sets with a rest each", () => {
  // Rounds of one movement, then a block of another: no superset, whose rounds would stay.
  const second = line("Push-up", [12], [], { block: 1 });
  const planned = plan(accessory([line("Pendlay row", [12]), restLine(90), second], { blockRounds: [3, 3] }));
  const results = all(planned);
  results.delete(Math.max(...results.keys()));
  expect(told(only(done(planned, results), "accessory"))).toBe("1: R12-R12-R12 r90-r90-r90 H12-H12");
});

it("a run counts the rounds of every block", () => {
  expect(sessionRunRounds(accessory([row(), line("Push-up", [12], [], { block: 1 })], { blockRounds: [3, 2] }))).toBe(
    5,
  );
  expect(sessionRunRounds(superset(3))).toBe(3);
});

it("a run follows an active recovery, and that of a lightened plan is saved as if written so", () => {
  const planned = plan(strength([set("Back squat", 5, 60), set("Back squat", 5, 100)]), forTime(720, round()));
  const recovered = sessionAdjustmentRecover(planned, "Récup active · 20 min", newId);
  expect(sessionRunSteps(recovered, movements).map((step) => step.kind)).toEqual(["free"]);

  const standardOf = (own: PartMovement) => runStandardOf(own, movements, movementCatalogue);
  const { session: lightened } = sessionAdjustmentLighten(plan(planned.parts[0] ?? rest(60)), false, standardOf);
  const finished = done(lightened, all(lightened));
  expect(finished).toMatchObject({ isPlanned: false, updatedAt: NOW, createdAt: CREATED });
  expect(setsOf(finished)).toEqual(["5 × 45", "5 × 75"]);
});
