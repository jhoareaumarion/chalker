import { describe, expect, it } from "vitest";
import { newMovementChoices } from "../../src/rules/movement-choices";
import { partTextContents, partTextHeadings, partTextScore } from "../../src/rules/part-text";
import { runScoreTitle, runWodTarget, runWodTiles } from "../../src/rules/run-text";
import { type AmrapPart, amrapPartIsMaxReps, amrapPartMaxUnit, type MaxUnit } from "../../src/rules/session";
import { partFormCopyOf, partFormToFields } from "../../src/rules/session-form";
import { sessionInputScore, sessionInputValidate } from "../../src/rules/session-input";
import { type NewLine, newAmrapPart, newEmomPart, sessionPartListMovements } from "../../src/rules/session-rules";
import { newRunResult, sessionRunFinish } from "../../src/rules/session-run-finish";
import { sessionStepsOf } from "../../src/rules/session-steps";
import { stepsMaxUnit, stepsPartForms } from "../../src/rules/steps-rules";
import { movement, movementCatalogue, movements, session } from "../comparison/made-up";
import { runWords } from "./run-words";

// ADR 0071, in the app only: the C# knows no max but the one of reps, whose cases are in `sessions.test.ts`.

const choices = newMovementChoices(movements.values(), movementCatalogue);

let made = 0;
const newId = () => `id-${++made}`;
const set = (reps: number | null = null) => ({ reps, quantities: [], warmup: false, restSeconds: null });
const line = (maxUnit?: MaxUnit, reps: number | null = null): NewLine => ({
  movementId: movement("Row erg").id,
  sets: [set(reps)],
  maxUnit,
});

const amrap = (lines: readonly NewLine[], more: { text?: string; rounds?: number; buyIn?: number } = {}): AmrapPart =>
  sessionPartListMovements(
    newAmrapPart(more.text ?? null, 720, more.rounds ?? null, 87, null, newId),
    lines,
    more.buyIn ?? 0,
    null,
    null,
    null,
    newId,
  );

describe("amrapPartMaxUnit", () => {
  it.each(["reps", "cal", "m"] as const)("reads a max of %s from its line", (unit) => {
    expect(amrapPartMaxUnit(amrap([line(unit)]))).toBe(unit);
    expect(amrapPartMaxUnit(amrap([line(undefined, 15), line(unit)], { buyIn: 1, rounds: 0 }))).toBe(unit);
    expect(amrapPartMaxUnit(amrap([line(unit)], { text: "Tout donner" }))).toBe(unit);
  });

  it("still reads a line without anything as max reps", () => {
    expect(amrapPartMaxUnit(amrap([line()]))).toBe("reps");
    expect(amrapPartIsMaxReps(amrap([line()]))).toBe(true);
    expect(amrapPartIsMaxReps(amrap([line("cal")]))).toBe(false);
  });

  it("is null with rounds, another movement, or a number of reps", () => {
    expect(amrapPartMaxUnit(amrap([line("cal")], { rounds: 5 }))).toBeNull();
    expect(amrapPartMaxUnit(amrap([line("cal"), line(undefined, 10)]))).toBeNull();
    expect(amrapPartMaxUnit(amrap([line(undefined, 10)]))).toBeNull();
    expect(amrapPartMaxUnit(amrap([line()], { text: "Tout donner" }))).toBeNull();
  });
});

describe("the words of a max", () => {
  it.each([
    ["reps", "87 reps", "max reps", "Max reps", "Max de reps dans le temps", "AMRAP A · 12 min"],
    ["cal", "87 cal", "max cal", "Max cal", "Max de calories dans le temps", "AMRAP A · 12 min · Max cal"],
    ["m", "87 m", "max distance", "Max distance", "Max de mètres dans le temps", "AMRAP A · 12 min · Max distance"],
  ] as const)("in %s", (unit, score, asked, scheme, target, title) => {
    const part = amrap([line(undefined, 15), line(unit)], { buyIn: 1, rounds: 0 });
    expect(partTextScore(runWords, part, movements)).toBe(score);
    expect(partTextContents(runWords, part, movements)).toEqual(["Buy-in 15 Row erg", `Row erg – ${asked}`]);
    expect([...partTextHeadings(runWords, part).values()]).toEqual(["Buy-in", "Ensuite"]);
    expect(runWodTiles(runWords, part, movements).map((tile) => tile.scheme)).toContain(scheme);
    expect([runWodTarget(runWords, part), runScoreTitle(runWords, part, "A")]).toEqual([target, title]);
  });

  it("groups the thousands of a distance", () => {
    expect(partTextScore(runWords, { ...amrap([line("m")], { rounds: 0 }), extraReps: 2450 }, movements)).toBe(
      "2\u202f450 m",
    );
  });
});

describe("the unit of a max", () => {
  const plan = amrap([line("cal")]);
  const planned = { ...plan, rounds: null, extraReps: null };

  it("goes with a session done again, without its score", () => {
    const form = partFormCopyOf(amrap([line("cal")], { rounds: 0 }), movements);
    const fields = partFormToFields(form, choices);
    const { value } = sessionInputValidate(
      "2026-12-20T18:30",
      null,
      [fields],
      "2026-12-19T10:00",
      true,
      true,
      null,
      newId,
    );
    const [part] = value?.parts ?? [];
    expect(part).toMatchObject({ type: "amrap", rounds: null, extraReps: null, movements: [{ maxUnit: "cal" }] });
  });

  it("stays with the plan that is done, with its score", () => {
    const { scored } = sessionInputScore(
      planned,
      partFormToFields({ ...partFormCopyOf(planned, movements), rounds: "0", extraReps: "87" }, choices),
      newId,
    );
    expect(scored).toMatchObject({ rounds: 0, extraReps: 87 });
    const done = sessionRunFinish(
      session("2026-12-20", [planned], { isPlanned: true }),
      new Map([[0, newRunResult(null, null)]]),
      { on: "2026-12-20", at: "18:05:00" },
      "2026-12-20T19:10:00.000Z",
      [],
      new Map([[0, scored as AmrapPart]]),
      movements,
      newId,
    );
    const [part] = done?.parts ?? [];
    expect(part).toMatchObject({ extraReps: 87, movements: [{ maxUnit: "cal", reps: null }] });
    expect(amrapPartMaxUnit(part as AmrapPart)).toBe("cal");
  });

  it("comes back when the session is corrected, and is saved again", () => {
    const steps = sessionStepsOf(
      session("2026-12-20", [amrap([line(undefined, 15), line("m")], { buyIn: 1, rounds: 0 })]),
      {
        movement: (id) => choices.byId.get(id) ?? null,
        figure: () => "",
        max: () => ({ max: "", estimated: false }),
        attempt: () => null,
      },
    );
    const [part] = steps ?? [];
    expect(part && stepsMaxUnit(part)).toBe("m");
    expect(part?.score).toMatchObject({ unit: "reps", total: "87" });
    const [form] = stepsPartForms(steps ?? [], false);
    expect(form).toMatchObject({ maxes: [{ line: 1, unit: "m" }], rounds: "0", extraReps: "87" });
  });
});

describe("an EMOM with movements in max", () => {
  const emom = (intervals: readonly number[]) =>
    sessionPartListMovements(
      newEmomPart(null, 60, 10, 399, newId),
      [{ ...line("reps"), movementId: movement("Burpee").id }, line("cal")],
      0,
      intervals,
      null,
      null,
      newId,
    );
  const source = {
    movement: (id: string) => choices.byId.get(id) ?? null,
    figure: () => "",
    max: () => ({ max: "", estimated: false }),
    attempt: () => null,
  };

  it("says what is in max, and its one total", () => {
    expect(partTextContents(runWords, emom([60, 60]), movements)).toEqual(["Burpee – max reps", "Row erg – max cal"]);
    expect(partTextContents(runWords, emom([30, 30]), movements)).toEqual([
      "Burpee – 0:30 – max reps",
      "Row erg – 0:30 – max cal",
    ]);
    expect(partTextScore(runWords, emom([60, 60]), movements)).toBe("399 reps");
  });

  it("comes back when the session is corrected", () => {
    const [part] = sessionStepsOf(session("2026-12-20", [emom([60, 60])]), source) ?? [];
    expect(part?.lines.map(({ count, max }) => [count, max])).toEqual([
      ["s", true],
      ["s", true],
    ]);
    expect(part && stepsMaxUnit(part)).toBeNull();
    expect(stepsPartForms(part ? [part] : [], false)).toMatchObject([
      {
        maxes: [
          { line: 0, unit: "reps" },
          { line: 1, unit: "cal" },
        ],
        totalReps: "399",
      },
    ]);
  });
});
