import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { runSave } from "../../src/rules/run-model";
import {
  runChangeReps,
  runIsChanged,
  runRate,
  runRatedSets,
  runResults,
  runScale,
  runSkip,
  runUndo,
} from "../../src/rules/run-progress";
import { runRecap } from "../../src/rules/run-recap";
import type { SessionPart } from "../../src/rules/session";
import { planTexts } from "../../src/texts/texts";
import { accessory, freeForm, line, movements, newId, quantity, restLine, session } from "../comparison/made-up";
import { runWords } from "./run-words";
import { Runner, runOf, START } from "./runs";

// The reps in reserve of a proposed Renfo (#1369, ADR 0075).

const description = planTexts("Plan.Part.Reps", "12", "15");
const kg = (load: number) => [quantity("kg", load)];
const bench = (more = {}) =>
  accessory([line("Bench press", [12], kg(60)), restLine(120)], { times: 2, description, ...more });
const superset = () =>
  accessory([line("DB Row", [12], kg(20)), line("Push-up", [12]), restLine(90)], { times: 2, description });

const begin = (...parts: readonly SessionPart[]) => Runner.begin(runOf(parts));
const asked = ({ plan, progress }: Runner) => runRatedSets(plan, progress).map(({ name, reserve }) => [name, reserve]);
const say = (run: Runner, name: string, reserve: number | null) => {
  const set = runRatedSets(run.plan, run.progress).find((s) => s.name === name);
  if (!set) throw new Error(`${name} is not asked`);
  return run.do((_, progress) => runRate(progress, set, reserve));
};

describe("the question", () => {
  it("comes once, on the rest after the last set of the movement", () => {
    const run = begin(bench(), freeForm("Mobilité"));
    run.main();
    expect(asked(run)).toEqual([]); // between its two sets
    run.wait(120);
    run.main();
    expect(run.current.step.kind).toBe("rest");
    expect(asked(run)).toEqual([["Bench press", null]]);
  });

  it("is answered, changed and taken back, 0 being an answer", () => {
    const run = begin(bench(), freeForm("Mobilité")).to(3);
    expect(asked(say(run, "Bench press", 0))).toEqual([["Bench press", 0]]);
    expect(asked(say(run, "Bench press", 5))).toEqual([["Bench press", 5]]);
    expect(asked(say(run, "Bench press", null))).toEqual([["Bench press", null]]);
  });

  it("waits for nothing: the rest ends without an answer", () => {
    const run = begin(bench(), freeForm("Mobilité")).to(3);
    run.wait(120);
    expect(run.progress.part).toBe(1);
    expect(asked(run)).toEqual([]);
  });

  it("asks both movements of a superset at the same rest", () => {
    const run = begin(superset(), freeForm("Mobilité")).to(5);
    expect(asked(run)).toEqual([
      ["DB Row", null],
      ["Push-up", null],
    ]);
    say(run, "Push-up", 2);
    expect(asked(run)).toEqual([
      ["DB Row", null],
      ["Push-up", 2],
    ]);
  });

  it("opens the summary after the last movement, which no rest follows, and only for that one", () => {
    const run = begin(superset(), bench()).toTheEnd();
    expect(run.progress.screen).toBe("end");
    expect(asked(run)).toEqual([["Bench press", null]]);
  });

  it("comes back with « Série précédente », with its answer", () => {
    const run = begin(bench(), freeForm("Mobilité")).to(3);
    say(run, "Bench press", 3).do(runUndo);
    expect(asked(run)).toEqual([]);
    run.main();
    expect(asked(run)).toEqual([["Bench press", 3]]);
  });

  it("is not asked of a set passed, of no rep or done with a variant, nor of a Renfo without a target", () => {
    const last = () => begin(bench(), freeForm("Mobilité")).to(2);
    expect(asked(last().do(runSkip))).toEqual([]);
    const none = last();
    for (let i = 0; i < 12; i++) none.do((plan, progress) => runChangeReps(plan, progress, -1));
    none.main();
    expect(asked(none)).toEqual([]);
    const pull = accessory([line("Pull-up", [12])], { description });
    const variant = begin(pull).do((plan, progress) => runScale(plan, progress, -1));
    expect(asked(variant.toTheEnd())).toEqual([]);
    expect(asked(begin(pull).toTheEnd())).toEqual([["Pull-up", null]]);
    expect(asked(begin(bench({ description: null })).toTheEnd())).toEqual([]);
  });
});

describe("the answer", () => {
  const save = ({ plan, progress }: Runner, parts: readonly SessionPart[]) => {
    const planned = session("2026-12-05", parts, { isPlanned: true });
    const { session: saved } = runSave(
      planned,
      {
        plannedAt: planned.updatedAt,
        startedAt: START,
        endedAt: START + 1_800_000,
        results: runResults(plan, progress),
        scores: new Map(),
        rpe: null,
        durationMinutes: null,
        adjustment: null,
      },
      "2026-12-05T20:00:00.000Z",
      { zone: "Europe/Paris", boxCm: Decimal.of(60) },
      movements,
      runWords,
      newId,
    );
    if (!saved) throw new Error("not saved");
    return saved;
  };

  it("is kept on the last planned set of its movement, and the session is still done as planned", () => {
    const parts = [superset()];
    const run = begin(...parts).toTheEnd();
    say(run, "DB Row", 0);
    const saved = save(run, parts);
    expect(saved.plannedSets.map((s) => s.repsInReserve)).toEqual([undefined, undefined, 0, undefined]);
    expect(saved.plannedSets.filter((s) => "repsInReserve" in s)).toHaveLength(1);
    expect(saved.parts[0]).toMatchObject({ times: 2 });
    expect(saved.parts[0]?.movements).toHaveLength(3);
  });

  it("is kept when the reps were changed too", () => {
    const parts = [bench()];
    const run = begin(...parts).do((plan, progress) => runChangeReps(plan, progress, 1));
    say(run.toTheEnd(), "Bench press", 4);
    expect(save(run, parts).plannedSets.map((s) => s.repsInReserve)).toEqual([undefined, 4]);
  });

  it("goes with a set passed after it was given", () => {
    const parts = [bench(), freeForm("Mobilité")];
    const run = begin(...parts).to(3);
    say(run, "Bench press", 4).do(runUndo).do(runSkip).toTheEnd();
    expect(save(run, parts).plannedSets.some((s) => "repsInReserve" in s)).toBe(false);
  });

  it("changes nothing of the summary", () => {
    const run = say(begin(bench()).toTheEnd(), "Bench press", 1);
    expect(runIsChanged(run.plan, run.progress, 0)).toBe(false);
    expect(runRecap(runWords, run.plan, run.progress, movements, newId)[0]?.tiles[0]?.tags).toEqual([]);
  });
});
