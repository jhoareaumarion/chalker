import { describe, expect, it } from "vitest";
import type { SessionPart } from "../../src/rules/session";
import { sessionPartLines } from "../../src/rules/session";
import {
  type LineFields,
  newLineFields,
  newLineSetFields,
  newPartFields,
  type PartFields,
} from "../../src/rules/session-fields";
import { sessionInputValidate } from "../../src/rules/session-input";
import { newId } from "../comparison/made-up";

// OlderFormatsTests.cs and RestPartTests.cs. The rest of them is in the cases "Older formats" of session-inputs.

const NOW = "2026-12-05T18:30";

const words = newPartFields("free_form", { description: "Mobilité" });

const validated = (...parts: PartFields[]) =>
  sessionInputValidate(NOW, null, parts, NOW, false, false, null, () => null, newId);

function saved(...parts: PartFields[]): readonly SessionPart[] {
  const { value, errors } = validated(...parts);
  expect(errors).toStrictEqual([]);
  return value?.parts ?? [];
}

const codes = (...parts: PartFields[]) => validated(...parts).errors.map((e) => [e.part, e.code]);

const sets = (movementId: string, count: number): LineFields =>
  newLineFields(movementId, { reps: "12", moreSets: Array.from({ length: count - 1 }, () => newLineSetFields("12")) });

const pause = (time: string, ...more: string[]): LineFields =>
  newLineFields("rest", { reps: time, isRest: true, moreSets: more.map((t) => newLineSetFields(t)) });

const renfo = (lines: LineFields[], more: Partial<PartFields> = {}) =>
  newPartFields("accessory", { movements: lines, ...more });

const forTime = (times: string | null, lines: LineFields[], more: Partial<PartFields> = {}) =>
  newPartFields("for_time", {
    times,
    outcome: "finished",
    timeMinutes: "8",
    timeSeconds: "20",
    movements: lines,
    ...more,
  });

const said = (part: SessionPart | undefined) =>
  part &&
  sessionPartLines(part)
    .map((line) => line.map((s) => (s.restSeconds === null ? s.reps : `r${s.restSeconds}`)).join(","))
    .join(" ");

describe("an older format that has an equivalent today is saved as it", () => {
  it.each([
    ["3", [3]],
    ["10", [10]],
    ["1", null],
    [null, null],
  ])("a For Time done %s times is in rounds", (times, rounds) => {
    const lines = [newLineFields("row", { reps: "21" }), newLineFields("press", { reps: "15", block: 2 })];
    const [part] = saved(forTime(times, lines));
    expect(part).toMatchObject({ blockRounds: rounds, times: 1, movements: [{ block: 0 }, { block: 0 }] });
  });

  it("so is one of words only", () => {
    expect(saved(forTime("3", [], { description: "400 m" }))[0]?.blockRounds).toStrictEqual([3]);
    expect(saved(forTime(null, [], { description: "400 m", blockRounds: ["3"] }))[0]?.blockRounds).toStrictEqual([3]);
  });

  it("a rest said once is said for each set", () => {
    const [part] = saved(renfo([sets("row", 4), pause("1:30"), sets("press", 2), pause("1:00")]));
    expect(said(part)).toBe("12,12,12,12 r90,r90,r90,r90 12,12 r60,r60,r60,r60");
  });

  it("a rest with its own durations, or in a Renfo in rounds, is left", () => {
    expect(said(saved(renfo([sets("row", 3), pause("1:00", "1:30")]))[0])).toBe("12,12,12 r60,r90");
    expect(said(saved(renfo([sets("row", 1), pause("1:00")]))[0])).toBe("12 r60");
    expect(said(saved(renfo([sets("row", 3), pause("1:00")], { times: "2" }))[0])).toBe("12,12,12 r60");
  });

  it("a Renfo that is only a rest is one between two parts, unless a word would be lost", () => {
    expect(saved(words, renfo([pause("4:00")]), words)[1]).toMatchObject({ type: "rest", restSeconds: 240 });
    const [, named] = saved(words, renfo([pause("4:00")], { description: "Pause café" }));
    expect(named).toMatchObject({ type: "accessory", description: "Pause café" });
    expect(codes(renfo([pause("4:00")]))).toStrictEqual([[0, "descriptionOrMovementsRequired"]]);
  });
});

describe("a rest between two parts is a duration and nothing else", () => {
  const rest = (duration: string | null, more: Partial<PartFields> = {}) =>
    newPartFields("rest", { rest: duration, ...more });

  it.each([
    ["0:05", 5],
    ["2:00", 120],
    [" 2 ", 120],
    ["30:00", 1800],
  ])("%s", (typed, seconds) => {
    expect(saved(words, rest(typed))[1]).toMatchObject({ restSeconds: seconds });
  });

  it.each([null, "", "0:04", "30:01", "1:60", "x"])("is refused at %s", (typed) => {
    expect(codes(words, rest(typed))).toStrictEqual([[1, "partRestInvalid"]]);
  });

  it("has nothing of what another type left in the form", () => {
    const left = { description: "Run", times: "99", warmup: true, rounds: "x", movements: [sets("row", 1)] };
    const [, part] = saved(words, rest("1:00", left));
    expect(part).toMatchObject({ description: null, times: 1, isWarmup: false, movements: [] });
  });

  it("does not make a session alone, and is one of the ten parts", () => {
    const nine = Array.from({ length: 9 }, () => rest("1:00"));
    expect(codes(rest("1:00"), rest("2:00"))).toStrictEqual([[null, "onlyRests"]]);
    expect(codes(...nine, words)).toStrictEqual([]);
    expect(codes(...nine, rest("1:00"), words)).toStrictEqual([[null, "partCountInvalid"]]);
  });
});
