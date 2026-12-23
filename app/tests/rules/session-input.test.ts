import { describe, expect, it } from "vitest";
import type { BenchmarkLevel } from "../../src/rules/benchmark-catalogue";
import {
  newLineFields,
  newLineSetFields,
  newPartFields,
  newQuantityFields,
  type PartFields,
} from "../../src/rules/session-fields";
import {
  sessionInputLineCount,
  sessionInputLineUnit,
  sessionInputRoundCounts,
  sessionInputSpread,
  sessionInputSumOfSets,
  sessionInputValidate,
} from "../../src/rules/session-input";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, newId } from "../comparison/made-up";

interface Input {
  performed: string | null;
  notes: string | null;
  parts: PartFields[];
  now: string;
  planned: boolean;
  canPlan: boolean;
  benchmarks: boolean;
}

const LEVELS: readonly BenchmarkLevel[] = ["rx", "scaled", "beginner"];
const levelFromCode = (code: string | null) => LEVELS.find((level) => level === code) ?? null;

compare("session-inputs", ({ performed, notes, parts, now, planned, canPlan, benchmarks }: Input) => {
  const catalogue = benchmarks ? benchmarkCatalogue : null;
  const { value, errors } = sessionInputValidate(
    performed,
    notes,
    parts,
    now,
    planned,
    canPlan,
    catalogue,
    levelFromCode,
    newId,
  );
  // In the C# a part has no id before it is in a session.
  return { value: value && { ...value, parts: value.parts.map((part) => ({ ...part, id: null })) }, errors };
});

// SessionInputTests.cs and PlannedWodInputTests.cs: what is worth reading as a sentence. The rest is in the cases.

const NOW = "2026-12-05T18:30";

const checked = (part: PartFields, performed = NOW) =>
  sessionInputValidate(performed, null, [part], NOW, false, true, null, levelFromCode, newId);

const burpees = (reps: string, lastRound: string | null = null) => newLineFields("burpee", { reps, lastRound });

const run = (metres: string, lastRound: string | null = null) =>
  newLineFields("run", { quantities: [newQuantityFields("m", metres)], lastRound });

const sets = (movementId: string, ...[first = "", ...others]: string[]) =>
  newLineFields(movementId, { reps: first, moreSets: others.map((reps) => newLineSetFields(reps)) });

const pause = newLineFields("rest", { reps: "1:00", isRest: true, lastRound: "99" });

describe("the last round of an AMRAP", () => {
  const amrap = (more: Partial<PartFields>) =>
    newPartFields("amrap", { durationMinutes: "20", rounds: "5", fullRound: false, ...more });

  it("is the sum of its tiles, each in the unit of its line", () => {
    const movements = [run("400", "400"), burpees("10", "10"), pause, burpees("8", " 3 ")];
    const { value } = checked(amrap({ extraReps: "999", movements }));
    expect(value?.parts[0]).toMatchObject({ rounds: 5, extraReps: 413, lastRoundReps: [400, 10, 0, 3] });
  });

  it.each([
    ["401", "10", "lastRoundOverCount", 0],
    ["400", "11", "lastRoundOverCount", 1],
    ["400", "trois", "lastRoundInvalid", 1],
  ])("is refused on the line of the tile that is wrong: %s, %s", (metres, reps, code, line) => {
    const { errors } = checked(amrap({ movements: [run("400", metres), burpees("10", reps)] }));
    expect(errors).toMatchObject([{ part: 0, code, line }]);
  });

  it.each([
    ["5", "17", []],
    ["5", "18", ["lastRoundOverRound"]],
    ["0", "130", []],
    ["0", "0", ["scoreRequired"]],
  ])("as one total is less than a round, unless it is the whole score: %s + %s", (rounds, extraReps, codes) => {
    const movements = [burpees("10"), burpees("8")];
    const { errors } = checked(amrap({ rounds, extraReps, movements, totalRound: true, fullRound: null }));
    expect(errors.map((e) => e.code)).toStrictEqual(codes);
  });

  it("counts one round for one set of each movement", () => {
    const lines = [sets("burpee", "10", "10", "10", "10"), sets("run", "10", "10", "9"), pause, sets("burpee", "", "")];
    expect(sessionInputRoundCounts(lines)).toStrictEqual({ rounds: 3, counts: [10, 9, 0, 0] });
    const alone = [sets("burpee", "10", "10", "10"), sets("run", "5")];
    expect(sessionInputRoundCounts(alone)).toStrictEqual({ rounds: null, counts: [30, 5] });
  });

  it("spreads extra reps over the tiles in order, each up to its count", () => {
    expect(sessionInputSpread(413, [400, 10, 8])).toStrictEqual([400, 10, 3]);
    expect(sessionInputSpread(418, [400, 10, 8])).toStrictEqual([400, 10, 8]);
    expect(sessionInputSpread(419, [400, 10, 8])).toBeNull();
  });
});

describe("what the sets count", () => {
  const held = newLineFields("plank", {
    quantities: [newQuantityFields("min", "1,5")],
    moreSets: [newLineSetFields(null, [newQuantityFields("s", "30")])],
  });

  it("minutes count as seconds", () => {
    expect(sessionInputLineCount(held)).toBe(120);
    expect(sessionInputLineUnit(held)).toBe("second");
    expect(sessionInputLineUnit(burpees("10"))).toBeNull();
  });

  it("each set in its own unit, without the rests nor what is not valid", () => {
    const wrong = newLineFields("row", { reps: "7", quantities: [newQuantityFields("cal", "beaucoup")] });
    const movements = [burpees("10"), run("200"), held, pause, wrong, burpees("abc")];
    expect(sessionInputSumOfSets(newPartFields("emom", { movements }))).toBe(10 + 200 + 120 + 7);
    expect(sessionInputSumOfSets(newPartFields("emom", { movements, times: "2" }))).toBe(2 * 337);
    expect(sessionInputSumOfSets(newPartFields("emom", { movements, times: "11" }))).toBe(337);
  });
});

describe("a WOD of a plan has no score yet", () => {
  const LATER = "2026-12-06T00:00";

  const amrap = (more: Partial<PartFields> = {}) =>
    newPartFields("amrap", { durationMinutes: "14", movements: [burpees("10")], ...more });

  it("is saved without it, and asks for it once its time is past", () => {
    const plan = checked(amrap({ rounds: "0", extraReps: "0" }), LATER).value;
    expect(plan).toMatchObject({ planned: true, parts: [{ rounds: null, extraReps: null, lastRoundReps: null }] });
    expect(checked(amrap()).errors).toMatchObject([{ code: "scoreRequired" }]);
  });

  it("is refused with one", () => {
    expect(checked(amrap({ rounds: "3" }), LATER).errors).toMatchObject([{ part: 0, code: "scoreTooEarly" }]);
    const emom = (totalReps: string) =>
      newPartFields("emom", { intervalSeconds: "60", intervalCount: "10", movements: [burpees("10")], totalReps });
    expect(checked(emom("90"), LATER).errors).toMatchObject([{ code: "resultTooEarly" }]);
    expect(checked(emom("10"), LATER).errors).toStrictEqual([]);
  });
});
