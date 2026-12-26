import { describe, expect, it } from "vitest";
import { newMovementChoices } from "../../src/rules/movement-choices";
import { type AmrapPart, amrapPartIsMaxReps, amrapPartMaxUnit, type MaxUnit } from "../../src/rules/session";
import { partFormCopyOf, partFormToFields } from "../../src/rules/session-form";
import { sessionInputScore, sessionInputValidate } from "../../src/rules/session-input";
import { type NewLine, newAmrapPart, sessionPartListMovements } from "../../src/rules/session-rules";
import { newRunResult, sessionRunFinish } from "../../src/rules/session-run-finish";
import { movement, movementCatalogue, movements, session } from "../comparison/made-up";

// ADR 0071, in the app only: the C# knows no max but the one of reps, whose cases are in `sessions.test.ts`.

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

describe("the unit of a max", () => {
  const plan = amrap([line("cal")]);
  const planned = { ...plan, rounds: null, extraReps: null };

  it("goes with a session done again, without its score", () => {
    const form = partFormCopyOf(amrap([line("cal")], { rounds: 0 }), movements);
    const fields = partFormToFields(form, newMovementChoices(movements.values(), movementCatalogue));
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
      partFormToFields(
        { ...partFormCopyOf(planned, movements), rounds: "0", extraReps: "87" },
        newMovementChoices(movements.values(), movementCatalogue),
      ),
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
});
