import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { newMovementChoices } from "../../src/rules/movement-choices";
import {
  newLineSetForm,
  newQuantityForm,
  partFormToFields,
  partFormViewDefaultFor,
} from "../../src/rules/session-form";
import { sessionInputValidate } from "../../src/rules/session-input";
import type { StepsLine, StepsPart, StepsRow, StepsScore, StepsSetLine } from "../../src/rules/session-steps";
import { stepsFormModelIsEstimated, stepsFormModelMaxOf } from "../../src/rules/steps-form-model";
import {
  newStepsBlock,
  newStepsFreeRenfo,
  newStepsLine,
  newStepsPart,
  newStepsRest,
  newStepsSetLine,
  newStepsSets,
  stepsChangeWay,
  stepsCheckRows,
  stepsCheckScore,
  stepsColsOf,
  stepsCountsOf,
  stepsEmomSeconds,
  stepsExtraOf,
  stepsFollowRests,
  stepsForceSets,
  stepsHasBlankRow,
  stepsInTurn,
  stepsIsAhead,
  stepsIsMax,
  stepsIsScored,
  stepsIsStarted,
  stepsKeepLine,
  stepsKeepSets,
  stepsLineCount,
  stepsLineFromSets,
  stepsLoadFrom,
  stepsMadeRounds,
  stepsOnlyRests,
  stepsPartForm,
  stepsProblemOf,
  stepsRoundsGiven,
  stepsSecondsOf,
  stepsSetsFromLine,
  stepsSoleRounds,
  stepsStartLoad,
  stepsTimeTyped,
  stepsTurnOf,
  stepsUnfilled,
  stepsUnitOf,
  stepsWithLift,
  stepsWithoutEmptyBlocks,
  stepsWithPercent,
  stepsWithWay,
} from "../../src/rules/steps-rules";
import { movement, movementCatalogue, movements, newId, record } from "../comparison/made-up";

// The rules of steps.js and steps-sets.js, which the C# does not have: what they make of a saved session is compared with
// it in steps-forms.

const choices = newMovementChoices(movements.values(), movementCatalogue);

function choice(name: string) {
  const found = choices.byId.get(movement(name).id);
  if (!found) throw new Error(name);
  return found;
}

const line = (name: string, more: Partial<StepsLine> = {}): StepsLine => ({
  ...newStepsLine(newStepsPart("amrap"), choice(name), name, ""),
  ...more,
});

const row = (v: string[], more: Partial<StepsRow> = {}): StepsRow => ({
  v,
  pair: false,
  was: [],
  warm: false,
  ...more,
});

const inSets = (name: string, cols: string[], ...rows: string[][]) =>
  line(name, { cols, rows: rows.map((v) => row(v)) });

const pause = (...rests: string[]) => ({ ...newStepsRest(choice("Rest"), "", ""), rests });

const amrap = (lines: StepsLine[], score: Partial<StepsScore> = {}, more: Partial<StepsPart> = {}): StepsPart => {
  const part = newStepsPart("amrap");
  return { ...part, lines, score: { ...part.score, ...score }, ...more };
};

const emom = (lines: StepsLine[], more: Partial<StepsPart> = {}): StepsPart => ({
  ...newStepsPart("emom"),
  lines,
  ...more,
});

const held = (seconds: string, name = "Burpee") => line(name, { count: "s", seconds });

const forTime = (score: Partial<StepsScore>, more: Partial<StepsPart> = {}): StepsPart => {
  const part = newStepsPart("for_time");
  return { ...part, score: { ...part.score, ...score }, ...more };
};

const renfo = (lines: StepsLine[], more: Partial<StepsPart> = {}): StepsPart => ({
  ...newStepsPart("accessory"),
  blocks: [{ ...newStepsBlock(), lines }],
  ...more,
});

const setLine = (sets: string, more: Partial<StepsSetLine> = {}): StepsSetLine => ({
  sets,
  reps: "5",
  pct: "",
  load: "60",
  failed: false,
  reserve: null,
  warm: false,
  ...more,
});

const force = (...blocks: StepsSetLine[][]): StepsPart => ({
  ...newStepsPart("strength"),
  blocks: blocks.map((lines) => ({
    ...newStepsBlock(),
    lift: { id: movement("Clean").id, name: "Clean", figure: "", max: "", estimated: false },
    lines,
  })),
});

const names = (lines: readonly StepsLine[]) => lines.map((l) => l.name);

describe("what a part starts with", () => {
  it("gives a Force part 15 minutes, any other 12", () => {
    expect(newStepsPart("strength").duration).toBe("15");
    expect(newStepsPart("amrap")).toMatchObject({ duration: "12", cap: "15", rest: "120", times: "1", withCap: true });
    expect([newStepsPart("accessory").bySets, newStepsFreeRenfo().bySets]).toStrictEqual([false, true]);
  });

  it.each([
    ["Row erg", "amrap", { count: "cal", machine: true, n: "10", seconds: "60" }],
    ["Row erg", "emom", { count: "s", machine: false }],
    ["Row erg", "accessory", { count: "s", machine: false, seconds: "45" }],
    ["Run", "for_time", { count: "m", n: "400", machine: false }],
    ["Burpee", "accessory", { count: "reps", n: "10", takesReps: true }],
    ["Burpee", "emom", { count: "s", countedIn: "reps" }],
  ] as const)("counts %s in %s", (name, type, expected) => {
    expect(newStepsLine(newStepsPart(type), choice(name), "row", "9")).toMatchObject({ ...expected, value: "9" });
  });

  it("starts a load at the athlete's own, and a wall ball by the sex", () => {
    const load = (of: Parameters<typeof stepsStartLoad>[0], sex: "men" | "women" | null = null) =>
      stepsStartLoad(of, partFormViewDefaultFor, sex);
    expect(load("box")).toBe(partFormViewDefaultFor("box").toString());
    expect([load(""), load("barbell")]).toStrictEqual(["", ""]);
    expect([load("ball"), load("ball", "men"), load("ball", "women")]).toStrictEqual(["9", "9", "6"]);
  });

  it("gives a movement of a Renfo in sets as many as the one beside it", () => {
    const first = newStepsSets(newStepsFreeRenfo(), choice("DB Row"), "", "22,5");
    expect(first).toMatchObject({ count: "reps", cols: ["reps", "kg"] });
    expect(first.rows).toStrictEqual([row(["10", "22,5"]), row(["10", "22,5"]), row(["10", "22,5"])]);
    const beside = renfo([pause("60"), { ...first, rows: [row(["10", "20"])] }], { bySets: true });
    expect(newStepsSets(beside, choice("Plank"), "", "")).toMatchObject({ count: "s", rows: [{ v: ["45", ""] }] });
  });
});

describe("the score of an AMRAP", () => {
  it("has a round for each set of each movement", () => {
    const sets = [
      inSets("Burpee", ["reps"], ["10"], ["10"], ["8"]),
      line("Air squat", { series: "2", n: "15" }),
      pause("60", "60"),
    ];
    const part = amrap(sets, { rounds: "9" });
    expect([stepsMadeRounds(part), stepsRoundsGiven(part), stepsCountsOf(part)]).toStrictEqual([2, "2", [8, 15, 0]]);
    const alone = amrap([...sets, line("Push-up")], { rounds: "9" });
    expect([stepsMadeRounds(alone), stepsRoundsGiven(alone)]).toStrictEqual([null, "9"]);
    expect(stepsCountsOf(alone)).toStrictEqual([28, 30, 0, 10]);
  });

  it("counts minutes as seconds, exactly, and a set without its amount by its reps", () => {
    const part = amrap([inSets("Plank", ["min"], ["1,15"]), inSets("Row erg", ["reps", "cal"], ["7", ""])]);
    expect(stepsCountsOf(part)).toStrictEqual([69, 7]);
  });

  it("has no round of a set that counts nothing", () => {
    const part = amrap([inSets("Burpee", ["reps"], ["10"], [""]), inSets("Push-up", ["reps"], ["5"], ["5"])]);
    expect([stepsMadeRounds(part), stepsCountsOf(part)]).toStrictEqual([null, [10, 10]]);
  });

  it("is a number of reps for one movement in max reps, or as chosen", () => {
    const max = amrap([line("Burpee", { max: true })]);
    expect([stepsIsMax(max), stepsUnitOf(max)]).toStrictEqual([true, "reps"]);
    expect(stepsUnitOf(amrap([line("Burpee")], { unit: "reps" }))).toBe("reps");
    expect(stepsUnitOf(amrap([line("Burpee", { series: "2" })], { unit: "reps" }))).toBe("rounds");
    expect(stepsUnitOf(emom([]))).toBe("reps");
  });

  it("adds the last round, by movement or as one total", () => {
    const lines = [line("Burpee", { done: "7" }), line("Push-up", { done: "11" }), line("Air squat", { done: " 3 " })];
    expect(stepsExtraOf(amrap(lines))).toBe(10);
    expect(stepsExtraOf(amrap(lines, { last: "total", extra: "12" }))).toBe(12);
    expect(stepsExtraOf(amrap(lines, { last: "total", extra: "x" }))).toBe(0);
    expect(stepsExtraOf(amrap(lines, { last: "total" }))).toBe(0);
  });

  const two = [line("Burpee"), line("Push-up")];
  it.each<[string, StepsPart, string | null, number | null]>([
    ["rounds", amrap(two, { rounds: "999" }), null, null],
    ["too many rounds", amrap(two, { rounds: "1000" }), "roundsInvalid", null],
    ["nothing", amrap(two), "scoreRequired", null],
    ["only a last round", amrap([line("Burpee", { done: "10" })]), null, null],
    ["a tile over", amrap([line("Burpee"), line("Push-up", { done: "11" })]), "lastRoundOverCount", 1],
    ["a tile of a rest", amrap([line("Burpee"), { ...pause("60"), done: "x" }], { rounds: "1" }), null, null],
    ["a total of a round", amrap(two, { rounds: "1", last: "total", extra: "20" }), "lastRoundOverRound", null],
    ["a total under a round", amrap(two, { last: "total", extra: "19" }), null, null],
    ["a wrong total", amrap(two, { rounds: "1", last: "total", extra: "x" }), "extraRepsInvalid", null],
    [
      "a total, nothing counted",
      amrap([line("Burpee", { max: true }), pause("60")], { last: "total", extra: "5" }),
      null,
      null,
    ],
    ["reps", amrap(two, { unit: "reps", total: "99999" }), null, null],
    ["no reps", amrap(two, { unit: "reps" }), "scoreRequired", null],
    ["0 reps", amrap(two, { unit: "reps", total: "0" }), "extraRepsInvalid", null],
  ])("is checked: %s", (_, part, code, line) => {
    expect(stepsCheckScore(part)).toStrictEqual(code && { code, line });
  });
});

describe("the score of the other types", () => {
  it.each<[StepsPart, string | null]>([
    [emom([], { score: { ...newStepsPart("emom").score, total: "1" } }), null],
    [emom([]), "resultRequired"],
    [emom([], { score: { ...newStepsPart("emom").score, total: "100000" } }), "totalRepsInvalid"],
    [forTime({}), "timeRequired"],
    [forTime({ time: "15:00" }), null],
    [forTime({ time: "15:01" }), "timeOverCap"],
    [forTime({ time: "15:01" }, { withCap: false }), null],
    [forTime({ time: "599:59" }, { withCap: false }), null],
    [forTime({ time: "600:00" }, { withCap: false }), "timeOutOfRange"],
    [forTime({ outcome: "capped" }), "repsMissingRequired"],
    [forTime({ outcome: "capped", missing: "0" }), "repsMissingInvalid"],
    [forTime({ outcome: "capped", missing: "1" }), null],
    [forTime({ outcome: "capped", missing: "1" }, { withCap: false }), "timeRequired"],
    [forTime({ outcome: "capped", done: "0" }), null],
    [forTime({ outcome: "capped", done: "" }), "repsAtCapInvalid"],
    [newStepsPart("strength"), null],
  ])("is checked", (part, code) => {
    expect(stepsCheckScore(part)?.code ?? null).toBe(code);
  });

  it("reads a time by its digits", () => {
    expect(["", "7", "0:07", "13:42", "1:75", "123:45"].map(stepsSecondsOf)).toStrictEqual([0, 7, 7, 822, 135, 7425]);
    const typed = ["", "0", "1", "13", "0:134", "1:342", "123456", "a"].map(stepsTimeTyped);
    expect(typed).toStrictEqual(["", "", "0:01", "0:13", "1:34", "13:42", "123:45", ""]);
  });

  it("is asked of three types only", () => {
    const types = ["amrap", "emom", "for_time", "accessory", "strength", "free_form", "rest"] as const;
    expect(types.filter((type) => stepsIsScored(newStepsPart(type)))).toStrictEqual(["amrap", "emom", "for_time"]);
  });
});

describe("the turn of an EMOM", () => {
  it.each<[string, StepsLine[], string[]]>([
    ["filled", [held("30"), held("30"), held("120")], []],
    ["not filled", [held("60"), held("30", "Push-up"), held("20", "Plank")], ["Push-up", "Plank"]],
    ["a minute after one left open", [held("30", "Plank"), held("60")], ["Plank"]],
    ["over the minute", [held("40", "Plank"), held("30", "Push-up"), held("50")], ["Plank", "Push-up"]],
    ["the end of the minute, then more", [held("90", "Plank"), held("30"), held("45", "Push-up")], ["Push-up"]],
  ])("%s", (_, lines, unfilled) => {
    expect(names(stepsUnfilled(emom(lines)))).toStrictEqual(unfilled);
  });

  it("counts a rest, a minute without a time, and the seconds of a movement whose sets are typed", () => {
    expect(stepsTurnOf([pause("40"), pause(""), line("Burpee", { slot: "20" })])).toBe(120);
  });

  it("is not longer than the EMOM", () => {
    expect(stepsEmomSeconds(emom([], { duration: "10" }))).toBe(600);
    expect(stepsEmomSeconds(emom([], { every: "90", count: "4" }))).toBe(360);
    expect(stepsProblemOf(emom([held("120")], { duration: "2" }))).toBeNull();
    expect(stepsProblemOf(emom([held("180")], { duration: "2" }))).toStrictEqual({
      code: "turnOverTotal",
      seconds: 180,
      total: 120,
    });
    const open = held("50");
    const problem = { code: "minuteNotFilled", lines: [open], seconds: 50 };
    expect(stepsProblemOf(emom([open]))).toStrictEqual(problem);
    expect(stepsProblemOf(emom([open], { turn: false }))).toBeNull();
    expect([stepsInTurn(emom([])), stepsInTurn(amrap([]))]).toStrictEqual([true, false]);
  });
});

describe("what is wrong with a part", () => {
  it.each<[string, StepsPart, unknown]>([
    ["a rest", newStepsPart("rest"), null],
    ["blank words", { ...newStepsPart("free_form"), text: " " }, { code: "textRequired" }],
    ["words", { ...newStepsPart("free_form"), text: "Footing" }, null],
    ["a lift without a set", force([]), { code: "setsRequired" }],
    ["twenty sets", force([setLine("15")], [setLine("5")]), null],
    ["twenty-one sets", force([setLine("15")], [setLine("6")]), { code: "setCountInvalid", block: 1 }],
    ["no movement", amrap([]), { code: "movementRequired" }],
    ["only a rest", renfo([pause("60")]), { code: "movementRequired" }],
    ["words beside no movement", renfo([], { words: "Course" }), null],
    ["blank words beside none", renfo([], { words: " " }), { code: "movementRequired" }],
    ["max reps alone", amrap([line("Burpee", { max: true })]), null],
    ["99 rounds", { ...renfo([]), blocks: [{ rounds: "99", lift: null, lines: [line("Burpee")] }] }, null],
    [
      "wrong rounds",
      {
        ...renfo([]),
        blocks: ["100", "2", "x"].map((rounds, b) => ({ rounds, lift: null, lines: b === 0 ? [] : [line("Burpee")] })),
      },
      { code: "blockRoundsInvalid", block: 2 },
    ],
  ])("%s", (_, part, problem) => {
    expect(stepsProblemOf(part)).toStrictEqual(problem);
  });

  it("max reps beside another movement", () => {
    const max = line("Burpee", { max: true });
    expect(stepsProblemOf(amrap([line("Push-up"), max]))).toStrictEqual({ code: "maxNotAlone", line: max });
  });

  it("a part is started once it has something", () => {
    const rest = newStepsPart("rest");
    expect([rest, { ...rest, given: true }].map(stepsIsStarted)).toStrictEqual([false, true]);
    const words = newStepsPart("free_form");
    expect([words, { ...words, text: "x" }].map(stepsIsStarted)).toStrictEqual([false, true]);
    const parts = [amrap([]), amrap([line("Burpee")]), amrap([], {}, { buyIn: [line("Run")] }), force([setLine("1")])];
    expect(parts.map(stepsIsStarted)).toStrictEqual([false, true, true, true]);
    expect([stepsOnlyRests([rest, rest]), stepsOnlyRests([rest, words])]).toStrictEqual([true, false]);
  });

  it("counts its lines, the buy-in only when it is asked for", () => {
    const buyIn = [line("Run")];
    expect(stepsLineCount(amrap([line("Burpee")], {}, { buyIn }))).toBe(1);
    expect(stepsLineCount(amrap([line("Burpee")], {}, { buyIn, withBuyIn: true }))).toBe(2);
    expect(stepsLineCount(renfo([line("Burpee"), pause("60")]))).toBe(2);
    const part = force([setLine("3"), setLine("2")], [setLine("1")]);
    expect([stepsLineCount(part), stepsForceSets(part)]).toStrictEqual([3, 6]);
  });
});

describe("the blocks of a part", () => {
  const blocks = (...given: [string, number][]) =>
    given.map(([rounds, lines]) => ({
      rounds,
      lift: null,
      lines: Array.from({ length: lines }, () => line("Burpee")),
    }));
  const of = (...given: [string, number][]): StepsPart => ({ ...newStepsPart("accessory"), blocks: blocks(...given) });

  it("say the rounds of a Renfo of one block", () => {
    const rounds = [
      of(["3", 1]),
      of(["10", 1]),
      of(["11", 1]),
      of(["3", 1], ["2", 1]),
      of(["9", 0], ["4", 1]),
      of(["5", 0]),
    ];
    expect(rounds.map(stepsSoleRounds)).toStrictEqual([3, 10, 1, 1, 4, 5]);
  });

  it("are dropped when they are empty, unless there is no other", () => {
    expect(stepsWithoutEmptyBlocks(of(["3", 1], ["2", 0])).blocks.map((b) => b.rounds)).toStrictEqual(["3"]);
    expect(stepsWithoutEmptyBlocks(of(["3", 0])).blocks).toHaveLength(1);
  });
});

describe("the sets of a movement", () => {
  it("ask for what the movement takes", () => {
    const cols = [stepsColsOf("reps", ""), stepsColsOf("reps", "box"), stepsColsOf("reps", "ball")];
    expect(cols).toStrictEqual([["reps"], ["reps", "cm"], ["reps", "kg"]]);
    expect([stepsColsOf("s", ""), stepsColsOf("s", "box")]).toStrictEqual([["s", "kg"], ["s"]]);
  });

  it("take the rest once each, when it is the same", () => {
    const sets = inSets("Burpee", ["reps"], ["5"], ["5"], ["5"]);
    const rests = (part: StepsPart) =>
      stepsFollowRests(part).blocks[0]?.lines.flatMap((l) => ("rests" in l && l.rests ? [l.rests.join()] : []));
    expect(rests(renfo([sets, pause("60"), pause("60", "90")], { bySets: true }))).toStrictEqual(["60,60,60", "60,90"]);
    expect(rests(renfo([sets, pause("60")]))).toStrictEqual(["60"]);
    expect(rests(renfo([line("Burpee"), pause("60", "60")], { bySets: true }))).toStrictEqual(["60,60"]);
  });

  it("are done in reps or in time, and keep a load said the same way", () => {
    const row = inSets("DB Row", ["reps", "kg"], ["12", "20"]);
    const inTime = stepsChangeWay(row, "s");
    expect(inTime).toMatchObject({ count: "s", cols: ["s", "kg"], rows: [{ v: ["45", "20"] }] });
    expect(stepsChangeWay(inTime, "reps")).toMatchObject({ cols: ["reps", "kg"], rows: [{ v: ["10", "20"] }] });
    const box = inSets("Box jump", ["reps", "cm"], ["5", "60"]);
    expect(stepsChangeWay(box, "s")).toMatchObject({ cols: ["s"], rows: [{ v: ["45"] }] });
  });

  it("are one line in a round, and the other way round", () => {
    const sets = line("DB Row", { cols: ["reps", "kg"], rows: [row(["12", "20"], { pair: true }), row(["8", "25"])] });
    const once = stepsLineFromSets(sets);
    expect(once).toMatchObject({ rows: null, cols: null, count: "reps", n: "12", value: "20", pair: true, kg: "" });
    const again = stepsSetsFromLine(once, 2);
    expect(again.rows).toStrictEqual([row(["12", "20"], { pair: true }), row(["12", "20"], { pair: true })]);

    const hold = line("DB Row", { cols: ["s", "kg"], rows: [row(["", "24"], { pair: true })] });
    const heldOnce = stepsLineFromSets(hold);
    expect(heldOnce).toMatchObject({
      count: "s",
      seconds: "45",
      value: "",
      pair: false,
      kg: "24",
      kgPair: true,
      n: "10",
    });
    expect(stepsSetsFromLine(heldOnce, 1)).toMatchObject({
      cols: ["s", "kg"],
      rows: [{ v: ["45", "24"], pair: true }],
    });
    const box = inSets("Box jump", ["reps", "cm"], ["5", "60"]);
    expect(stepsLineFromSets(box)).toMatchObject({ n: "5", value: "60" });
  });

  it.each<[string, string[], string[], string[], boolean, number | null]>([
    ["right", ["reps", "kg"], ["10", "500"], [], false, null],
    ["reps over", ["reps", "kg"], ["1000", "20"], [], false, 0],
    ["a load over", ["reps", "kg"], ["10", "500,5"], [], false, 1],
    ["a load of 0", ["reps", "kg"], ["10", "0"], [], false, 1],
    ["a load too precise", ["reps", "kg"], ["10", "20,255"], [], false, 1],
    ["a height over", ["reps", "cm"], ["10", "201"], [], false, 1],
    ["a height at the most", ["reps", "cm"], ["10", "200"], [], false, null],
    ["metres at the most", ["m"], ["99999"], [], false, null],
    ["too many digits", ["m"], ["100000"], [], false, 0],
    ["no reps", ["reps", "kg"], ["", "20"], [], false, 0],
    ["no reps, as saved", ["reps", "kg"], ["", "20"], ["", "20"], false, null],
    ["nothing", ["reps", "kg"], ["", ""], ["", ""], false, 0],
    ["nothing, as when it was opened", ["reps", "kg"], ["", ""], ["", ""], true, null],
  ])("are checked: %s", (_, cols, v, was, open, col) => {
    const sets = line("DB Row", { cols, rows: [row(cols.map(() => "10")), row(v, { was })] });
    expect(stepsCheckRows(sets, open)).toStrictEqual(col === null ? null : { row: 1, col });
  });

  it("may stay blank when one was", () => {
    expect(stepsHasBlankRow(inSets("Burpee", ["reps"], ["5"], [""]))).toBe(true);
    expect(stepsHasBlankRow(inSets("DB Row", ["reps", "kg"], ["5", ""]))).toBe(false);
  });
});

describe("the figures of a movement", () => {
  const [wod, strong] = [newStepsPart("amrap"), newStepsPart("accessory")];

  it.each<[string, StepsPart, StepsLine, string | null, Partial<StepsLine>]>([
    ["reps", wod, line("Burpee", { n: " 010 " }), null, { n: "10", series: "1" }],
    ["reps over", wod, line("Burpee", { n: "1000" }), "n", {}],
    ["metres", wod, line("Run", { n: "9999" }), null, {}],
    ["metres over", wod, line("Run", { n: "10000" }), "n", {}],
    ["max reps ask for no number", wod, line("Burpee", { n: "x", max: true }), null, { n: "x" }],
    ["a time asks for no number", wod, line("Plank", { n: "x" }), null, { n: "x" }],
    ["twenty sets", wod, line("Burpee", { series: "20" }), null, {}],
    ["twenty-one sets", wod, line("Burpee", { series: "21" }), "series", {}],
    ["a load", wod, line("Thruster", { value: " 42.5 " }), null, { value: "42,5", pair: false }],
    ["a load over", wod, line("Thruster", { value: "500,01" }), "load", {}],
    ["a load of 0", wod, line("Thruster", { value: "0" }), "load", {}],
    [
      "a load of a movement without one",
      wod,
      line("Burpee", { value: "x", pair: true }),
      null,
      { value: "", pair: false },
    ],
    ["a pair", wod, line("DB Row", { value: "20", pair: true }), null, { pair: true }],
    ["a pair of bars", wod, line("Thruster", { value: "20", pair: true }), null, { pair: false }],
    [
      "held",
      strong,
      line("DB Row", { count: "s", value: "9", pair: true, kg: "20", kgPair: true }),
      null,
      { value: "", pair: false, kg: "20", kgPair: true },
    ],
    ["held without a load", strong, line("DB Row", { count: "s", kgPair: true }), null, { kg: "", kgPair: false }],
    ["held, a wrong load", strong, line("Plank", { kg: "x" }), "load", {}],
    ["a time in a WOD", wod, line("DB Row", { count: "s", value: "20", kg: "9" }), null, { value: "20", kg: "" }],
    ["held on a box", strong, line("Box jump", { count: "s", kg: "20" }), null, { kg: "" }],
  ])("%s", (_, part, given, wrong, expected) => {
    const kept = stepsKeepLine(part, given);
    expect(kept.wrong).toBe(wrong);
    if (wrong === null) expect(kept.line).toMatchObject(expected);
  });

  it.each<[string, Partial<StepsSetLine>, string | null]>([
    ["right", {}, null],
    ["as many sets as are left", { sets: "15" }, null],
    ["one more", { sets: "16" }, "sets"],
    ["no set", { sets: "0" }, "sets"],
    ["100 reps", { reps: "100" }, null],
    ["101 reps", { reps: "101" }, "reps"],
    ["150 %", { pct: "150" }, null],
    ["151 %", { pct: "151" }, "pct"],
    ["0 %", { pct: "0" }, "pct"],
    ["no load", { load: " " }, "loadRequired"],
    ["a load of 0", { load: "0" }, null],
    ["500 kg", { load: "500" }, null],
    ["over 500 kg", { load: "500,01" }, "load"],
    ["a load too precise", { load: "60,125" }, "load"],
  ])("of a lift: %s", (_, more, wrong) => {
    const replaced = setLine("4");
    const kept = stepsKeepSets(force([setLine("5"), replaced]), setLine("1", more), replaced);
    expect(kept.wrong).toBe(wrong);
  });

  it("of a lift are written as they are read", () => {
    const given = setLine(" 03 ", { reps: "05", pct: " 080", load: " 62.5 ", warm: true });
    const { line: kept } = stepsKeepSets(force([]), given, null);
    expect(kept).toStrictEqual(setLine("3", { pct: "80", load: "62,5", warm: true }));
  });

  it("give a load to the nearest 2.5 kg, a half up", () => {
    const loads = [
      [100, 75],
      ["102.5", 80],
      [125, 65],
      [125, 63],
      [100, 1],
    ] as const;
    const given = loads.map(([max, percent]) => stepsLoadFrom(Decimal.of(max), percent).toString());
    // 81.25 and 78.75 kg are halves.
    expect(given.map(Number)).toStrictEqual([75, 82.5, 82.5, 80, 0]);
  });
});

describe("a lift of a Force part", () => {
  const lift = { id: "squat", name: "Back squat", figure: "", max: "102.5", estimated: false };

  it("starts with 5 × 5 in kg, 75 % beside it, its load following the %", () => {
    const start = newStepsSetLine(lift);
    const typing = { by: "kg", max: "", at: null, found: false, loads: Array(5).fill("") } as const;
    expect(start).toStrictEqual(setLine("5", { pct: "75", load: "77,5", typing }));
    expect(stepsWithPercent(start, lift, "80")).toMatchObject({ pct: "80", load: "82,5" });
    expect(stepsWithPercent(start, lift, "151")).toMatchObject({ pct: "151", load: "77,5" });
    expect(stepsWithPercent(start, lift, "")).toMatchObject({ pct: "", load: "77,5" });
    expect(newStepsSetLine({ ...lift, max: "" })).toMatchObject({ pct: "75", load: "" });
  });

  it("is entered once: chosen again, its sets are shown", () => {
    const part = force([setLine("5")], []);
    expect(stepsWithLift(part, 1, lift).part.blocks[1]?.lift).toBe(lift);
    const clean = part.blocks[0]?.lift;
    if (!clean) throw new Error("No lift");
    const { blocks } = stepsWithLift(part, 1, lift).part;
    expect(stepsWithLift({ ...part, blocks }, 1, clean)).toStrictEqual({ part: { ...part, blocks }, block: 0 });
    expect(stepsWithLift(part, 0, clean).block).toBe(1);
  });

  it("has a 1RM to 0.5 kg, an estimate unless it was recorded on the lift itself", () => {
    const given = (reps: number, loadKg: string, converted = false) => {
      const of = record("Back squat", reps, loadKg, "2026-12-01");
      const source = reps === 1 ? ("recorded" as const) : ("fromFiveRepMax" as const);
      const view = { max: { loadKg: Decimal.of(loadKg), source, record: of, converted }, convertedFrom: "" };
      return [stepsFormModelMaxOf(view), stepsFormModelIsEstimated(view)];
    };
    expect(given(1, "120")).toStrictEqual(["120", false]);
    expect(given(5, "116.25")).toStrictEqual(["116.5", true]);
    expect(given(1, "97.24", true)).toStrictEqual(["97", true]);
    expect([stepsFormModelMaxOf(undefined), stepsFormModelIsEstimated(undefined)]).toStrictEqual(["", false]);
  });
});

describe("the way a Renfo is done", () => {
  const part = renfo([inSets("DB Row", ["reps", "kg"], ["12", "20"], ["8", "25"]), pause("60", "60")], {
    bySets: true,
  });

  it("goes to rounds, as many as the most sets, and back to what it was while nothing was touched", () => {
    const rounds = stepsWithWay(part, false);
    expect(rounds).toMatchObject({ bySets: false, blocks: [{ rounds: "2", lines: [{ n: "12" }, { rests: ["60"] }] }] });
    expect(stepsWithWay(rounds, true).blocks).toStrictEqual(part.blocks);
    const [block] = rounds.blocks;
    if (!block) throw new Error("No block");
    const touched = stepsWithWay({ ...rounds, blocks: [{ ...block, rounds: "3" }] }, true);
    const lines = [{ rows: Array(3).fill({ v: ["12", "20"] }) }, { rests: ["60", "60", "60"] }];
    expect(touched.blocks).toMatchObject([{ rounds: "1", lines }]);
  });

  it("has 20 sets at most, and one when its rounds are wrong", () => {
    const inRounds = (rounds: string) => ({
      ...part,
      bySets: false,
      blocks: [{ ...newStepsBlock(rounds), lines: [line("Burpee")] }],
    });
    const count = (rounds: string) => {
      const [first] = stepsWithWay(inRounds(rounds), true).blocks[0]?.lines ?? [];
      return first && "rows" in first ? first.rows?.length : null;
    };
    expect([count("4"), count("30"), count("x")]).toStrictEqual([4, 20, 1]);
  });
});

describe("the form of a part", () => {
  it("has a score once the session is done", () => {
    const part = amrap([line("Burpee", { done: "4" })], { rounds: "3" }, { withBuyIn: true, buyIn: [line("Run")] });
    const form = stepsPartForm(part, false);
    expect(form).toMatchObject({ rounds: "3", lastRoundState: "partial", lastRound: [null, "4"], buyIn: [0] });
    expect(stepsPartForm(part, true)).toMatchObject({ rounds: "0", lastRoundState: null, lastRound: [] });
    const reps = stepsPartForm(amrap([line("Burpee")], { unit: "reps", total: "87" }), false);
    expect(reps).toMatchObject({ rounds: "0", lastRoundState: "total", extraReps: "87" });
  });

  it("has the outcome of a For Time, whose attempt has no block", () => {
    const part = forTime(
      { time: "1:75" },
      { times: "3", blocks: [{ rounds: "3", lift: null, lines: [line("Burpee")] }] },
    );
    expect(stepsPartForm(part, false)).toMatchObject({ timeMin: "2", timeSec: "15", capMin: "15", blockRounds: ["3"] });
    expect(stepsPartForm({ ...part, attempt: "Fran", withCap: false }, false)).toMatchObject({
      blockRounds: [],
      blockOf: [],
      capMin: null,
      times: "3",
    });
    expect(stepsPartForm(forTime({}), false)).toMatchObject({ outcome: "finished", timeMin: null, timeSec: null });
    const capped = stepsPartForm(forTime({ outcome: "capped", missing: "9" }), false);
    expect(capped).toMatchObject({ outcome: "capped", repsMissing: "9", repsAtCap: null });
  });

  it("has the sets of a movement: the load first, and its time beside it in a Renfo", () => {
    const sets = line("DB Row", {
      cols: ["s", "kg"],
      rows: [row(["30", "20"], { pair: true, was: ["30", "22,5"] }), row(["45", ""], { pair: true, warm: true })],
    });
    const { qty, moreSets } = stepsPartForm(renfo([sets]), false);
    expect(qty).toStrictEqual([
      newQuantityForm(0, { unit: "kg", value: "20", pair: true, original: "22,5", extraUnit: "s", extraValue: "30" }),
    ]);
    expect(moreSets).toStrictEqual([newLineSetForm(0, { unit: "s", value: "45", warmup: true })]);
    const once = line("DB Row", { count: "s", seconds: "30", kg: "20", kgPair: true });
    const held = { unit: "kg", value: "20", pair: true, extraUnit: "s", extraValue: "30" };
    expect(stepsPartForm(renfo([once]), false).qty).toStrictEqual([newQuantityForm(0, held)]);
    // In a WOD, a time alone.
    expect(stepsPartForm(amrap([once]), false).qty).toStrictEqual([newQuantityForm(0, { unit: "s", value: "30" })]);
  });

  it("has the figures of an EMOM, in turn or not", () => {
    const lines = [line("Thruster", { count: "s", seconds: "40", value: "43" }), pause("20")];
    expect(stepsPartForm(emom(lines), false)).toMatchObject({
      intervals: [{ line: 0, value: "0:40" }],
      reps: [null, "0:20"],
      qty: [{ unit: "kg", value: "43" }, { unit: null }],
      capMin: null,
      intervalCount: "12",
      intervalSeconds: "60",
    });
    const every = emom([line("Burpee")], { turn: false, every: "90", count: "8" });
    expect(stepsPartForm(every, false)).toMatchObject({ intervals: [], intervalCount: "8", intervalSeconds: "90" });
  });

  it("keeps what a saved part had: its marks, its words, its warm-up and how its sets went", () => {
    const marks = [
      ["SourceText", "Au tableau"],
      ["SourceType", "strength"],
      ["FirstPrSearch", "true"],
    ] as const;
    const sets = [setLine("2", { warm: true, reserve: "2" }), setLine("1", { failed: true })];
    expect(stepsPartForm({ ...force(sets), marks, words: "Tempo", warm: true }, false)).toMatchObject({
      sourceText: "Au tableau",
      sourceType: "strength",
      firstPrSearch: true,
      note: "Tempo",
      warmup: true,
      sets: [
        { warmup: true, reserve: "2" },
        { warmup: true, failed: false },
        { warmup: false, failed: true },
      ],
    });
    expect(stepsPartForm(forTime({ outcome: "capped", done: "50" }), false)).toMatchObject({
      repsAtCap: "50",
      repsMissing: null,
    });
    expect(stepsPartForm(amrap([line("Burpee", { max: true })]), false).reps).toStrictEqual([null]);
  });

  it("is a valid session, for what the steps make from nothing", () => {
    const at = "2026-12-05T18:30";
    const parts: StepsPart[] = [
      amrap([line("Burpee"), line("DB Row", { value: "22,5", pair: true })], { rounds: "4" }),
      emom([held("30"), held("30", "Row erg")], { score: { ...newStepsPart("emom").score, total: "80" } }),
      { ...newStepsPart("rest"), given: true },
      force([setLine("3", { pct: "80" })]),
      renfo([newStepsSets(newStepsFreeRenfo(), choice("Ring row"), "", ""), pause("60", "60", "60")], { bySets: true }),
      { ...newStepsPart("free_form"), text: "Étirements" },
    ];
    const fields = parts.map((part) => partFormToFields(stepsPartForm(part, false), choices));
    const { value, errors } = sessionInputValidate(at, null, fields, at, false, false, null, newId);
    expect(errors).toStrictEqual([]);
    expect(value?.parts).toMatchObject([
      { rounds: 4, extraReps: 0, durationSeconds: 720, movements: [{ reps: 10 }, { quantities: [{ pair: true }] }] },
      {
        intervalSeconds: 60,
        intervalCount: 12,
        totalReps: 80,
        movements: [{ intervalSeconds: 30 }, { intervalSeconds: 30 }],
      },
      { restSeconds: 120 },
      { capSeconds: 900, sets: [{ prescribedPercent: 80 }, {}, {}] },
      { times: 1, blockRounds: null, movements: { length: 6 } },
      { description: "Étirements" },
    ]);
  });
});

it("a session is ahead from the minute after now", () => {
  const now = "2026-12-05T18:30:45";
  const ahead = ["2026-12-05T18:30", "2026-12-05T18:31", "2026-12-04T19:00", "2026-12-05T18:30:50"].map((at) =>
    stepsIsAhead(at, now),
  );
  expect(ahead).toStrictEqual([false, true, false, false]);
});
