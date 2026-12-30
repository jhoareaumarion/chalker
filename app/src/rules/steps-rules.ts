import { Decimal } from "./decimal";
import { forceKilos, forceLoadsOf, forceTypingOf } from "./force-typing";
import { metresChoiceOf } from "./metres";
import { quantityFromCode } from "./quantity";
import {
  type MaxUnit,
  PART_MOVEMENT_MAX_REPS,
  PART_MOVEMENT_MAX_SETS,
  type PartType,
  partMovementCount,
  SESSION_PART_MAX_BLOCK_ROUNDS,
  SESSION_PART_MAX_TIMES,
  STRENGTH_PART_MAX_SETS,
  STRENGTH_SET_MAX_REPS,
  strengthPartEstimatedSeconds,
} from "./session";
import { isBlank, SESSION_INPUT_MAX_COUNT, typed, wholeNumber } from "./session-fields";
import {
  type DefaultFor,
  newLineSetForm,
  newPartForm,
  newQuantityForm,
  newSetForm,
  type PartForm,
  partFormNumber,
  partFormParseNumber,
  type QuantityForm,
} from "./session-form";
import { SESSION_INPUT_MAX_TIME_SECONDS, type SessionError, sessionInputRoundCountsOf } from "./session-input";
import { STRENGTH_SET_MAX_PERCENT, STRENGTH_SET_MIN_PERCENT } from "./session-rules";
import type { StepsBlock, StepsLift, StepsLine, StepsPart, StepsRow, StepsScore, StepsSetLine } from "./session-steps";
import type { Sex } from "./sex";
import { type StepsLoad, type StepsMovement, stepsFormModelCountOf, stepsFormModelLoadOf } from "./steps-form-model";

// wwwroot/assets/steps.js and steps-sets.js, and the lists of Pages/Sessions/StepsFormModel.cs: a session entered one
// step at a time. A part is a `StepsPart`, every number of it as typed. These rules say what a new one starts with, what
// is wrong before the next step, and the form it makes (`stepsPartForm`), which `sessionInputValidate` then checks.

// --- What is offered in one tap ---

/** Minutes that divide by 2 to 5, the number of movements of most WODs. */
export const STEPS_USUAL_MINUTES: readonly number[] = [6, 8, 10, 12, 15, 16, 18, 20, 24, 30];

/** Reps or calories. */
export const STEPS_USUAL_COUNTS: readonly number[] = [5, 10, 15, 20, 30];

export const STEPS_USUAL_METRES: readonly number[] = [200, 400, 500, 800, 1000];

/** For a carry, a handstand walk or lunges: the distances are short. */
export const STEPS_USUAL_SHORT_METRES: readonly number[] = [10, 15, 25, 50, 100];

/** The seconds of a movement: in a Renfo, and in the other types. */
export const STEPS_USUAL_SECONDS: { readonly renfo: readonly number[]; readonly other: readonly number[] } = {
  renfo: [30, 45, 60, 90],
  other: [30, 40, 60, 90, 120, 180, 240, 300],
};

/** The seconds of a rest between two parts. */
export const STEPS_USUAL_RESTS: readonly number[] = [30, 60, 90, 120, 150, 180, 240, 300];

/** The weights of a wall ball. */
export const STEPS_BALL_KG: readonly Decimal[] = [6, 9].map(Decimal.of);

// --- What a part starts with ---

export const newStepsBlock = (rounds = "1"): StepsBlock => ({ rounds, lift: null, lines: [] });

/** A part whose type was just chosen. */
export const newStepsPart = (type: PartType): StepsPart => ({
  type,
  duration: type === "strength" ? "15" : "12",
  times: "1",
  withBuyIn: false,
  buyIn: [],
  lines: [],
  withCap: true,
  cap: "15",
  rest: "120",
  given: false,
  text: "",
  blocks: [newStepsBlock()],
  bySets: false,
  words: null,
  warm: null,
  attempt: null,
  marks: [],
  warmSets: false,
  turn: true,
  every: null,
  count: "",
  score: {
    unit: "rounds",
    rounds: "0",
    last: "detail",
    extra: "",
    total: "",
    outcome: "finished",
    time: "",
    missing: "",
    done: null,
  },
});

/** The Renfo that « Renfo libre » opens on: made of sets. */
export const newStepsFreeRenfo = (): StepsPart => ({ ...newStepsPart("accessory"), bySets: true });

/** The load a movement starts with, as typed; blank for a barbell or none. */
export function stepsStartLoad(load: StepsLoad | "", defaultFor: DefaultFor, sex: Sex | null): string {
  if (load === "" || load === "barbell") return "";
  const [light, heavy] = STEPS_BALL_KG as readonly [Decimal, Decimal];
  return partFormNumber(load === "ball" ? (sex === "women" ? light : heavy) : defaultFor(load));
}

const newLine = (movement: StepsMovement, figure: string): StepsLine => {
  const countedIn = stepsFormModelCountOf(movement);
  return {
    id: movement.id,
    name: movement.name,
    figure,
    count: countedIn,
    countedIn,
    takesReps: countedIn === "reps",
    machine: false,
    n: "10",
    seconds: "60",
    load: stepsFormModelLoadOf(movement) ?? "",
    value: "",
    pair: false,
    kg: "",
    kgPair: false,
    done: "",
    max: false,
    series: "1",
    cols: null,
    rows: null,
    rests: null,
    warmSets: false,
    slot: null,
    hold: false,
  };
};

/** A movement just chosen, counted once in a round. `start` is `stepsStartLoad` of its load. */
export function newStepsLine(part: StepsPart, movement: StepsMovement, figure: string, start: string): StepsLine {
  const line = newLine(movement, figure);
  const [renfo, turn, { countedIn }] = [isRenfo(part), stepsInTurn(part), line];
  // A carry is counted in metres at first.
  const first = (!renfo && metresChoiceOf(line.name)?.[0]) || countedIn;
  return {
    ...line,
    // In an EMOM a movement is given its duration alone; in a Renfo one that takes no reps is done in time.
    count: turn || (renfo && countedIn !== "reps") ? "s" : first,
    machine: countedIn === "cal" && !turn && !renfo,
    n: stepsStartCount(first, line.name),
    seconds: renfo ? "45" : "60",
    value: start,
  };
}

/** What the number of a movement starts with, once it is counted in another unit too. */
export const stepsStartCount = (count: string, name: string) =>
  count !== "m" ? "10" : metresChoiceOf(name) ? "50" : "400";

/** A movement just chosen in a Renfo made of sets: as many sets as the movements beside it, 3 for the first. */
export function newStepsSets(part: StepsPart, movement: StepsMovement, figure: string, start: string): StepsLine {
  const line = newLine(movement, figure);
  const cols = stepsColsOf(line.takesReps ? "reps" : "s", line.load);
  const beside = movementLines(part).find((each) => each.rows)?.rows;
  const row = newRow(cols.map((unit) => startOf(unit, start)));
  return { ...line, count: cols[0] ?? "reps", cols, rows: Array.from({ length: beside?.length ?? 3 }, () => row) };
}

/** A rest just added among the movements of a Renfo, once: `stepsFollowRests` says it for each set. */
export const newStepsRest = (movement: StepsMovement, figure: string, seconds: string): StepsLine => ({
  ...newLine(movement, figure),
  count: "rest",
  n: "0",
  load: "",
  rests: [seconds],
});

const newRow = (v: readonly string[], pair = false): StepsRow => ({ v, pair, was: [], warm: false });

const startOf = (unit: string, start: string) => (unit === "reps" ? "10" : unit === "s" ? "45" : start);

// --- What a part is ---

const isRenfo = (part: StepsPart) => part.type === "accessory";

/** Made of blocks of rounds. */
export const stepsInBlocks = (part: StepsPart) => part.type === "for_time" || isRenfo(part);

const isSets = (line: StepsLine | StepsSetLine): line is StepsSetLine => "sets" in line;

/** The movements of the rounds, of all the blocks; none for a Force part. */
const movementLines = (part: StepsPart): readonly StepsLine[] =>
  stepsInBlocks(part) ? part.blocks.flatMap(blockLines) : part.lines;

const blockLines = (block: StepsBlock) => block.lines.filter((line): line is StepsLine => !isSets(line));

/** The movements of the buy-in, kept aside while it is not asked for. */
const buyInOf = (part: StepsPart) => (part.withBuyIn ? part.buyIn : []);

const setLines = (part: StepsPart) => part.blocks.flatMap((block) => block.lines.filter(isSets));

/** The movements of a part, or the lines of sets of a Force part: `PART_MOVEMENT_MAX_PER_PART` at most. */
export const stepsLineCount = (part: StepsPart) =>
  part.type === "strength" ? setLines(part).length : buyInOf(part).length + movementLines(part).length;

/** The sets of a Force part, of all its lifts: `STRENGTH_PART_MAX_SETS` at most. */
export const stepsForceSets = (part: StepsPart) => sum(setLines(part).map((line) => Number(line.sets)));

/** The load of each set of a line, blank for one that is not noted. */
export const stepsLoadsOf = ({ sets, load, loads }: StepsSetLine): readonly string[] =>
  loads ?? Array.from({ length: Number(sets) || 0 }, () => load);

/** The heaviest load of a line as typed; blank when none is noted. */
export const stepsTopLoad = (line: StepsSetLine): string =>
  stepsLoadsOf(line).reduce((most, load) => (forceKilos(load) > forceKilos(most) ? load : most || load), "");

/** How long a Force part timed by the rest between its sets lasts, in seconds; null for one timed by its duration. */
export const stepsForceSeconds = (part: StepsPart): number | null =>
  part.setRest === undefined ? null : strengthPartEstimatedSeconds(stepsForceSets(part), Number(part.setRest));

/** Whether the type of the part has a score to give once it is done. */
export const stepsIsScored = ({ type }: StepsPart) => type === "amrap" || type === "emom" || type === "for_time";

/** Whether anything was given to a part once its type was chosen; one that was left before is not kept. */
export function stepsIsStarted(part: StepsPart): boolean {
  if (part.type === "rest") return part.given;
  if (part.type === "free_form") return !isBlank(part.text);
  return part.blocks.some((b) => b.lines.length > 0) || part.lines.length > 0 || part.buyIn.length > 0;
}

/** A session has a part that is not a rest. */
export const stepsOnlyRests = (parts: readonly StepsPart[]) => parts.every((part) => part.type === "rest");

/** An EMOM whose movements follow one another, each with its duration; an older one may have them all in each interval. */
export const stepsInTurn = (part: StepsPart) => part.type === "emom" && part.turn;

/** The length of an EMOM. */
export const stepsEmomSeconds = (part: StepsPart) =>
  part.every ? Number(part.every) * Number(part.count) : Number(part.duration) * 60;

const slotOf = (line: StepsLine) => Number(line.slot ?? (line.rests ? line.rests[0] || "60" : line.seconds));

/** How long the movements of an EMOM last, one after the other. */
export const stepsTurnOf = (lines: readonly StepsLine[]) => sum(lines.map(slotOf));

/** The movements of the first minute of an EMOM that is not filled; none when they all are. */
export function stepsUnfilled(part: StepsPart): readonly StepsLine[] {
  let into = 0;
  let sharing: StepsLine[] = [];
  for (const line of part.lines) {
    const seconds = slotOf(line);
    // A whole minute takes none of the one left open before it.
    if (into > 0 && seconds % 60 === 0) return sharing;
    sharing = into > 0 ? [...sharing, line] : [line];
    if (into > 0 && into + seconds > 60) return sharing;
    into = (into + seconds) % 60;
  }
  return into === 0 ? [] : sharing;
}

/** The rounds of a Renfo of one block, saved as its count, for its title; 1 for any other. */
export function stepsSoleRounds(part: StepsPart): number {
  const filled = part.blocks.filter((block) => block.lines.length > 0);
  // A part in words alone has its rounds too.
  const [only, ...others] = filled.length > 0 ? filled : part.blocks;
  return (others.length === 0 && whole(only?.rounds ?? null, 1, SESSION_PART_MAX_TIMES)) || 1;
}

/** A block left without a movement is dropped, unless the part has no other. */
export function stepsWithoutEmptyBlocks(part: StepsPart): StepsPart {
  const blocks = part.blocks.filter((block) => block.lines.length > 0);
  return blocks.length > 0 ? { ...part, blocks } : part;
}

/** In a Renfo made of sets, a rest is taken after each: the same one, as many times as the movement with the most sets. */
export function stepsFollowRests(part: StepsPart): StepsPart {
  const [first, ...others] = part.blocks;
  if (!part.bySets || !first) return part;
  const most = Math.max(0, ...blockLines(first).map((line) => line.rows?.length ?? 0));
  const lines = first.lines.map((line) => {
    const rests = isSets(line) ? null : line.rests;
    const [rest] = rests ?? [];
    return most > 0 && rest !== undefined && rests?.every((r) => r === rest)
      ? { ...line, rests: Array.from({ length: most }, () => rest) }
      : line;
  });
  return { ...part, blocks: [{ ...first, lines }, ...others] };
}

// --- What the sets of a movement are ---

/** What a set asks for: a movement in reps has its load or its height beside them, one in time its load alone. */
export function stepsColsOf(way: "reps" | "s", load: StepsLoad | ""): readonly string[] {
  if (way === "s") return load === "box" ? ["s"] : ["s", "kg"];
  return load === "" ? ["reps"] : ["reps", load === "box" ? "cm" : "kg"];
}

/** The sets done in reps, in max reps, whose reps are said once done, or in time. The load stays when it is said the same way. */
export function stepsChangeWay(line: StepsLine, chosen: "reps" | "max" | "s"): StepsLine {
  const max = chosen === "max";
  const way = max ? "reps" : chosen;
  const before = line.cols ?? [];
  const cols = stepsColsOf(way, line.load);
  const rows = line.rows?.map((row) => ({
    ...row,
    v: cols.map((unit, c) => (c === 0 ? (max ? "" : startOf(unit, "")) : (row.v[before.indexOf(unit)] ?? ""))),
  }));
  return { ...line, count: way, max, cols, rows: rows ?? null };
}

/** The same movement counted once in each round, from its first set. */
export function stepsLineFromSets(line: StepsLine): StepsLine {
  const [row] = line.rows ?? [];
  const of = (unit: string) => row?.v[line.cols?.indexOf(unit) ?? -1] ?? "";
  const inTime = line.cols?.[0] === "s";
  const load = of(line.load === "box" ? "cm" : "kg");
  const pair = row?.pair === true;
  return {
    ...line,
    cols: null,
    rows: null,
    series: "1",
    count: inTime ? "s" : "reps",
    machine: false,
    max: false,
    done: "",
    n: of("reps") || "10",
    seconds: of("s") || "45",
    value: inTime ? "" : load,
    pair: !inTime && pair,
    kg: inTime ? load : "",
    kgPair: inTime && pair,
  };
}

/** The same movement in as many sets as its rounds. */
export function stepsSetsFromLine(line: StepsLine, count: number): StepsLine {
  const inTime = line.count === "s";
  const cols = stepsColsOf(inTime ? "s" : "reps", line.load);
  const load = inTime ? line.kg : line.value;
  const v = cols.map((unit) => (unit === "reps" ? line.n : unit === "s" ? line.seconds : load));
  const row = newRow(v, inTime ? line.kgPair : line.pair);
  return { ...line, cols, rows: Array.from({ length: count }, () => row) };
}

/**
 * A Renfo done by sets, each movement saying its own, or in rounds of them all. What the change leaves out, such as sets
 * that differ, comes back with the choice before it as long as nothing was touched since.
 */
export function stepsWithWay(part: StepsPart, bySets: boolean): StepsPart {
  const [block] = part.blocks;
  if (!block || part.bySets === bySets) return part;
  const { before } = part;
  const same = before && JSON.stringify(before.made) === JSON.stringify(block);
  const made = same ? before.block : bySets ? blockInSets(block) : blockInRounds(block);
  return { ...part, bySets, blocks: [made], before: { block, made } };
}

function blockInSets(block: StepsBlock): StepsBlock {
  const count = Math.min(whole(block.rounds, 1, SESSION_PART_MAX_BLOCK_ROUNDS) ?? 1, PART_MOVEMENT_MAX_SETS);
  const lines = blockLines(block).map((line) =>
    line.rests
      ? { ...line, rests: Array.from({ length: count }, () => line.rests?.[0] ?? "") }
      : stepsSetsFromLine(line, count),
  );
  return { ...block, rounds: "1", lines };
}

function blockInRounds(block: StepsBlock): StepsBlock {
  const before = blockLines(block);
  const count = Math.max(1, ...before.map((line) => line.rows?.length ?? 0));
  const lines = before.map((line) =>
    line.rests ? { ...line, rests: [line.rests[0] ?? ""] } : stepsLineFromSets(line),
  );
  return { ...block, rounds: String(count), lines };
}

// --- The lifts of a Force part ---

/** The part whose lift of this place was chosen, and where its sets are: a lift already entered is not entered twice. */
export function stepsWithLift(part: StepsPart, place: number, lift: StepsLift): { part: StepsPart; block: number } {
  const other = part.blocks.findIndex((block, b) => b !== place && block.lift?.id === lift.id);
  if (other >= 0) return { part, block: other };
  return {
    part: { ...part, blocks: part.blocks.map((block, b) => (b === place ? { ...block, lift } : block)) },
    block: place,
  };
}

// --- Loads ---

/** The load a % of a 1RM gives, to the nearest 2.5 kg. */
export const stepsLoadFrom = (max: Decimal, percent: number): Decimal =>
  max.times(percent).dividedBy(250).round(0, "awayFromZero").times(Decimal.of("2.5"));

/** The 1RM of a lift of a Force part, in kg; null without one. */
export const stepsMaxOf = ({ max }: StepsLift): Decimal | null => partFormParseNumber(max);

/** A % of the 1RM as typed; null when it is not one. */
export const stepsPercentOf = (pct: string) => whole(pct, STRENGTH_SET_MIN_PERCENT, STRENGTH_SET_MAX_PERCENT);

/** Sets with another %: their load follows it, and stays as it is without a 1RM or while the % is wrong. */
export function stepsWithPercent(line: StepsSetLine, lift: StepsLift, pct: string): StepsSetLine {
  const [max, percent] = [stepsMaxOf(lift), stepsPercentOf(pct)];
  return { ...line, pct, ...(max && percent !== null && { load: partFormNumber(stepsLoadFrom(max, percent)) }) };
}

/** Sets just added to a lift: 5 × 5 in kg, and 75 % for who changes to it. */
export const newStepsSetLine = (lift: StepsLift): StepsSetLine =>
  stepsTyping({ sets: "5", reps: "5", pct: "", load: "", failed: false, reserve: null, warm: false }, lift);

/** Sets as their page opens on them: by the % they were saved with, else by their loads. */
export function stepsTyping(line: StepsSetLine, lift: StepsLift): StepsSetLine {
  if (line.typing) return line;
  if (line.pct) return { ...line, typing: { ...forceTypingOf(stepsLoadsOf(line)), by: "percent" } };
  const { loads, ...rest } = line;
  return { ...stepsWithPercent({ ...rest, load: "" }, lift, "75"), typing: forceTypingOf(stepsLoadsOf(line)) };
}

/** A number as typed, with a comma, when it has these digits at most and is over 0, up to `most`; null otherwise. */
function measure(value: string, digits: number, most: number): string | null {
  const given = value.replace(".", ",");
  if (!new RegExp(`^\\d{1,${digits}}(,\\d{1,2})?$`).test(given)) return null;
  const number = partFormParseNumber(given);
  return number?.greaterThan(0) && !number.greaterThan(most) ? given : null;
}

const MAX_KG = 500;

const MAX_CM = 200;

// --- The score ---

/** What the sets of a line of an AMRAP count, without those that count nothing. */
const setCounts = (part: StepsPart, line: StepsLine): readonly number[] =>
  setsOf(part, line)
    .map((set) => (line.rests ? 0 : partMovementCount(whole(set.reps, 1, PART_MOVEMENT_MAX_REPS), counted(set))))
    .filter((count) => count > 0);

const counted = (set: StepsSet) =>
  set.quantities.flatMap((q) => {
    const [unit, value] = [quantityFromCode(q.unit), partFormParseNumber(q.value)];
    return unit && value ? [{ unit, value }] : [];
  });

const roundCountsOf = (part: StepsPart) => sessionInputRoundCountsOf(part.lines.map((line) => setCounts(part, line)));

/** The unit that a line counts in one round: "reps", or the code of a quantity that counts. */
export function stepsLineUnit(line: StepsLine): string {
  if (!line.cols) return line.count;
  const unit = line.cols.find((each) => ["cal", "m", "s", "min"].includes(each));
  return unit === "min" ? "s" : (unit ?? "reps");
}

/** One set of each movement is one round of an AMRAP: its rounds are then counted, not typed; null otherwise. */
export const stepsMadeRounds = (part: StepsPart): number | null => roundCountsOf(part).rounds;

/** What each line of an AMRAP counts in one round: the most of it in the last one. */
export const stepsCountsOf = (part: StepsPart): readonly number[] => roundCountsOf(part).counts;

/** What a line in max is asked for as many as possible of. In an EMOM its count is its time: an erg is then in calories. */
export function stepsLineMax({ count, countedIn }: StepsLine): MaxUnit {
  if (count === "cal" || count === "m") return count;
  return count === "s" && countedIn === "cal" ? "cal" : "reps";
}

/** In an EMOM done in turn, a movement counted in reps or in calories can be in max; one in metres or held cannot. */
export const stepsEmomMax = (part: StepsPart, { countedIn }: StepsLine): "reps" | "cal" | null =>
  stepsInTurn(part) && (countedIn === "reps" || countedIn === "cal") ? countedIn : null;

/** What the score of an AMRAP counts when its rounds are a single movement in max; null otherwise. */
export function stepsMaxUnit({ type, lines }: StepsPart): MaxUnit | null {
  if (type !== "amrap") return null;
  const [only, ...others] = lines;
  return only?.max && others.length === 0 ? stepsLineMax(only) : null;
}

export const stepsIsMax = (part: StepsPart) => stepsMaxUnit(part) !== null;

/** What the score is given in: an EMOM and a movement in max have one number. */
export function stepsUnitOf(part: StepsPart): StepsScore["unit"] {
  if (stepsIsMax(part) || part.type === "emom") return "reps";
  return stepsMadeRounds(part) === null ? part.score.unit : "rounds";
}

/** The rounds of an AMRAP, as typed or as its sets make them. */
export const stepsRoundsGiven = (part: StepsPart) => String(stepsMadeRounds(part) ?? part.score.rounds);

/** The reps of the last round of an AMRAP; what is wrong counts 0. */
export function stepsExtraOf(part: StepsPart): number {
  if (part.score.last === "total") return whole(part.score.extra || "0", 0, SESSION_INPUT_MAX_COUNT) ?? 0;
  const counts = stepsCountsOf(part);
  return sum(part.lines.map((line, l) => whole(line.done, 0, counts[l] ?? 0) ?? 0));
}

/** A For Time stopped by its cap. */
export const stepsIsCapped = (part: StepsPart) => part.withCap && part.score.outcome === "capped";

/** The seconds of a time typed as digits: "13:42" is 822, and "1:75" 135. */
export function stepsSecondsOf(time: string): number {
  const digits = time.replace(/[^0-9]/g, "");
  return Number(digits.slice(0, -2)) * 60 + Number(digits.slice(-2));
}

/** A time while its digits are typed, filled from the right: 1, 13, 134 then 1342 read 0:01, 0:13, 1:34 then 13:42. */
export function stepsTimeTyped(time: string): string {
  const digits = time
    .replace(/[^0-9]/g, "")
    .replace(/^0+/, "")
    .slice(0, 5);
  return digits && `${digits.slice(0, -2) || "0"}:${digits.slice(-2).padStart(2, "0")}`;
}

// --- What is wrong before the next step ---

/** Whether the number of times a part was done is wrong. */
export const stepsTimesAreWrong = (times: string) => whole(times, 1, SESSION_PART_MAX_TIMES) === null;

/** What is wrong with what a part is made of. */
export type StepsProblem =
  | { readonly code: "textRequired" | "movementRequired" | "setsRequired" }
  | { readonly code: "setCountInvalid" | "blockRoundsInvalid"; readonly block: number }
  /** The movements that share a minute without filling it, and what they last. */
  | { readonly code: "minuteNotFilled"; readonly lines: readonly StepsLine[]; readonly seconds: number }
  | { readonly code: "turnOverTotal"; readonly seconds: number; readonly total: number }
  /** Max reps is for a movement alone. */
  | { readonly code: "maxNotAlone"; readonly line: StepsLine };

export function stepsProblemOf(part: StepsPart): StepsProblem | null {
  switch (part.type) {
    case "rest":
      return null;
    case "free_form":
      return isBlank(part.text) ? { code: "textRequired" } : null;
    case "strength":
      if (setLines(part).length === 0) return { code: "setsRequired" };
      return stepsForceSets(part) > STRENGTH_PART_MAX_SETS
        ? { code: "setCountInvalid", block: part.blocks.length - 1 }
        : null;
  }
  // Rests alone do not describe a part.
  if (movementLines(part).every((line) => line.rests) && isBlank(part.words)) return { code: "movementRequired" };
  if (part.type === "for_time" || part.type === "accessory") {
    const block = part.blocks.findIndex(
      ({ lines, rounds }) => lines.length > 0 && whole(rounds, 1, SESSION_PART_MAX_BLOCK_ROUNDS) === null,
    );
    return block < 0 ? null : { code: "blockRoundsInvalid", block };
  }
  if (part.type === "emom") {
    if (!part.turn) return null;
    const lines = stepsUnfilled(part);
    if (lines.length > 0) return { code: "minuteNotFilled", lines, seconds: stepsTurnOf(lines) };
    const [seconds, total] = [stepsTurnOf(part.lines), stepsEmomSeconds(part)];
    return seconds > total ? { code: "turnOverTotal", seconds, total } : null;
  }
  const line = part.lines.find((each) => each.max);
  return line && !stepsIsMax(part) ? { code: "maxNotAlone", line } : null;
}

/** What is wrong with a score: its code, and the line of the AMRAP whose reps are over what it counts. */
export interface StepsScoreError {
  readonly code: SessionError;
  readonly line: number | null;
}

/** Checks the score of a part done, for the types that have one; null when it is right. */
export function stepsCheckScore(part: StepsPart): StepsScoreError | null {
  const { score } = part;
  const wrong = (code: SessionError, line: number | null = null): StepsScoreError => ({ code, line });
  const reps = (value: string, missing: SessionError, invalid: SessionError) =>
    whole(value, 1, SESSION_INPUT_MAX_COUNT) === null ? wrong(value === "" ? missing : invalid) : null;

  if (part.type === "for_time") {
    if (stepsIsCapped(part)) {
      if (score.done === null) return reps(score.missing, "repsMissingRequired", "repsMissingInvalid");
      return whole(score.done, 0, SESSION_INPUT_MAX_COUNT) === null ? wrong("repsAtCapInvalid") : null;
    }
    const seconds = stepsSecondsOf(score.time);
    if (score.time === "") return wrong("timeRequired");
    if (seconds > SESSION_INPUT_MAX_TIME_SECONDS) return wrong("timeOutOfRange");
    return part.withCap && seconds > Number(part.cap) * 60 ? wrong("timeOverCap") : null;
  }
  if (part.type === "emom") return reps(score.total, "resultRequired", "totalRepsInvalid");
  if (part.type !== "amrap") return null;
  if (stepsUnitOf(part) === "reps") return reps(score.total, "scoreRequired", "extraRepsInvalid");

  const rounds = whole(stepsRoundsGiven(part), 0, 999);
  if (rounds === null) return wrong("roundsInvalid");
  const counts = stepsCountsOf(part);
  if (score.last === "total") {
    const extra = whole(score.extra || "0", 0, SESSION_INPUT_MAX_COUNT);
    if (extra === null) return wrong("extraRepsInvalid");
    const round = sum(counts);
    if (round > 0 && extra >= round) return wrong("lastRoundOverRound");
  } else {
    const over = part.lines.findIndex((line, l) => {
      const most = counts[l] ?? 0;
      return most > 0 && whole(line.done || "0", 0, most) === null;
    });
    if (over >= 0) return wrong("lastRoundOverCount", over);
  }
  return rounds > 0 || stepsExtraOf(part) > 0 ? null : wrong("scoreRequired");
}

/** A line as it is kept, its numbers written as they are read, or the field that is wrong. */
export type StepsKept<Line, Field extends string> =
  { readonly line: Line; readonly wrong: null } | { readonly line: null; readonly wrong: Field };

/** What a movement of a Renfo held for a time is loaded with is apart: `kg`, not `value`. */
const isHeld = (part: StepsPart, line: StepsLine) => isRenfo(part) && line.count === "s";

/** Checks a movement counted once in a round, on the page of its figures. A time is chosen, never wrong. */
export function stepsKeepLine(part: StepsPart, line: StepsLine): StepsKept<StepsLine, "series" | "n" | "load"> {
  const wrong = (field: "series" | "n" | "load") => ({ line: null, wrong: field });
  const series = whole(line.series, 1, PART_MOVEMENT_MAX_SETS);
  if (series === null) return wrong("series");
  const counts = !line.max && line.count !== "s";
  const n = whole(line.n, 1, line.count === "reps" ? PART_MOVEMENT_MAX_REPS : 9999);
  if (counts && n === null) return wrong("n");
  const held = isHeld(part, line);
  const load = typed(held ? (line.load === "box" ? "" : line.kg) : line.load === "" ? "" : line.value);
  const value = load === "" ? "" : measure(load, 3, MAX_KG);
  if (value === null) return wrong("load");
  const pair = line.load === "dumbbell" || line.load === "kettlebell";
  return {
    line: {
      ...line,
      series: String(series),
      n: counts ? String(n) : line.n,
      value: held ? "" : value,
      pair: !held && pair && line.pair,
      kg: held ? value : "",
      kgPair: held && value !== "" && pair && line.kgPair,
    },
    wrong: null,
  };
}

/** A load as typed, blank for none; null when it is wrong. A bar may be said to weigh 0. */
function forceLoad(given: string): string | null {
  const load = typed(given).replace(".", ",");
  if (load === "") return "";
  const kg = /^\d{1,3}(,\d{1,2})?$/.test(load) ? partFormParseNumber(load) : null;
  return kg && !kg.greaterThan(MAX_KG) ? load : null;
}

/** `set`: the one whose load is wrong, when each has its own. */
export type StepsKeptSets =
  | { readonly line: StepsSetLine; readonly wrong: null }
  | {
      readonly line: null;
      readonly wrong: "sets" | "reps" | "pct" | "loadRequired" | "load";
      readonly set?: number;
    };

/**
 * Checks one line of sets of a Force part, being added or in place of `replaced`. By their loads, any may be blank; by the
 * %, which may be left out, the load is asked for.
 */
export function stepsKeepSets(
  part: StepsPart,
  { typing, ...line }: StepsSetLine,
  replaced: StepsSetLine | null,
): StepsKeptSets {
  const others = stepsForceSets(part) - Number(replaced?.sets ?? 0);
  const sets = whole(line.sets, 1, STRENGTH_PART_MAX_SETS - others);
  if (sets === null) return { line: null, wrong: "sets" };
  const reps = whole(line.reps, 1, STRENGTH_SET_MAX_REPS);
  if (reps === null) return { line: null, wrong: "reps" };
  const { loads: _, ...kept } = { ...line, sets: String(sets), reps: String(reps) };
  if (typing?.by === "kg") {
    const loads = forceLoadsOf(typing, sets).map(forceLoad);
    const set = loads.indexOf(null);
    if (set >= 0) return { line: null, wrong: "load", set };
    const given = loads.map((load) => load ?? "");
    const [load = ""] = given;
    const differ = given.some((each) => forceKilos(each) !== forceKilos(load) || !each !== !load);
    return { line: { ...kept, pct: "", ...(differ ? { load: "", loads: given } : { load }) }, wrong: null };
  }
  const pct = isBlank(line.pct) ? "" : stepsPercentOf(line.pct);
  if (pct === null) return { line: null, wrong: "pct" };
  if (isBlank(line.load)) return { line: null, wrong: "loadRequired" };
  const load = forceLoad(line.load);
  if (load === null) return { line: null, wrong: "load" };
  return { line: { ...kept, pct: String(pct), load }, wrong: null };
}

/** The first number that is wrong in the sets of a movement: its set and its column. */
export interface StepsWrongSet {
  readonly row: number;
  readonly col: number;
}

/**
 * Checks the sets of a movement. Each has a number in its first column, unless it is in max or was saved without one (`was`). With
 * `open`, a movement that had a set with nothing on it when its page opened, a set may stay blank.
 */
export function stepsCheckRows(line: StepsLine, open: boolean): StepsWrongSet | null {
  const cols = line.cols ?? [];
  for (const [row, { v, was }] of (line.rows ?? []).entries()) {
    for (const [col, unit] of cols.entries()) {
      const value = v[col] ?? "";
      if (value === "") continue;
      const most = unit === "kg" ? MAX_KG : unit === "cm" ? MAX_CM : 99_999;
      const right = unit === "reps" ? whole(value, 1, PART_MOVEMENT_MAX_REPS) : measure(value, 5, most);
      if (right === null) return { row, col };
    }
    if (!open && !line.max && (v.every((value) => value === "") || (v[0] === "" && was.length === 0)))
      return { row, col: 0 };
  }
  return null;
}

/** `open` of `stepsCheckRows`, when the page of the sets opens. */
export const stepsHasBlankRow = (line: StepsLine) => line.rows?.some((row) => row.v.every((v) => v === "")) === true;

// --- The form ---

/** One set as the form has it: its reps, or the time of a rest, and its quantities. */
interface StepsSet {
  readonly reps: string;
  readonly warm: boolean;
  readonly quantities: readonly StepsQuantity[];
}

interface StepsQuantity {
  readonly unit: string;
  readonly value: string;
  readonly pair: boolean;
  readonly was: string | null;
}

/** The unit of the value of a line, which its load says. */
const loadUnit = (load: StepsLine["load"]) => (load === "box" ? "cm" : "kg");

/** The sets of a line. In a Renfo the load is the quantity of a set, and its time is beside it. */
function setsOf(part: StepsPart, line: StepsLine): readonly StepsSet[] {
  if (line.rests) {
    return line.rests.map((rest) => ({ reps: rest === "" ? "" : clock(Number(rest)), warm: false, quantities: [] }));
  }
  const { cols, rows } = line;
  if (cols && rows) {
    return rows.map(({ v, pair, was, warm }) => ({
      warm,
      reps: v[cols.indexOf("reps")] ?? "",
      quantities: cols
        .map((unit, c) => ({ unit, value: v[c] ?? "", pair: unit === "kg" && pair, was: was[c] || null }))
        .filter(({ unit, value }) => unit !== "reps" && value !== "")
        .toSorted((a, b) => Number(b.unit === "kg") - Number(a.unit === "kg")),
    }));
  }
  const quantity = (unit: string, value: string, pair = false): StepsQuantity => ({ unit, value, pair, was: null });
  const quantities = (): readonly StepsQuantity[] => {
    const load = line.value === "" ? [] : [quantity(loadUnit(line.load), line.value, line.pair)];
    if (line.max && stepsLineMax(line) !== "reps") return load;
    // The duration of a movement of an EMOM done in turn is its interval.
    if (line.count === "reps" || stepsInTurn(part)) return load;
    const amount = quantity(line.count, line.count === "s" ? line.seconds : line.n);
    if (isHeld(part, line) && line.kg !== "") return [quantity("kg", line.kg, line.kgPair), amount];
    // The load carried over the metres, first as it is in a Renfo.
    return line.count === "m" ? [...load, amount] : [amount];
  };
  const set = { reps: line.count === "reps" && !line.max ? line.n : "", warm: false, quantities: quantities() };
  return Array.from({ length: Number(line.series) }, () => set);
}

/**
 * The part as the form of a session: `partFormToFields` then gives what `sessionInputValidate` checks. A part `ahead`, of
 * a session still to do, has no score.
 */
export function stepsPartForm(part: StepsPart, ahead: boolean): PartForm {
  const { type } = part;
  if (type === "rest") return newPartForm({ type, rest: clock(Number(part.rest)) });
  const marked = { type, ...marksOf(part) };
  if (type === "free_form") return newPartForm({ ...marked, description: part.text });
  const own = { ...marked, warmup: part.warm === true };
  if (type === "strength") return newPartForm({ ...own, ...forceOf(part), note: part.words });

  const buyIn = buyInOf(part);
  const lines = [...buyIn, ...movementLines(part)];
  const sets = lines.map((line) => {
    const own = setsOf(part, line);
    // The reps of a set in max are those done: a plan has none.
    return ahead && line.max ? own.map((set) => ({ ...set, reps: "" })) : own;
  });
  // In an AMRAP, max reps is told by a line without reps (ADR 0071).
  const maxes = lines.flatMap((line, i) => {
    const unit = stepsLineMax(line);
    return line.max && (unit !== "reps" || type !== "amrap") ? [{ line: i, unit }] : [];
  });
  // A For Time that is an attempt has no block of rounds, which no benchmark has: it would no longer be one.
  const blocks = stepsInBlocks(part) && !part.attempt ? part.blocks : [];
  return newPartForm({
    ...own,
    description: part.words,
    times: part.times,
    capMin: type === "for_time" && part.withCap ? part.cap : null,
    ...(type === "amrap" ? { durationMin: part.duration } : {}),
    ...(type === "emom"
      ? { intervalCount: part.every ? part.count : part.duration, intervalSeconds: part.every ?? "60" }
      : {}),
    blockRounds: blocks.map((block) => block.rounds),
    blockOf: blocks.flatMap((block, b) => block.lines.map(() => b)),
    movements: lines.map((line) => line.id),
    buyIn: buyIn.map((_, i) => i),
    intervals: stepsInTurn(part)
      ? lines.flatMap((line, i) => (line.rests ? [] : [{ line: i, value: clock(slotOf(line)) }]))
      : [],
    reps: sets.map(([first]) => first?.reps || null),
    qty: sets.flatMap(([first], i) => (first ? [newQuantityForm(i, quantityOf(first))] : [])),
    moreSets: sets.flatMap(([, ...others], i) =>
      others.map((set) => newLineSetForm(i, { ...quantityOf(set), reps: set.reps || null })),
    ),
    ...(maxes.length > 0 && { maxes }),
    ...(ahead ? {} : scoreOf(part, buyIn.length)),
  });
}

/** Every part of a session, in the form that is checked and saved. */
export const stepsPartForms = (parts: readonly StepsPart[], ahead: boolean): readonly PartForm[] =>
  parts.map((part) => stepsPartForm(part, ahead));

function quantityOf({ warm, quantities: [own, beside] }: StepsSet): Partial<QuantityForm> {
  return {
    unit: own?.unit ?? null,
    value: own?.value ?? null,
    pair: own?.pair === true,
    original: own?.was ?? null,
    warmup: warm,
    extraUnit: beside?.unit ?? null,
    extraValue: beside?.value ?? null,
  };
}

/** What the part was made from or for, which no step changes. */
function marksOf(part: StepsPart): Partial<PartForm> {
  const of = (name: string) => part.marks.find(([mark]) => mark === name)?.[1] ?? null;
  return {
    sourceText: of("SourceText"),
    // The mark is the type the part was read as, by the code of a `PartType`.
    sourceType: of("SourceType") as PartType | null,
    benchmarkKey: of("BenchmarkKey"),
    benchmarkVersion: of("BenchmarkVersion"),
    firstPrSearch: of("FirstPrSearch") === "true",
  };
}

/** A Force part: its time, its lifts, and one set per set of each line. */
const forceOf = (part: StepsPart): Partial<PartForm> => ({
  forceCapMin: part.duration,
  ...(part.setRest !== undefined && { forceSetRest: part.setRest }),
  lifts: part.blocks.map((block) => block.lift?.id ?? null),
  sets: part.blocks.flatMap((block, lift) =>
    block.lines.filter(isSets).flatMap((line) => {
      const { reps, pct, warm, failed, reserve } = line;
      const set = newSetForm({ lift, reps, percent: pct || null, warmup: warm, failed, reserve });
      return stepsLoadsOf(line).map((load) => ({ ...set, load, ...(load === "" && { loadOptional: true as const }) }));
    }),
  ),
});

function scoreOf(part: StepsPart, buyIn: number): Partial<PartForm> {
  const { score } = part;
  if (part.type === "emom") return { totalReps: score.total };
  if (part.type === "for_time") {
    if (stepsIsCapped(part)) {
      return {
        outcome: "capped",
        ...(score.done === null ? { repsMissing: score.missing } : { repsAtCap: score.done }),
      };
    }
    const seconds = stepsSecondsOf(score.time);
    const time = score.time && { timeMin: String(Math.trunc(seconds / 60)), timeSec: String(seconds % 60) };
    return { outcome: "finished", ...(time || {}) };
  }
  if (part.type !== "amrap") return {};
  if (stepsUnitOf(part) === "reps") return { rounds: "0", lastRoundState: "total", extraReps: score.total || "0" };
  const rounds = stepsRoundsGiven(part);
  if (score.last === "total") return { rounds, lastRoundState: "total", extraReps: score.extra || "0" };
  const lastRound = [...Array.from({ length: buyIn }, () => null), ...part.lines.map((line) => line.done || null)];
  return { rounds, lastRoundState: "partial", lastRound };
}

/** Whether a session of this date and time is still to do: "2026-12-05T18:30", to the minute, in the athlete's zone. */
export const stepsIsAhead = (at: string, now: string) => at.slice(0, 16) > now.slice(0, 16);

// --- Shared ---

const sum = (values: readonly number[]) => values.reduce((total, value) => total + value, 0);

/** `PartText.Duration`, as typed in a field: "1:30". */
const clock = (seconds: number) => `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

/** Digits only, from a least to a most; null for anything else, blank included. */
function whole(text: string | null, least: number, most: number): number | null {
  const value = isBlank(text) ? null : wholeNumber(typed(text));
  return value !== null && value >= least && value <= most ? value : null;
}
