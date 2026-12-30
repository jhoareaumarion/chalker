import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { DURATION_LEAST, DURATION_MOST } from "../../src/rules/duration";
import {
  newRunScore,
  type RunDone,
  type RunEnd,
  runIsRunnable,
  runSave,
  runScoreError,
  runVariants,
} from "../../src/rules/run-model";
import { runResults, runScale } from "../../src/rules/run-progress";
import type { Session, SessionPart } from "../../src/rules/session";
import { sessionReplace } from "../../src/rules/session-rules";
import { sessionRunSteps } from "../../src/rules/session-run-steps";
import {
  accessory,
  amrap,
  CREATED,
  freeForm,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  session,
  set,
  strength,
} from "../comparison/made-up";
import { runWords } from "./run-words";
import { Runner, runOf } from "./runs";

// `OnPost` of Run.cshtml.cs without its database.

const NOW = "2026-12-05T19:00:00.000Z";
const at = (time: string) => Date.parse(`2026-12-05T${time}Z`);
const ATHLETE = { zone: "Europe/Paris", boxCm: Decimal.of(60) };

const plan = (parts: readonly SessionPart[], more: Partial<Session> = {}) =>
  session("2026-12-05", parts, { isPlanned: true, ...more });

const did = (step: number, more: Partial<RunDone> = {}): RunDone => ({
  step,
  extra: false,
  reps: null,
  loadKg: null,
  seconds: null,
  failed: false,
  reserve: null,
  movement: null,
  ...more,
});

const save = (planned: Session, results: readonly RunDone[], more: Partial<RunEnd> = {}) =>
  runSave(
    planned,
    {
      plannedAt: CREATED,
      startedAt: at("18:05:42.900"),
      endedAt: at("18:50:42.899"),
      results,
      scores: new Map(),
      rpe: null,
      durationMinutes: null,
      adjustment: null,
      ...more,
    },
    NOW,
    ATHLETE,
    movements,
    runWords,
    newId,
  );

const mobility = () => plan([freeForm("Mobilité")]);

it("a run is dated from its start on the clock of the athlete, to the minute, and lasts what it lasted", () => {
  const { session: saved, problem } = save(mobility(), [did(0)], { rpe: 7 });
  expect(problem).toBeNull();
  expect(saved).toMatchObject({
    isPlanned: false,
    performedOn: "2026-12-05",
    performedAt: "19:05:00",
    updatedAt: NOW,
    rpe: 7,
    durationSeconds: 2699,
    durationSource: "run",
  });
});

it("a run is dated in the day of the athlete", () => {
  const late = mobility();
  const end = { startedAt: at("23:30:00"), endedAt: at("23:40:00") };
  const later = "2026-12-05T23:50:00.000Z";
  const { session: saved } = runSave(
    late,
    {
      ...end,
      plannedAt: CREATED,
      results: [did(0)],
      scores: new Map(),
      rpe: null,
      durationMinutes: null,
      adjustment: null,
    },
    later,
    ATHLETE,
    movements,
    runWords,
    newId,
  );
  expect(saved).toMatchObject({ performedOn: "2026-12-06", performedAt: "00:30:00", durationSeconds: 600 });
});

it("a start that is missing or to come gives the time of the save, and no duration", () => {
  for (const startedAt of [null, 0, at("19:30:00")]) {
    const { session: saved } = save(mobility(), [did(0)], { startedAt });
    expect(saved).toMatchObject({ performedAt: "20:00:00", durationSeconds: null });
  }
});

it("the end is not after the save, and a run of more than a day has no duration", () => {
  const seconds = (more: Partial<RunEnd>) => save(mobility(), [did(0)], more).session?.durationSeconds;
  expect(seconds({ endedAt: at("23:00:00") })).toBe(3257);
  expect(seconds({ endedAt: null })).toBeNull();
  expect(seconds({ endedAt: at("18:05:43.000") })).toBeNull();
  const day = 86_400_000;
  expect(seconds({ startedAt: Date.parse(NOW) - day, endedAt: Date.parse(NOW) })).toBe(86_400);
  expect(seconds({ startedAt: Date.parse(NOW) - day - 1000, endedAt: Date.parse(NOW) })).toBeNull();
});

it("a typed duration is the one of the session, within its limits", () => {
  const typed = (durationMinutes: number) => save(mobility(), [did(0)], { durationMinutes }).session;
  expect(typed(55)).toMatchObject({ durationSeconds: 3300, durationSource: "typed" });
  expect(typed(DURATION_LEAST)?.durationSeconds).toBe(DURATION_LEAST * 60);
  expect(typed(DURATION_MOST)?.durationSeconds).toBe(DURATION_MOST * 60);
  expect(typed(0)).toMatchObject({ durationSource: "run" });
  expect(typed(100_000)).toMatchObject({ durationSource: "run" });
});

it("only a plan whose day has come is run", () => {
  expect(runIsRunnable(mobility(), "2026-12-05")).toBe(true);
  expect(runIsRunnable(mobility(), "2026-12-04")).toBe(false);
  expect(runIsRunnable({ ...mobility(), isPlanned: false }, "2026-12-05")).toBe(false);
  expect(save({ ...mobility(), performedOn: "2026-12-06" }, [did(0)])).toMatchObject({ problem: "done" });
  expect(save({ ...mobility(), isPlanned: false }, [did(0)])).toMatchObject({ problem: "done" });
});

it("a plan changed since the start is not saved, nor a run of nothing", () => {
  expect(save(mobility(), [did(0)], { plannedAt: NOW })).toEqual({ session: null, problem: "changed", scores: [] });
  expect(save(mobility(), [])).toEqual({ session: null, problem: "empty", scores: [] });
});

it("a WOD done without a valid score is said by its name", () => {
  const planned = plan([amrap(840, [line("Burpee", [10])])]);
  expect(save(planned, [did(0)])).toMatchObject({ problem: "score", scores: [expect.stringMatching(/^AMRAP A : /)] });
  const over = new Map([[0, newRunScore({ rounds: "6", lastRoundState: "partial", lastRound: ["11"] })]]);
  expect(save(planned, [did(0)], { scores: over })).toMatchObject({
    scores: ["AMRAP A : Burpee : un nombre entier de 0 à 10."],
  });
  const good = new Map([[0, newRunScore({ rounds: "6", lastRoundState: "partial", lastRound: ["4"] })]]);
  expect(save(planned, [did(0)], { scores: good }).session?.parts).toMatchObject([{ rounds: 6, extraReps: 4 }]);
});

it("an error about no tile is told by the message of the form", () => {
  const tiles = [{ name: "Row erg", count: 15, unit: "cal" as const }];
  expect(runScoreError(runWords, { code: "lastRoundOverCount", line: 0 }, tiles)).toBe(
    "Row erg : un nombre entier de 0 à 15 cal.",
  );
  const message = runScoreError(runWords, { code: "timeRequired", line: null }, tiles);
  expect(message).toBe(runWords.run("Error.TimeRequired"));
  expect(runScoreError(runWords, { code: "timeRequired", line: 3 }, tiles)).toBe(message);
});

it("a variant takes the place of the movement, with the box of the athlete and no load", () => {
  const planned = plan([accessory([line("Push-up", [12])], { times: 2 })]);
  const { session: saved } = save(planned, [did(0, { reps: 12, movement: "box PIKE push-up" }), did(1, { reps: 12 })]);
  const sets = saved?.parts[0]?.movements ?? [];
  expect(sets.map((s) => movements.get(s.movementId)?.name)).toContain("Box pike push-up");
  const variant = sets.find((s) => s.movementId === movement("Box pike push-up").id);
  expect(variant?.quantities).toMatchObject([{ unit: "cm", value: Decimal.of(60) }]);
});

it("a variant is a movement of the ladder of a set that can be scaled, once a step", () => {
  const steps = sessionRunSteps(
    plan([accessory([line("Push-up", [12]), line("Plank", [null]), line("Push-up", [8])])]),
    movements,
  );
  const variants = (...results: RunDone[]) =>
    [...runVariants(results, steps, Decimal.of(50), movements, movementCatalogue)].map(([i, v]) => [
      i,
      movements.get(v.movementId)?.name,
      v.boxCm?.toString() ?? null,
    ]);
  expect(variants(did(0, { movement: "Knee push-up" }), did(2, { movement: "Box pike push-up" }))).toEqual([
    [0, "Knee push-up", null],
    [2, "Box pike push-up", "50"],
  ]);
  expect(variants(did(0, { movement: "Knee push-up" }), did(0, { movement: "Box pike push-up" }))).toHaveLength(1);
  const none = ["Push-up", "Back squat", "Nothing", ""].map((name) => did(0, { movement: name }));
  expect(none.flatMap((result) => variants(result))).toEqual([]);
  expect(variants(did(1, { movement: "Knee push-up" }), did(9, { movement: "Knee push-up" }))).toEqual([]);
  expect(variants(did(0, { movement: "Knee push-up", extra: true }))).toEqual([]);
  // The first answer of a step counts, even when it is the planned movement.
  expect(variants(did(0, { movement: "Push-up" }), did(0, { movement: "Knee push-up" }))).toEqual([]);
});

it("the first result of a step counts, and one out of its limits is brought back", () => {
  const planned = plan([strength([set("Bench press", 3, 25)], { firstPrSearch: true })]);
  const load = { loadKg: Decimal.of(25) };
  const { session: saved } = save(planned, [
    did(0, { ...load, reps: 3, reserve: 6 }),
    did(0, { ...load, reps: 1 }),
    did(0, { loadKg: Decimal.of(30), reps: 3, reserve: 5, extra: true }),
  ]);
  const [part] = saved?.parts ?? [];
  if (part?.type !== "strength") throw new Error("The Force part is lost");
  expect(part.sets.map((s) => [s.reps, s.loadKg?.toString(), s.repsInReserve])).toEqual([
    [3, "25", null],
    [3, "30", 5],
  ]);

  const hold = plan([accessory([line("Farmer carry", [null], [quantity("kg", 24, true)])])]);
  const { session: held } = save(hold, [did(0, { loadKg: Decimal.of(24), seconds: 400 })]);
  expect(held?.plannedSets).toMatchObject([{ heldSeconds: 45 }]);
});

it("a run that followed an adjustment is saved as if the plan had been written so", () => {
  const planned = plan([strength([set("Back squat", 5, 100)])]);
  const lightened = did(0, { reps: 5, loadKg: Decimal.of(75) });
  const { session: saved } = save(planned, [lightened], { adjustment: "lighten" });
  expect(saved?.parts).toMatchObject([{ sets: [{ reps: 5, loadKg: Decimal.of(75) }] }]);
  expect(saved?.plannedSets).toMatchObject([{ loadKg: Decimal.of(75) }]);
  expect(saved?.adjustment).toBe("lighten");
  const { session: recovered } = save(planned, [did(0)], { adjustment: "recover" });
  expect(recovered?.parts).toMatchObject([{ type: "free_form" }]);
  expect(recovered?.adjustment).toBe("recover");
  expect(save(planned, [did(0, { reps: 5, loadKg: Decimal.of(100) })]).session).not.toHaveProperty("adjustment");
});

it("a session made a plan again forgets the adjustment of its run", () => {
  const { session: saved } = save(mobility(), [did(0)], { adjustment: "lightenWod" });
  if (!saved) throw new Error("not saved");
  const input = { performedOn: "2026-12-06", performedAt: "18:00:00", notes: null, rpe: null, parts: [] };
  const replaced = (planned: boolean) => sessionReplace(saved, { ...input, planned }, NOW, null, movements, newId);
  expect(replaced(false).adjustment).toBe("lightenWod");
  expect(replaced(true)).not.toHaveProperty("adjustment");
});

it("what a run did goes from its progress to the session", () => {
  const parts = [accessory([line("Push-up", [12])], { times: 2 })];
  const run = Runner.begin(runOf(parts)).do((p, progress) => runScale(p, progress, -1));
  run.toTheEnd();
  const { session: saved } = save(plan(parts), runResults(run.plan, run.progress));
  const sets = saved?.parts[0]?.movements.map((s) => [movements.get(s.movementId)?.name, s.reps]);
  expect(sets).toEqual([
    ["Knee push-up", 12],
    ["Push-up", 12],
  ]);
});
