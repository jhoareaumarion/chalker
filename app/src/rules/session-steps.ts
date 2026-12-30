import type { Decimal } from "./decimal";
import type { ForceTyping } from "./force-typing";
import { frenchNumber } from "./french";
import { metresChoiceOf } from "./metres";
import { partTextDuration } from "./part-text";
import { quantityCode } from "./quantity";
import { renfoPlannerIsHeldInEachHand, renfoPlannerIsLoadedHold } from "./renfo-planner";
import {
  type AmrapPart,
  type LineQuantity,
  type PartLine,
  type PartMovement,
  type PartType,
  partMovementIsMaxSet,
  partMovementOrderedQuantities,
  type Session,
  type SessionPart,
  type StrengthPart,
  sessionPartLines,
  strengthPartLiftIds,
  strengthPartSetsOf,
} from "./session";
import { PART_MOVEMENT_MAX_REST_SECONDS, PART_MOVEMENT_MIN_REST_SECONDS } from "./session-rules";
import { type StepsLoad, type StepsMovement, stepsFormModelCountOf, stepsFormModelLoadOf } from "./steps-form-model";
import { stepsStartCount } from "./steps-rules";

// Pages/Sessions/SessionSteps.cs: a saved session as the steps hold it, to correct it. Every number is a text, as typed,
// with a decimal comma. `Part.Fields`, what the form of the site posts for a part that is not touched, is left out: the
// app keeps the part itself.

/** A movement line. `n`, `seconds` and `done` are as typed. */
export interface StepsLine {
  readonly id: string;
  readonly name: string;
  readonly figure: string;
  /** What it is counted in: "reps", "cal", "m", "s", "max"; "rest" for a rest; the first of `cols` with `rows`. */
  readonly count: string;
  readonly countedIn: string;
  readonly takesReps: boolean;
  readonly machine: boolean;
  readonly n: string;
  readonly seconds: string;
  readonly load: StepsLoad | "";
  readonly value: string;
  readonly pair: boolean;
  readonly kg: string;
  readonly kgPair: boolean;
  /** What was done of it in the last round of an AMRAP. */
  readonly done: string;
  /** As many as possible is asked of it, in what `count` says. */
  readonly max: boolean;
  /** How many times the same set is done. */
  readonly series: string;
  /** What each number of a set is, "reps" or the code of a unit, when the sets are said one by one. */
  readonly cols: readonly string[] | null;
  readonly rows: readonly StepsRow[] | null;
  /** The rests of a rest line, in seconds, one per set; blank for a rest with no time. */
  readonly rests: readonly string[] | null;
  /** Whether a set of it was a warm-up: each row then has the mark. */
  readonly warmSets: boolean;
  /** The seconds of a movement of an EMOM done in turn whose sets are typed. */
  readonly slot: string | null;
  /** A loaded hold of a planned Renfo: it asks for its load alone. */
  readonly hold: boolean;
  /** The proposal holds it, or put it in place of one that it held: another one can be drawn. */
  readonly proposed?: true;
  /** Why the proposal gave it its reps and its load; `of` is what they were (`planStepsWhysOf`). */
  readonly why?: { readonly text: string; readonly of: string };
}

/** One set: a number for each of the `cols`, blank for none. `was` is what was saved. */
export interface StepsRow {
  readonly v: readonly string[];
  readonly pair: boolean;
  readonly was: readonly string[];
  readonly warm: boolean;
}

/** The lift of a block of a Force part, with the 1RM that the page gives for it. */
export interface StepsLift {
  readonly id: string;
  readonly name: string;
  readonly figure: string;
  readonly max: string;
  readonly estimated: boolean;
}

/** Sets of a lift with the same reps, % and marks. */
export interface StepsSetLine {
  readonly sets: string;
  readonly reps: string;
  readonly pct: string;
  /** The load of each of them, blank when it is not noted. Read `stepsLoadsOf`. */
  readonly load: string;
  /** One load a set, when they differ (ADR 0078): `load` is then blank. */
  readonly loads?: readonly string[];
  readonly failed: boolean;
  readonly reserve: string | null;
  readonly warm: boolean;
  /** What the page of the sets holds while they are typed. */
  readonly typing?: ForceTyping;
}

/** A block of movements, or the sets of a lift. */
export interface StepsBlock {
  readonly rounds: string;
  readonly lift: StepsLift | null;
  readonly lines: readonly (StepsLine | StepsSetLine)[];
}

export interface StepsScore {
  readonly unit: "rounds" | "reps";
  readonly rounds: string;
  readonly last: "detail" | "total";
  readonly extra: string;
  readonly total: string;
  readonly outcome: "finished" | "capped";
  readonly time: string;
  readonly missing: string;
  /** The reps done when the cap rang: the score of an older For Time. */
  readonly done: string | null;
}

export interface StepsPart {
  readonly type: PartType;
  readonly duration: string;
  /** The seconds between the sets of a Force part, when they give its duration (ADR 0078). */
  readonly setRest?: string;
  readonly times: string;
  readonly withBuyIn: boolean;
  readonly buyIn: readonly StepsLine[];
  readonly lines: readonly StepsLine[];
  readonly withCap: boolean;
  readonly cap: string;
  readonly rest: string;
  readonly given: boolean;
  readonly text: string;
  readonly blocks: readonly StepsBlock[];
  /** A Renfo made of sets, not of rounds: each movement has one row per set. */
  readonly bySets: boolean;
  /**
   * The block as it was before `bySets` was last changed, and what the change made of it: changed back at once, nothing
   * is lost.
   */
  readonly before?: { readonly block: StepsBlock; readonly made: StepsBlock };
  /** The words beside the movements, or the note of a Force part. */
  readonly words: string | null;
  /** The warm-up mark, null when the part does not offer it. */
  readonly warm: boolean | null;
  /** « Fran · Rx » for an attempt of a benchmark. */
  readonly attempt: string | null;
  /** What the part was made from or for, by name, which no page changes and each save gives back. */
  readonly marks: readonly (readonly [name: string, value: string])[];
  readonly warmSets: boolean;
  /** Whether the movements of an EMOM follow one another, each with its duration. */
  readonly turn: boolean;
  /** The seconds of an interval of an EMOM, when it is not one minute after another. */
  readonly every: string | null;
  readonly count: string;
  readonly score: StepsScore;
  /** For a part of a proposed session, not one that the athlete added. */
  readonly proposed?: StepsProposed;
}

export interface StepsProposed {
  /** What the pages gave of the part as it was proposed (`stepsShapeOf`): it is « modifié » when they give another. */
  readonly shape: string;
  /** The movements that draws took off it, which come back only once every other was drawn. */
  readonly drawn: readonly string[];
}

/** What the steps take from the rest of the app. */
export interface StepsSource {
  /** `MovementChoices.Find`: a movement by its id, null for one the athlete's catalogue no longer has. */
  readonly movement: (id: string) => StepsMovement | null;
  /** `FigurePictogram.SymbolOf`: the figure of a movement, by its name. */
  readonly figure: (movement: string) => string;
  /** The 1RM of a lift as a number the steps read, blank without one, and whether it is an estimate. */
  readonly max: (lift: StepsMovement) => { readonly max: string; readonly estimated: boolean };
  /** `partTextBenchmarkName` of an attempt of a benchmark. */
  readonly attempt: (part: SessionPart) => string | null;
  /** For the comparison with the C#: the sets of a lift whose loads differ are apart. */
  readonly asSite?: true;
}

const NO_SCORE: StepsScore = {
  unit: "rounds",
  rounds: "0",
  last: "detail",
  extra: "",
  total: "",
  outcome: "finished",
  time: "",
  missing: "",
  done: null,
};

/** What a part starts with in the steps. */
const NEW_PART: Omit<StepsPart, "type"> = {
  duration: "12",
  times: "1",
  withBuyIn: false,
  buyIn: [],
  lines: [],
  withCap: true,
  cap: "15",
  rest: "120",
  given: true,
  text: "",
  blocks: [{ rounds: "1", lift: null, lines: [] }],
  bySets: false,
  words: null,
  warm: null,
  attempt: null,
  marks: [],
  warmSets: false,
  turn: true,
  every: null,
  count: "",
  score: NO_SCORE,
};

const text = (value: number | null) => (value === null ? "" : String(value));

/** `PartForm.Number`: as an athlete would type it. */
const typed = (value: Decimal) => frenchNumber(value, "0.##");

/** Rounded down: 12:30, which could be saved once, shows as 12. */
const wholeMinutes = (seconds: number) => String(Math.trunc(seconds / 60));

/** The parts of a session; null when one of its movements is no longer in the athlete's catalogue. */
export function sessionStepsOf(session: Session, source: StepsSource): readonly StepsPart[] | null {
  const parts = session.parts
    .toSorted((a, b) => a.position - b.position)
    .map((part) => partOf(part, session.isPlanned, source));
  return allOf(parts);
}

/** The list, or null when one of them is null. */
function allOf<T>(items: readonly (T | null)[]): readonly T[] | null {
  const present = items.filter((item) => item !== null);
  return present.length === items.length ? present : null;
}

function partOf(part: SessionPart, planned: boolean, source: StepsSource): StepsPart | null {
  const own = ownOf(part, planned, source);
  if (own === null) return null;
  return {
    ...NEW_PART,
    type: part.type,
    ...own,
    words: part.type === "strength" ? part.note : part.type === "free_form" ? null : part.description,
    warm: part.isWarmup || part.type === "accessory" ? part.isWarmup : null,
    attempt: source.attempt(part),
    marks: marksOf(part),
  };
}

function marksOf(part: SessionPart): StepsPart["marks"] {
  const read = part.sourceKind === "image";
  const marks: readonly (readonly [string, string | null])[] = [
    ["SourceText", read ? part.sourceText : null],
    ["SourceType", read ? part.type : null],
    ["BenchmarkKey", part.benchmarkKey],
    ["BenchmarkVersion", part.benchmarkVersion],
    ["FirstPrSearch", part.type === "strength" && part.firstPrSearch ? "true" : null],
  ];
  return marks.flatMap(([name, value]) => (value === null ? [] : [[name, value] as const]));
}

/** What the type of the part gives. */
function ownOf(part: SessionPart, planned: boolean, source: StepsSource): Partial<StepsPart> | null {
  if (part.type === "rest") return { rest: String(part.restSeconds) };
  if (part.type === "free_form") return { text: part.description ?? "" };
  if (part.type === "strength") return forceOf(part, source);

  const written = sessionPartLines(part);
  const bySets =
    part.type === "accessory" &&
    part.blockRounds === null &&
    part.times === 1 &&
    written.some((s) => s.length > 1 || s[0].maxUnit !== undefined);
  const alone = part.type === "amrap" && written.filter(([first]) => !first.isBuyIn).length === 1;
  const lines = allOf(
    written.map((sets, i) => {
      const [first] = sets;
      const movement = source.movement(first.movementId);
      if (!movement) return null;
      const blank = blankOf(part, movement, source, doneOf(part, i));
      if (movement.isRest) {
        return { ...blank, done: "", count: "rest", n: "0", rests: sets.map((s) => text(s.restSeconds)) };
      }
      if (planned && isHold(part, sets, movement)) return holdOf(blank, sets);
      if (!bySets && sets.every((s) => !s.isWarmup && isSame(s, first))) {
        const line = lineOf(part, blank, first, alone && sets.length === 1 && !first.isBuyIn);
        if (line) return { ...line, series: String(sets.length) };
      }
      return typedOf(part, blank, sets);
    }),
  );
  if (lines === null) return null;

  const of = (keep: (set: PartMovement) => boolean) => lines.filter((_, i) => written[i] && keep(written[i][0]));
  const rounds = of((set) => !set.isBuyIn);
  const blocks = (sole: string): readonly StepsBlock[] =>
    part.blockRounds?.map((count, b) => ({
      rounds: String(count),
      lift: null,
      lines: of((set) => !set.isBuyIn && set.block === b),
    })) ?? [{ rounds: sole, lift: null, lines: rounds }];
  const times = String(part.times);

  switch (part.type) {
    case "amrap": {
      const buyIn = of((set) => set.isBuyIn);
      const duration = wholeMinutes(part.durationSeconds);
      return { duration, times, withBuyIn: buyIn.length > 0, buyIn, lines: rounds, score: scoreOf(part) };
    }
    case "emom": {
      const turn = isInTurn(part);
      const count = String(part.intervalCount);
      const every = turn && part.intervalSeconds === 60 ? null : String(part.intervalSeconds);
      const score = { ...NO_SCORE, total: text(part.totalReps) };
      return { duration: count, times, turn, every, count, lines: rounds, score };
    }
    case "for_time": {
      const { timeCapSeconds: cap, timeSeconds, repsMissing, repsAtCap } = part;
      return {
        times,
        withCap: cap !== null,
        cap: cap === null ? NEW_PART.cap : wholeMinutes(cap),
        blocks: blocks("1"),
        score: {
          ...NO_SCORE,
          outcome: part.outcome === "capped" ? "capped" : "finished",
          time: timeSeconds === null ? "" : partTextDuration(timeSeconds),
          missing: text(repsMissing),
          done: repsAtCap === null ? null : String(repsAtCap),
        },
      };
    }
    case "accessory":
      return { blocks: blocks(times), bySets };
  }
}

function forceOf(part: StrengthPart, source: StepsSource): Partial<StepsPart> | null {
  const blocks = allOf(
    strengthPartLiftIds(part).map((id): StepsBlock | null => {
      const lift = source.movement(id);
      if (!lift) return null;
      const lines: { line: StepsSetLine; loads: string[] }[] = [];
      for (const set of strengthPartSetsOf(part, id)) {
        const line = {
          sets: "1",
          reps: String(set.reps),
          pct: text(set.prescribedPercent),
          load: set.loadKg ? typed(set.loadKg) : "",
          failed: set.failed,
          reserve: set.repsInReserve === null ? null : String(set.repsInReserve),
          warm: set.isWarmup,
        };
        const last = lines.at(-1);
        if (last && isSameSet(last.line, line, source.asSite === true)) last.loads.push(line.load);
        else lines.push({ line, loads: [line.load] });
      }
      return {
        rounds: "1",
        lift: { id: lift.id, name: lift.name, figure: source.figure(lift.name), ...source.max(lift) },
        lines: lines.map(({ line, loads }) => ({
          ...line,
          sets: String(loads.length),
          ...(loads.some((load) => load !== line.load) && { load: "", loads }),
        })),
      };
    }),
  );
  if (blocks === null) return null;
  const duration = part.capSeconds === null ? "15" : wholeMinutes(part.capSeconds);
  const setRest = part.setRestSeconds === undefined ? {} : { setRest: String(part.setRestSeconds) };
  return { duration, ...setRest, blocks, warmSets: part.sets.some((s) => s.isWarmup) };
}

/** Sets by % have one load. */
const isSameSet = (a: StepsSetLine, b: StepsSetLine, asSite: boolean) =>
  a.reps === b.reps &&
  a.pct === b.pct &&
  (a.load === b.load || (a.pct === "" && !asSite)) &&
  a.failed === b.failed &&
  a.reserve === b.reserve &&
  a.warm === b.warm;

/** What the form shows as done of a line in the last round: only an AMRAP scored by movement has it. */
const doneOf = (part: SessionPart, line: number) =>
  part.type === "amrap" ? text(part.lastRoundReps?.[line] ?? null) : "";

const isInTurn = (part: SessionPart) => part.type === "emom" && part.movements.some((m) => m.intervalSeconds !== null);

const isHold = (part: SessionPart, sets: PartLine, movement: StepsMovement) =>
  part.type === "accessory" &&
  !part.isWarmup &&
  renfoPlannerIsLoadedHold(movement.name) &&
  sets[0].maxUnit === undefined &&
  sets.every((s) => s.reps === null && s.quantities.every((q) => q.unit === "kg"));

const holdOf = (blank: StepsLine, sets: PartLine): StepsLine => ({
  ...blank,
  done: "",
  count: "kg",
  cols: ["kg"],
  hold: true,
  warmSets: sets.some((s) => s.isWarmup),
  rows: sets.map((s) => {
    const [kg] = s.quantities;
    const load = [kg ? typed(kg.value) : ""];
    return { v: load, pair: kg?.pair ?? renfoPlannerIsHeldInEachHand(blank.name), was: load, warm: s.isWarmup };
  }),
});

function scoreOf(part: AmrapPart): StepsScore {
  if (part.rounds === null) return NO_SCORE;
  const rounds = String(part.rounds);
  if (part.lastRoundReps !== null) return { ...NO_SCORE, rounds };
  const extra = String(part.extraReps ?? 0);
  // Reps and no round: the score was given as a number of reps, the only one a movement in max reps has.
  if (part.rounds === 0) return { ...NO_SCORE, unit: "reps", last: "total", extra, total: extra };
  return { ...NO_SCORE, rounds, last: "total", extra };
}

function isSame(a: PartMovement, b: PartMovement): boolean {
  const others = partMovementOrderedQuantities(b);
  const own = partMovementOrderedQuantities(a);
  return (
    a.reps === b.reps &&
    own.length === others.length &&
    own.every((q, i) => {
      const other = others[i];
      return other !== undefined && q.unit === other.unit && q.value.equals(other.value) && q.pair === other.pair;
    })
  );
}

/** The sets of a movement one by one, each number in the unit it was saved in. */
function typedOf(part: SessionPart, blank: StepsLine, sets: PartLine): StepsLine {
  const renfo = part.type === "accessory";
  // A set saved with more keeps what the session form does: its first quantity, two in a Renfo or for a carry.
  const carries = metresChoiceOf(blank.name) !== null;
  const kept = (set: PartMovement) => partMovementOrderedQuantities(set).slice(0, renfo || carries ? 2 : 1);
  const isLoad = (code: string) => code === "kg" || code === "cm";
  const saved = [...new Set(sets.flatMap(kept).map((q) => quantityCode(q.unit)))];
  const units = [...saved.filter((u) => !isLoad(u)), ...saved.filter(isLoad)];
  const withReps = sets.some((s) => s.reps !== null) || units.every(isLoad);
  const cols = withReps ? ["reps", ...units] : units;
  // The load the movement takes can be given where none was; a set outside a Renfo has one quantity.
  if (units.length === 0 && blank.load !== "") cols.push(blank.load === "box" ? "cm" : "kg");
  else if (renfo && cols.length === 1 && cols[0] === "s" && blank.load !== "box") cols.push("kg");
  else if (!renfo && carries && blank.load !== "" && cols.join() === "m") cols.push("kg");

  return {
    ...blank,
    count: cols[0] ?? "reps",
    max: partMovementIsMaxSet(part, sets[0]),
    cols,
    warmSets: sets.some((s) => s.isWarmup),
    slot: isInTurn(part) ? String(sets[0].intervalSeconds ?? 60) : null,
    rows: sets.map((s) => {
      const quantities = kept(s);
      const numbers = cols.map((col) => {
        if (col === "reps") return text(s.reps);
        const quantity = quantities.find((q) => quantityCode(q.unit) === col);
        return quantity ? typed(quantity.value) : "";
      });
      return { v: numbers, pair: quantities.some((q) => q.pair), was: numbers, warm: s.isWarmup };
    }),
  };
}

/** A line as the steps make one from the movement chosen. */
function blankOf(part: SessionPart, movement: StepsMovement, source: StepsSource, done: string): StepsLine {
  const countedIn = stepsFormModelCountOf(movement);
  const renfo = part.type === "accessory";
  return {
    id: movement.id,
    name: movement.name,
    figure: source.figure(movement.name),
    count: "reps",
    countedIn,
    takesReps: countedIn === "reps",
    machine: countedIn === "cal" && !isInTurn(part) && !renfo,
    n: "10",
    seconds: renfo ? "45" : "60",
    load: stepsFormModelLoadOf(movement) ?? "",
    value: "",
    pair: false,
    kg: "",
    kgPair: false,
    done,
    max: false,
    series: "1",
    cols: null,
    rows: null,
    rests: null,
    warmSets: false,
    slot: null,
    hold: false,
  };
}

const isAmount = ({ unit }: LineQuantity) => unit === "cal" || unit === "m" || unit === "second";

/** One movement as the steps count and load it; null when they have no field for what was saved: its sets are then typed. */
function lineOf(part: SessionPart, blank: StepsLine, saved: PartMovement, alone: boolean): StepsLine | null {
  const { load } = blank;
  const turn = isInTurn(part);
  const renfo = part.type === "accessory";
  const [amount, ...moreAmounts] = saved.quantities.filter(isAmount);
  const [weight, ...moreWeights] = saved.quantities.filter((q) => !isAmount(q));
  if (moreAmounts.length > 0 || moreWeights.length > 0) return null;
  if (weight && load === "" && !renfo) return null;
  if (weight && load !== "") {
    if (weight.unit !== (load === "box" ? "cm" : "kg")) return null;
    if (weight.pair && load !== "dumbbell" && load !== "kettlebell") return null;
  }
  const loaded = { value: weight ? typed(weight.value) : "", pair: weight?.pair === true };
  const carries = !renfo && metresChoiceOf(blank.name) !== null;

  if (!turn && saved.maxUnit && saved.maxUnit !== "reps") {
    // A max of metres may have its load beside it.
    if (!alone || saved.reps !== null || amount || (weight && !(carries && saved.maxUnit === "m"))) return null;
    const n = stepsStartCount(saved.maxUnit, blank.name);
    return { ...blank, ...loaded, count: saved.maxUnit, max: true, n };
  }

  if (amount) {
    const { unit, value } = amount;
    if (saved.reps !== null || turn || value.scale > 0 || value.lessThan(1)) return null;
    const count = text(value.toInteger());
    if (unit !== "second") {
      if (weight && !(carries && unit === "m")) return null;
      return { ...blank, ...loaded, count: unit, n: count };
    }
    // Only a movement of a Renfo has both a time and a load.
    if (weight && (!renfo || weight.unit !== "kg")) return null;
    if (value.lessThan(PART_MOVEMENT_MIN_REST_SECONDS) || value.greaterThan(PART_MOVEMENT_MAX_REST_SECONDS))
      return null;
    const kg = weight ? typed(weight.value) : "";
    return { ...blank, count: "s", seconds: count, kg, kgPair: weight?.pair === true };
  }

  if (weight && load === "") return null;
  const line = { ...blank, ...loaded };
  if (turn) {
    const max = saved.maxUnit !== undefined;
    return saved.reps === null ? { ...line, count: "s", seconds: text(saved.intervalSeconds), max } : null;
  }
  if (saved.reps !== null) return { ...line, n: String(saved.reps) };
  return alone ? { ...line, max: true } : null;
}
