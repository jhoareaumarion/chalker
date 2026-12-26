import { describe, expect, it } from "vitest";
import { newMovementChoices } from "../../src/rules/movement-choices";
import { movementTilesOf } from "../../src/rules/movement-tiles";
import { partTextContents } from "../../src/rules/part-text";
import type { ForTimePart, SessionPart } from "../../src/rules/session";
import { type PartForm, partFormCopyOf, partFormToFields } from "../../src/rules/session-form";
import { sessionInputValidate } from "../../src/rules/session-input";
import { newRunResult, sessionRunFinish } from "../../src/rules/session-run-finish";
import { type StepsLine, type StepsPart, sessionStepsOf } from "../../src/rules/session-steps";
import { type StepsCardText, stepsCardOf } from "../../src/rules/steps-card";
import { newStepsLine, newStepsPart, stepsCountsOf, stepsKeepLine, stepsPartForms } from "../../src/rules/steps-rules";
import { stepsLineSaid } from "../../src/rules/steps-text";
import { movement, movementCatalogue, movements, session } from "../comparison/made-up";
import { runWords } from "./run-words";

// ADR 0071, section 4, in the app only: carries, handstand walk and lunges in metres.

const choices = newMovementChoices(movements.values(), movementCatalogue);

// The steps of these lines take no text of their own: the words of a run do, cast to what they read.
const words = { ...runWords, side: () => null, hold: [30, 45] as const, card: (key: string) => key } as unknown;

let made = 0;
const newId = () => `id-${++made}`;

const chosen = (name: string) =>
  choices.byId.get(movement(name).id) as NonNullable<ReturnType<typeof choices.byId.get>>;

const source = {
  movement: (id: string) => choices.byId.get(id) ?? null,
  figure: () => "",
  max: () => ({ max: "", estimated: false }),
  attempt: () => null,
};

/** A movement as its page keeps it, for a part of this type. */
function kept(part: StepsPart, name: string, more: Partial<StepsLine> = {}): StepsLine {
  const line = newStepsLine(part, chosen(name), "", "");
  return stepsKeepLine(part, { ...line, ...more }).line as StepsLine;
}

const forTime = (line: (part: StepsPart) => StepsLine): StepsPart => {
  const part = newStepsPart("for_time");
  return { ...part, blocks: [{ rounds: "1", lift: null, lines: [line(part)] }] };
};

const amrap = (name: string, more: Partial<StepsLine>): StepsPart => {
  const part = newStepsPart("amrap");
  const score = { ...part.score, total: "87" };
  return { ...part, score, lines: [kept(part, name, more)] };
};

function saved(forms: readonly PartForm[], ahead = false): SessionPart {
  const fields = forms.map((form) => partFormToFields(form, choices));
  const on = ahead ? "2026-12-20T18:30" : "2026-12-18T18:30";
  const { value, errors } = sessionInputValidate(on, null, fields, "2026-12-19T10:00", ahead, true, null, newId);
  expect(errors).toEqual([]);
  return value?.parts[0] as SessionPart;
}

const stepsOf = (part: SessionPart) => sessionStepsOf(session("2026-12-18", [part]), source) ?? [];

const quantities = (part: SessionPart) =>
  "movements" in part
    ? part.movements.map((line) =>
        line.quantities.map((q) => `${q.value.toString()} ${q.unit}${q.pair ? " x2" : ""}`).toSorted(),
      )
    : [];

const lineOf = (part: StepsPart) => (part.blocks[0]?.lines[0] ?? part.lines[0]) as StepsLine;

const CARRY = { n: "50", value: "24", pair: true };

describe("what a movement starts with", () => {
  it.each([
    ["KB Farmer carry", "m", "50"],
    ["Handstand walk", "m", "50"],
    ["Front rack lunge", "reps", "10"],
    ["DB Walking lunge", "reps", "10"],
    ["Front lunge", "reps", "10"],
    ["Run", "m", "400"],
  ])("%s", (name, count, n) => {
    expect(newStepsLine(newStepsPart("for_time"), chosen(name), "", "")).toMatchObject({ count, n });
  });

  it("is what it was in a Renfo and in an EMOM done in turn", () => {
    expect(newStepsLine(newStepsPart("accessory"), chosen("KB Farmer carry"), "", "").count).toBe("reps");
    expect(newStepsLine(newStepsPart("emom"), chosen("KB Farmer carry"), "", "").count).toBe("s");
  });
});

describe("metres with a load", () => {
  const part = forTime((p) => kept(p, "KB Farmer carry", CARRY));
  const done = () => saved(stepsPartForms([{ ...part, score: { ...part.score, time: "8:00" } }], false)) as ForTimePart;

  it("is saved with both, and said with the metres first", () => {
    const read = done();
    expect(quantities(read)).toEqual([["24 kg x2", "50 m"]]);
    expect(partTextContents(runWords, read, movements)).toEqual(["KB Farmer carry – 50 m – 2×24 kg"]);
    expect(movementTilesOf(read, movements, () => null, runWords).map((t) => t.scheme)).toEqual(["50 m · 2×24 kg"]);
    expect(stepsLineSaid(part, lineOf(part), words as StepsCardText)).toBe("50 m · 24 kg ×2");
  });

  it("comes back when the session is corrected", () => {
    const steps = stepsOf(done());
    expect(lineOf(steps[0] as StepsPart)).toMatchObject({ count: "m", cols: null, ...CARRY });
    expect(quantities(saved(stepsPartForms(steps, false)))).toEqual([["24 kg x2", "50 m"]]);
  });

  it("goes with a session done again", () => {
    const form = partFormCopyOf(done(), movements);
    expect(quantities(saved([form], true))).toEqual([["24 kg x2", "50 m"]]);
  });

  it("stays in a plan run to its end", () => {
    const plan = saved(stepsPartForms([part], true), true) as ForTimePart;
    const finished = sessionRunFinish(
      session("2026-12-20", [plan], { isPlanned: true }),
      new Map([[0, newRunResult(null, null)]]),
      { on: "2026-12-20", at: "18:05:00" },
      "2026-12-20T19:10:00.000Z",
      [],
      new Map([[0, { ...plan, timeSeconds: 480, outcome: "finished" as const }]]),
      movements,
      newId,
    );
    expect(quantities(finished?.parts[0] as SessionPart)).toEqual([["24 kg x2", "50 m"]]);
  });

  it("keeps both on sets that differ, typed one by one", () => {
    const read = done();
    const [first] = read.movements;
    const second = {
      ...(first as (typeof read.movements)[number]),
      setPosition: 1,
      quantities: (first?.quantities ?? []).map((q) => (q.unit === "m" ? { ...q, value: q.value.times(2) } : q)),
    };
    const steps = stepsOf({ ...read, movements: [...read.movements, second] });
    expect(lineOf(steps[0] as StepsPart)).toMatchObject({ cols: ["m", "kg"] });
    const again = saved(stepsPartForms(steps, false));
    expect(quantities(again)).toEqual([
      ["24 kg x2", "50 m"],
      ["100 m", "24 kg x2"],
    ]);
    const form = partFormCopyOf(again, movements);
    expect(quantities(saved([form], true))).toEqual(quantities(again));
  });

  it("counts its metres in a round of an AMRAP", () => {
    expect(stepsCountsOf(amrap("KB Farmer carry", CARRY))).toEqual([50]);
  });

  it("is kept without a unit of the seed, as a handstand walk", () => {
    const walk = forTime((p) => kept(p, "Handstand walk", { n: "25" }));
    const read = saved(stepsPartForms([walk], true), true);
    expect(quantities(read)).toEqual([["25 m"]]);
    expect(quantities(saved([partFormCopyOf(read, movements)], true))).toEqual([["25 m"]]);
  });
});

describe("a max of metres with a load", () => {
  const part = amrap("KB Farmer carry", { max: true, value: "24", pair: true });

  it("is saved with its load alone, comes back, and is done again", () => {
    const read = saved(stepsPartForms([part], false));
    expect(read).toMatchObject({ extraReps: 87, movements: [{ maxUnit: "m", reps: null }] });
    expect(quantities(read)).toEqual([["24 kg x2"]]);
    expect(partTextContents(runWords, read, movements)).toEqual(["KB Farmer carry – max distance – 2×24 kg"]);

    const steps = stepsOf(read);
    expect(lineOf(steps[0] as StepsPart)).toMatchObject({ count: "m", max: true, value: "24", pair: true });
    expect(quantities(saved(stepsPartForms(steps, false)))).toEqual([["24 kg x2"]]);
    expect(quantities(saved([partFormCopyOf(read, movements)], true))).toEqual([["24 kg x2"]]);
  });

  it("is said with its load", () => {
    expect(stepsLineSaid(part, lineOf(part), words as StepsCardText)).toBe("Max distance · 24 kg ×2");
    const [card] = stepsCardOf(part, words as StepsCardText);
    expect(card).toMatchObject({ lines: [{ said: "Max distance KB Farmer carry – 24\u00a0kg ×2" }] });
  });
});
