import { type BenchmarkCatalogue, benchmarkCatalogueFind, benchmarkFits } from "./benchmark-catalogue";
import { benchmarkCatalogueLevelFromCode } from "./benchmark-catalogue-rules";
import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { type KilogramsProblem, kilogramsParse } from "./kilograms";
import { olderFormatsConverted } from "./older-formats";
import { type QuantityUnit, quantityCode, quantityFromCode, quantityParse } from "./quantity";
import {
  type AmrapPart,
  type EmomPart,
  emomPartTotalSeconds,
  type ForTimePart,
  PART_MOVEMENT_MAX_PER_PART,
  PART_MOVEMENT_MAX_REPS,
  PART_MOVEMENT_MAX_SETS,
  type PartMovement,
  partMovementCount,
  partMovementCountedUnit,
  partMovementOrderedQuantities,
  SESSION_PART_DESCRIPTION_MAX_LENGTH,
  SESSION_PART_MAX_BLOCK_ROUNDS,
  SESSION_PART_MAX_TIMES,
  type SessionPart,
  STRENGTH_PART_MAX_SETS,
  STRENGTH_SET_MAX_REPS,
  sessionPartLines,
  type UnitValue,
} from "./session";
import {
  isBlank,
  type LineFields,
  type LineSetFields,
  lineDuration,
  newLineFields,
  newLineSetFields,
  newPartFields,
  newQuantityFields,
  type PartFields,
  type QuantityFields,
  SESSION_INPUT_MAX_COUNT,
  sessionInputRestDuration,
  typed,
  wholeNumber,
} from "./session-fields";
import {
  forTimePartCapped,
  forTimePartCappedWithRepsDone,
  forTimePartFinished,
  forTimePartUnscored,
  type NewLineSet,
  type NewStrengthSet,
  newAccessoryPart,
  newAmrapPart,
  newEmomPart,
  newFreeFormPart,
  newRestPart,
  newStrengthPart,
  PART_MOVEMENT_MAX_INTERVAL_SECONDS,
  PART_MOVEMENT_MAX_REST_SECONDS,
  PART_MOVEMENT_MIN_INTERVAL_SECONDS,
  PART_MOVEMENT_MIN_REST_SECONDS,
  SESSION_NOTES_MAX_LENGTH,
  STRENGTH_PART_NOTE_MAX_LENGTH,
  STRENGTH_SET_MAX_PERCENT,
  STRENGTH_SET_MIN_PERCENT,
  sessionPartListMovements,
  sessionPartMarkAttempt,
} from "./session-rules";
import { trim } from "./strings";

// SessionInput.cs: the rules of a session as typed. What is typed is in session-fields.ts.

/** What can be wrong with what is typed: a code, whose French text the screen picks. */
export type SessionError =
  | "dateRequired"
  | "dateInFuture"
  | "notesTooLong"
  | "descriptionRequired"
  | "typeRequired"
  | "descriptionTooLong"
  | "durationRequired"
  | "durationInvalid"
  | "durationOutOfRange"
  | "roundsInvalid"
  | "extraRepsInvalid"
  | "scoreRequired"
  | "capInvalid"
  | "capOutOfRange"
  | "outcomeRequired"
  | "cappedWithoutCap"
  | "timeRequired"
  | "timeInvalid"
  | "timeOutOfRange"
  | "timeOverCap"
  | "repsMissingRequired"
  | "repsMissingInvalid"
  | "repsAtCapInvalid"
  | "intervalLengthRequired"
  | "intervalLengthInvalid"
  | "intervalCountRequired"
  | "intervalCountInvalid"
  | "resultRequired"
  | "totalRepsInvalid"
  | "partCountInvalid"
  | "liftRequired"
  | "setCountInvalid"
  | "setRepsInvalid"
  | "setPercentInvalid"
  | "setLoadRequired"
  | "setLoadNotANumber"
  | "setLoadTooPrecise"
  | "setLoadOutOfRange"
  | "noteTooLong"
  | "movementCountInvalid"
  /** A movement read from a photo is still unknown: said by the form, never by `sessionInputValidate`. */
  | "movementUnresolved"
  | "descriptionOrMovementsRequired"
  | "movementRepsInvalid"
  | "quantityUnitRequired"
  | "quantityUnitRepeated"
  | "quantityValueRequired"
  | "quantityNotANumber"
  | "quantityTooPrecise"
  | "quantityOutOfRange"
  | "restDurationInvalid"
  | "quantityNotStandard"
  | "timesInvalid"
  | "capRequired"
  | "forceCapInvalid"
  | "forceCapOutOfRange"
  | "movementSetCountInvalid"
  | "dateInPast"
  | "lastRoundInvalid"
  | "lastRoundOverCount"
  | "lastRoundOverRound"
  | "scoreTooEarly"
  | "outcomeTooEarly"
  | "resultTooEarly"
  | "movementIntervalInvalid"
  | "minuteNotFilled"
  | "turnOverTotal"
  | "blockRoundsInvalid"
  | "partRestInvalid"
  | "onlyRests";

/** An error and the place of what is wrong, from 0; every place is null for an error of the session itself. */
export interface FormError {
  readonly part: number | null;
  readonly code: SessionError;
  /** A set of a Force part; with `line`, a set of the line after its first. */
  readonly set: number | null;
  readonly line: number | null;
  readonly quantity: number | null;
  readonly lift: number | null;
  readonly block: number | null;
}

const formError = (code: SessionError, place: Partial<FormError> = {}): FormError => ({
  part: null,
  code,
  set: null,
  line: null,
  quantity: null,
  lift: null,
  block: null,
  ...place,
});

/** The longest duration a part may have: 120:00. */
export const SESSION_INPUT_MAX_DURATION_SECONDS = 7200;

export const SESSION_INPUT_MAX_PARTS = 10;

/** The longest result of a For Time: 599:59. */
export const SESSION_INPUT_MAX_TIME_SECONDS = 35_999;

/** A session that is checked: `sessionCreate` and `sessionReplace` take it. */
export interface SessionInputValid {
  readonly performedOn: Day;
  /** "18:30:00", to the minute. */
  readonly performedAt: string;
  readonly notes: string | null;
  readonly parts: readonly SessionPart[];
  readonly planned: boolean;
  /** Null as checked: the caller adds the one that was chosen. */
  readonly rpe: number | null;
}

export type Validated =
  | { readonly value: SessionInputValid; readonly errors: readonly [] }
  | { readonly value: null; readonly errors: readonly FormError[] };

type NewId = () => string;

/** A part, or null and what is wrong with it. */
interface Checked {
  readonly part: SessionPart | null;
  readonly errors: FormError[];
}

/**
 * Checks a session as typed. `performed` and `now` are times of the athlete, with no zone: "2026-12-05T18:30", with
 * seconds or not. A plan is dated today or later, and has no score; a session done is not after `now`. With `canPlan`, a
 * time to come makes a plan.
 */
export function sessionInputValidate(
  performed: string | null,
  notes: string | null,
  parts: readonly PartFields[],
  now: string,
  planned: boolean,
  canPlan: boolean,
  benchmarks: BenchmarkCatalogue | null,
  newId: NewId,
): Validated {
  const errors: FormError[] = [];
  const at = performed === null ? null : withSeconds(performed);
  const later = at !== null && at > withSeconds(now);
  const plan = planned || (canPlan && later);

  if (at === null) errors.push(formError("dateRequired"));
  else if (!plan && later) errors.push(formError("dateInFuture"));
  else if (plan && at.slice(0, 10) < now.slice(0, 10)) errors.push(formError("dateInPast"));

  if (parts.length === 0 || parts.length > SESSION_INPUT_MAX_PARTS) errors.push(formError("partCountInvalid"));
  if (parts.length > 0 && parts.every((p) => p.type === "rest")) errors.push(formError("onlyRests"));

  const valid: SessionPart[] = [];
  for (const [i, fields] of olderFormatsConverted(parts, benchmarks).entries()) {
    const checked = checkPart(fields, plan, benchmarks, newId);
    errors.push(...checked.errors.map((e) => ({ ...e, part: i })));
    if (checked.part) valid.push(checked.part);
  }

  // The notes come after the parts on the form, and so do their errors.
  const cleaned = clean(notes);
  if (cleaned !== null && cleaned.length > SESSION_NOTES_MAX_LENGTH) errors.push(formError("notesTooLong"));

  if (errors.length > 0 || at === null) return { value: null, errors };
  const performedAt = `${at.slice(11, 16)}:00`;
  return {
    value: { performedOn: at.slice(0, 10), performedAt, notes: cleaned, parts: valid, planned: plan, rpe: null },
    errors: [],
  };
}

/** Two times then compare as texts. */
const withSeconds = (time: string) => (time.length === 16 ? `${time}:00` : time);

function checkPart(fields: PartFields, plan: boolean, benchmarks: BenchmarkCatalogue | null, newId: NewId): Checked {
  const { type } = fields;
  if (type === null) return { part: null, errors: [formError("typeRequired")] };

  const wod = type === "amrap" || type === "for_time" || type === "emom" || type === "accessory";
  const { lines, buyIn, blocks } = arranged(fields, wod);
  // Rest lines alone do not describe a WOD, nor does a buy-in.
  const hasLines = lines.slice(buyIn).some((l) => !l.isRest);
  let { part, errors } = checkFields(
    type === "amrap" ? { ...fields, movements: lines } : fields,
    hasLines,
    plan,
    newId,
  );

  // A score is a result, which a plan has not yet: refused rather than dropped.
  const early = plan ? typedTooEarly(fields) : null;
  if (early) {
    errors.push(formError(early));
    part = null;
  }

  // The rounds of the one block of a Renfo, saved as its count.
  let sole: number | null = null;
  if (wod) {
    if (lines.length > PART_MOVEMENT_MAX_PER_PART) errors.push(formError("movementCountInvalid"));
    const listed = lines.map((line, l) => ({
      movementId: line.movementId,
      sets: checkSets(line, l, errors),
      // A rest is never in max.
      maxUnit: line.isRest ? undefined : line.maxUnit,
    }));
    const total = part?.type === "emom" ? emomPartTotalSeconds(part) : null;
    const intervals = type === "emom" ? checkIntervals(lines, total, errors) : null;
    // A For Time of words only can be in rounds too: one block, with no line.
    const inWords = type === "for_time" && fields.blockRounds?.length === 1 && lines.length === 0;
    const rounds =
      blocks.length > 0 || inWords ? checkBlocks(fields.blockRounds ?? [], blocks, errors, type) : NO_BLOCK;
    if (errors.length > 0) part = null;
    else if (part) {
      part = sessionPartListMovements(part, listed, buyIn, intervals, rounds.rounds, rounds.blocks, newId);
      sole = rounds.times;
    }
  }

  // Every type but Free-form and a rest is done 1 to 10 times; blank is once. Its error comes first, as its field.
  const counted = type !== "free_form" && type !== "rest";
  if (counted) {
    const times = timesOf(fields, part, sole);
    if (times === null) {
      errors = [formError("timesInvalid"), ...errors];
      part = null;
    } else if (part) part = { ...part, times };
  }

  return { part: part && withMarks(part, fields, counted, benchmarks), errors };
}

/** The lines in the order they are saved in: those of the buy-in first, or block by block. */
function arranged(fields: PartFields, wod: boolean): { lines: readonly LineFields[]; buyIn: number; blocks: number[] } {
  const lines = wod ? (fields.movements ?? []) : [];
  if (fields.type === "amrap") {
    const buyIn = lines.filter((l) => l.buyIn);
    return { lines: [...buyIn, ...lines.filter((l) => !l.buyIn)], buyIn: buyIn.length, blocks: [] };
  }
  const count = fields.blockRounds?.length ?? 0;
  if ((fields.type !== "for_time" && fields.type !== "accessory") || count === 0)
    return { lines, buyIn: 0, blocks: [] };
  const blockOf = (line: LineFields) => Math.max(0, Math.min(line.block, count - 1));
  const sorted = lines.toSorted((a, b) => blockOf(a) - blockOf(b));
  return { lines: sorted, buyIn: 0, blocks: sorted.map(blockOf) };
}

/** The times a part is done; null when they are refused. */
function timesOf(fields: PartFields, part: SessionPart | null, sole: number | null): number | null {
  if (sole !== null) return sole;
  const text = typed(fields.times);
  // A part made of blocks is done once: its rounds are those of its blocks.
  if (text === "" || part?.blockRounds) return 1;
  return wholeBetween(text, 1, SESSION_PART_MAX_TIMES);
}

/** The warm-up flag, the text of the photo and the benchmark: a type changed since, or a key now unknown, drops the last. */
function withMarks(
  part: SessionPart,
  fields: PartFields,
  counted: boolean,
  benchmarks: BenchmarkCatalogue | null,
): SessionPart {
  const read = sourceText(fields.sourceText);
  const marked: SessionPart = {
    ...part,
    isWarmup: fields.warmup && counted,
    sourceKind: read === null ? "manual" : "image",
    sourceText: read,
  };
  const benchmark = benchmarks && benchmarkCatalogueFind(benchmarks, fields.benchmarkKey);
  const level = benchmarkCatalogueLevelFromCode(fields.benchmarkVersion);
  return benchmark && level && benchmarkFits(benchmark, marked)
    ? sessionPartMarkAttempt(marked, benchmark, level)
    : marked;
}

const NO_BLOCK = { rounds: null, blocks: null, times: null };

/**
 * The rounds of the blocks that have a line, and the block of each line among them: a block without a line is dropped. One
 * block of one round is a part without blocks. So is the one block of a Renfo, whose rounds are then its `times`.
 */
function checkBlocks(
  rounds: readonly (string | null)[],
  blocks: readonly number[],
  errors: FormError[],
  type: SessionPart["type"],
): { rounds: readonly number[] | null; blocks: readonly number[] | null; times: number | null } {
  const kept = blocks.length === 0 ? [0] : [...new Set(blocks)];
  const given = kept.map((block) => {
    const count = wholeBetween(typed(rounds[block]), 1, SESSION_PART_MAX_BLOCK_ROUNDS);
    if (count === null) errors.push(formError("blockRoundsInvalid", { block }));
    return count ?? 0;
  });
  const [first = 0, ...others] = given;
  if (errors.length > 0) return NO_BLOCK;
  if (others.length === 0 && type === "accessory" && first <= SESSION_PART_MAX_TIMES)
    return { ...NO_BLOCK, times: first };
  if (others.length === 0 && first === 1) return NO_BLOCK;
  return { rounds: given, blocks: blocks.map((block) => kept.indexOf(block)), times: null };
}

/**
 * The durations of the lines of an EMOM done in turn, null on a rest, which has its own; null for the whole when no line
 * has one. A line without one lasts a minute. The lines fill whole minutes, and the EMOM is one turn at least.
 */
function checkIntervals(
  lines: readonly LineFields[],
  totalSeconds: number | null,
  errors: FormError[],
): readonly (number | null)[] | null {
  if (lines.every((l) => l.isRest || isBlank(l.interval))) return null;
  const seconds = lines.map(
    (l) =>
      (l.isRest
        ? sessionInputRestDuration(l.reps)
        : lineDuration(l.interval, PART_MOVEMENT_MIN_INTERVAL_SECONDS, PART_MOVEMENT_MAX_INTERVAL_SECONDS)) ?? 60,
  );
  if (seconds.includes(0)) {
    // A rest out of its bounds already has its error.
    for (const [l, line] of lines.entries()) {
      if (seconds[l] === 0 && !line.isRest) errors.push(formError("movementIntervalInvalid", { line: l }));
    }
  } else if (!fillMinutes(seconds)) errors.push(formError("minuteNotFilled"));
  else if (totalSeconds !== null && sum(seconds) > totalSeconds) errors.push(formError("turnOverTotal"));
  return lines.map((line, l) => (line.isRest ? null : (seconds[l] ?? null)));
}

/** Whether movements done in turn fill whole minutes: one shorter than a minute shares it with its neighbours. */
function fillMinutes(seconds: readonly number[]): boolean {
  let into = 0;
  for (const length of seconds) {
    // Nothing that starts within a minute goes past its end.
    if (into > 0 && into + length > 60) return false;
    into = (into + length) % 60;
  }
  return into === 0;
}

/** The sets of a line. The errors of those after the first say which. */
function checkSets(line: LineFields, l: number, errors: FormError[]): NewLineSet[] {
  const sets = allSets(line);
  if (sets.length > PART_MOVEMENT_MAX_SETS) errors.push(formError("movementSetCountInvalid", { line: l }));
  return sets.map((fields, s) => {
    const place = { line: l, set: s === 0 ? null : s };
    return line.isRest ? checkRestSet(fields, place, errors) : checkLineSet(fields, place, errors);
  });
}

const allSets = (line: LineFields): readonly LineSetFields[] => [
  newLineSetFields(line.reps, line.quantities, line.warmup),
  ...(line.moreSets ?? []),
];

/** A set of a rest line: its optional duration, typed in its reps. Anything else is ignored. */
function checkRestSet(fields: LineSetFields, place: Partial<FormError>, errors: FormError[]): NewLineSet {
  const rest = sessionInputRestDuration(fields.reps);
  if (rest === 0) errors.push(formError("restDurationInvalid", place));
  return { reps: null, quantities: [], warmup: false, restSeconds: rest };
}

function checkLineSet(fields: LineSetFields, place: Partial<FormError>, errors: FormError[]): NewLineSet {
  const text = typed(fields.reps);
  const reps = text === "" ? null : wholeBetween(text, 1, PART_MOVEMENT_MAX_REPS);
  if (text !== "" && reps === null) errors.push(formError("movementRepsInvalid", place));
  const quantities = checkQuantities(fields.quantities ?? [], place, errors);
  return { reps, quantities, warmup: fields.warmup, restSeconds: null };
}

const QUANTITY_ERRORS: Record<KilogramsProblem, SessionError> = {
  notANumber: "quantityNotANumber",
  tooPrecise: "quantityTooPrecise",
  outOfRange: "quantityOutOfRange",
};

/** The quantities of a set: each has a unit, once in the set, and a value. */
function checkQuantities(
  fields: readonly QuantityFields[],
  place: Partial<FormError>,
  errors: FormError[],
): NewLineSet["quantities"] {
  const valid: { unit: QuantityUnit; value: Decimal; pair: boolean }[] = [];
  const seen = new Set<QuantityUnit>();
  for (const [quantity, field] of fields.entries()) {
    const fail = (code: SessionError) => errors.push(formError(code, { ...place, quantity }));
    let unit = quantityFromCode(field.unit);
    if (unit === null) fail("quantityUnitRequired");
    else if (seen.has(unit)) {
      fail("quantityUnitRepeated");
      unit = null;
    } else seen.add(unit);

    const text = typed(field.value);
    if (text === "") {
      fail("quantityValueRequired");
      continue;
    }
    const { value, problem } = quantityParse(text, unit ?? "m");
    if (problem) fail(QUANTITY_ERRORS[problem]);
    else if (field.allowed && !field.allowed.some((a) => a.equals(value))) fail("quantityNotStandard");
    else if (unit) valid.push({ unit, value, pair: field.pair });
  }
  return valid;
}

/** The fields of a part, its lines left aside; the errors come in the order of the fields on the form. */
function checkFields(fields: PartFields, hasLines: boolean, unscored: boolean, newId: NewId): Checked {
  switch (fields.type) {
    case "strength":
      return checkStrength(fields, newId);
    case "amrap":
      return checkAmrap(fields, hasLines, unscored, newId);
    case "for_time":
      return checkForTime(fields, hasLines, unscored, newId);
    case "emom":
      return checkEmom(fields, hasLines, unscored, newId);
    case "accessory": {
      const errors: FormError[] = [];
      const text = wodText(fields.description, hasLines, errors);
      return made(errors, () => newAccessoryPart(text, newId));
    }
    case "rest": {
      const seconds = sessionInputRestDuration(fields.rest);
      return seconds ? made([], () => newRestPart(seconds, newId)) : made([formError("partRestInvalid")], () => null);
    }
    default: {
      const errors: FormError[] = [];
      const text = clean(fields.description);
      if (text === null) errors.push(formError("descriptionRequired"));
      else if (text.length > SESSION_PART_DESCRIPTION_MAX_LENGTH) errors.push(formError("descriptionTooLong"));
      return made(errors, () => newFreeFormPart(text ?? "", newId));
    }
  }
}

/** The part, when nothing is wrong. */
const made = (errors: FormError[], part: () => SessionPart | null): Checked => ({
  part: errors.length === 0 ? part() : null,
  errors,
});

const LOAD_ERRORS: Record<KilogramsProblem, SessionError> = {
  notANumber: "setLoadNotANumber",
  tooPrecise: "setLoadTooPrecise",
  outOfRange: "setLoadOutOfRange",
};

/** Force: a cap, one lift or more, each with a set at least, 20 sets in all, and an optional note. */
function checkStrength(fields: PartFields, newId: NewId): Checked {
  const errors: FormError[] = [];
  const given = fields.setRestSeconds;
  const rest =
    given === undefined
      ? null
      : wholeBetween(typed(given), PART_MOVEMENT_MIN_REST_SECONDS, PART_MOVEMENT_MAX_REST_SECONDS);
  if (given !== undefined && rest === null) errors.push(formError("forceCapInvalid"));
  // Timed by its rests, it lasts what its sets make of them.
  const cap =
    given === undefined
      ? duration(fields.capMinutes, fields.capSeconds, SESSION_INPUT_MAX_DURATION_SECONDS, errors, {
          missing: "capRequired",
          invalid: "forceCapInvalid",
          outOfRange: "forceCapOutOfRange",
        })
      : null;

  const lifts = fields.lifts?.length ? fields.lifts : [null];
  const sets = fields.sets ?? [];
  for (const [lift, id] of lifts.entries()) if (id === null) errors.push(formError("liftRequired", { lift }));
  if (
    sets.length === 0 ||
    sets.length > STRENGTH_PART_MAX_SETS ||
    lifts.some((_, lift) => !sets.some((s) => s.lift === lift))
  ) {
    errors.push(formError("setCountInvalid"));
  }

  const valid: NewStrengthSet[] = [];
  for (const [i, set] of sets.entries()) {
    const fail = (code: SessionError) => errors.push(formError(code, { set: i }));
    const reps = wholeBetween(typed(set.reps), 1, STRENGTH_SET_MAX_REPS);
    if (reps === null) fail("setRepsInvalid");
    // The % may be left out.
    const percent = wholeBetween(typed(set.percent), STRENGTH_SET_MIN_PERCENT, STRENGTH_SET_MAX_PERCENT);
    if (percent === null && !isBlank(set.percent)) fail("setPercentInvalid");
    const text = typed(set.load);
    const load = kilogramsParse(text, true);
    const isUnknown = text === "" && set.loadOptional === true;
    if (isUnknown) {
      // The set is done, and its load is not noted.
    } else if (text === "") fail("setLoadRequired");
    else if (load.problem) fail(LOAD_ERRORS[load.problem]);

    const liftId = lifts[set.lift];
    if (reps === null || liftId == null) continue;
    const { warmup, failed, repsInReserve } = set;
    valid.push({
      liftId,
      reps,
      loadKg: isUnknown ? null : load.value,
      warmup,
      failed,
      // One that is not among the choices is none.
      repsInReserve: repsInReserve !== null && repsInReserve <= 5 ? repsInReserve : null,
      prescribedPercent: percent,
    });
  }

  const note = clean(fields.note);
  if (note !== null && note.length > STRENGTH_PART_NOTE_MAX_LENGTH) errors.push(formError("noteTooLong"));
  return made(errors, () => newStrengthPart(valid, cap ?? 0, note, fields.firstPrSearch, newId, rest));
}

/**
 * The error of a score typed in a part of a plan, or null. The 0 that the fields of an AMRAP start with is none, nor is
 * the result of an EMOM equal to the sum of its sets.
 */
function typedTooEarly(fields: PartFields): SessionError | null {
  const isCounted = (text: string | null) => typed(text).replace(/^0+/, "") !== "";
  switch (fields.type) {
    case "amrap":
      return [fields.rounds, fields.extraReps, ...(fields.movements ?? []).map((l) => l.lastRound)].some(isCounted)
        ? "scoreTooEarly"
        : null;
    case "for_time":
      return [fields.timeMinutes, fields.timeSeconds, fields.repsMissing, fields.repsAtCap].every(isBlank)
        ? null
        : "outcomeTooEarly";
    case "emom": {
      const total = typed(fields.totalReps);
      const asSummed = isBlank(fields.benchmarkKey) && total === String(sessionInputSumOfSets(fields));
      return total === "" || asSummed ? null : "resultTooEarly";
    }
    default:
      return null;
  }
}

/**
 * AMRAP: the duration, the workout, then the complete rounds and the last one. When a line counts something the last round
 * is told movement by movement, each from 0 to what its line counts, blank as 0. Without such a line, without `fullRound`,
 * or told as one total, the extra reps are those typed.
 */
function checkAmrap(fields: PartFields, hasLines: boolean, unscored: boolean, newId: NewId): Checked {
  const errors: FormError[] = [];
  const seconds = duration(fields.durationMinutes, fields.durationSeconds, SESSION_INPUT_MAX_DURATION_SECONDS, errors, {
    missing: "durationRequired",
    invalid: "durationInvalid",
    outOfRange: "durationOutOfRange",
  });
  const description = wodText(fields.description, hasLines, errors);
  const amrap = (rounds: number | null, extraReps: number | null, lastRound: readonly number[] | null) =>
    made(errors, () => newAmrapPart(description, seconds ?? 0, rounds, extraReps, lastRound, newId));
  if (unscored) return amrap(null, null, null);

  const lines = fields.movements ?? [];
  const inRound = sessionInputRoundCounts(lines);
  const rounds = inRound.rounds ?? count(fields.rounds, "roundsInvalid", errors);
  let extraReps: number | null = 0;
  let lastRound: number[] | null = null;
  let wrongTile = false;
  if (fields.fullRound === null || inRound.counts.every((c) => c === 0)) {
    extraReps = count(fields.extraReps, "extraRepsInvalid", errors);
    // Without a complete round, the total is the score itself, of any size.
    const round = sum(inRound.counts);
    const over = extraReps !== null && round > 0 && extraReps >= round;
    if (fields.totalRound && rounds !== null && rounds > 0 && over) errors.push(formError("lastRoundOverRound"));
  } else if (!fields.fullRound) {
    lastRound = lines.map((line, l) => {
      const most = inRound.counts[l] ?? 0;
      if (most === 0) return 0;
      const done = wholeNumber(typed(line.lastRound));
      if (done !== null && done <= most) return done;
      errors.push(formError(done === null ? "lastRoundInvalid" : "lastRoundOverCount", { line: l }));
      wrongTile = true;
      return 0;
    });
    extraReps = sum(lastRound);
    if (extraReps > SESSION_INPUT_MAX_COUNT) errors.push(formError("extraRepsInvalid"));
  }

  if (rounds === 0 && extraReps === 0 && !wrongTile) errors.push(formError("scoreRequired"));
  return amrap(rounds, extraReps, lastRound);
}

/** For Time: an optional cap, the workout, then the fields of the outcome chosen, and only those. */
function checkForTime(fields: PartFields, hasLines: boolean, unscored: boolean, newId: NewId): Checked {
  const errors: FormError[] = [];
  const cap = duration(fields.capMinutes, fields.capSeconds, SESSION_INPUT_MAX_DURATION_SECONDS, errors, {
    missing: null,
    invalid: "capInvalid",
    outOfRange: "capOutOfRange",
  });
  const capValid = errors.length === 0;
  const description = wodText(fields.description, hasLines, errors);
  if (unscored) return made(errors, () => forTimePartUnscored(description, cap, newId));

  if (fields.outcome === "finished") {
    const time = duration(fields.timeMinutes, fields.timeSeconds, SESSION_INPUT_MAX_TIME_SECONDS, errors, {
      missing: "timeRequired",
      invalid: "timeInvalid",
      outOfRange: "timeOutOfRange",
    });
    if (time !== null && cap !== null && time > cap) errors.push(formError("timeOverCap"));
    return made(errors, () => forTimePartFinished(description, cap, time ?? 0, newId));
  }
  if (fields.outcome === null) return made([...errors, formError("outcomeRequired")], () => null);

  if (cap === null && capValid) errors.push(formError("cappedWithoutCap"));
  if (isBlank(fields.repsMissing) && !isBlank(fields.repsAtCap)) {
    const done = count(fields.repsAtCap, "repsAtCapInvalid", errors);
    return made(errors, () => forTimePartCappedWithRepsDone(description, cap ?? 0, done ?? 0, newId));
  }
  const missing = bounded(
    fields.repsMissing,
    1,
    SESSION_INPUT_MAX_COUNT,
    "repsMissingRequired",
    "repsMissingInvalid",
    errors,
  );
  return made(errors, () => forTimePartCapped(description, cap ?? 0, missing ?? 0, newId));
}

/** EMOM: the length and the number of its intervals, the workout, then a number of reps: blank, the sum of its sets. */
function checkEmom(fields: PartFields, hasLines: boolean, unscored: boolean, newId: NewId): Checked {
  const errors: FormError[] = [];
  const length = bounded(fields.intervalSeconds, 10, 600, "intervalLengthRequired", "intervalLengthInvalid", errors);
  const intervals = bounded(fields.intervalCount, 1, 120, "intervalCountRequired", "intervalCountInvalid", errors);
  const description = wodText(fields.description, hasLines, errors);
  const emom = (total: number | null) =>
    made(errors, () => newEmomPart(description, length ?? 0, intervals ?? 0, total, newId));
  if (unscored) return emom(null);

  if (!isBlank(fields.totalReps)) {
    const total = bounded(fields.totalReps, 1, SESSION_INPUT_MAX_COUNT, "totalRepsInvalid", "totalRepsInvalid", errors);
    return emom(total);
  }
  // The lines of a benchmark describe one interval, so their sum is not the result.
  const total = isBlank(fields.benchmarkKey) ? sessionInputSumOfSets(fields) : 0;
  if (total === 0) errors.push(formError("resultRequired"));
  else if (total > SESSION_INPUT_MAX_COUNT) errors.push(formError("totalRepsInvalid"));
  return emom(total);
}

// --- What the sets count ---

/** The most an `int` of C# holds. */
const INT_MAX = 2_147_483_647;

const sum = (values: readonly number[]) => values.reduce((total, value) => total + value, 0);

/** What a line counts in one round: the sum of its sets, 0 for a rest. A value that is wrong counts nothing. */
export const sessionInputLineCount = (line: LineFields): number => Math.min(sum(sessionInputSetCounts(line)), INT_MAX);

/** What each set of a line counts, without those that count nothing; none for a rest nor for a buy-in. */
export const sessionInputSetCounts = (line: LineFields): readonly number[] =>
  line.isRest || line.buyIn
    ? []
    : allSets(line)
        .map((set) => partMovementCount(setReps(set), setQuantities(set)))
        .filter((c) => c > 0);

/** The rounds that the lines of an AMRAP make, and what each counts in a round. */
export interface RoundCounts {
  /** Null when the rounds are typed. */
  readonly rounds: number | null;
  readonly counts: readonly number[];
}

/** `sessionInputRoundCountsOf` the lines of a form. */
export const sessionInputRoundCounts = (lines: readonly LineFields[]): RoundCounts =>
  sessionInputRoundCountsOf(lines.map(sessionInputSetCounts));

/**
 * One set of each movement is one round: when every line that counts something has two sets or more, the rounds are the
 * fewest sets among them, and a line counts its last set. Otherwise the rounds are typed, and a line counts all its sets.
 */
export function sessionInputRoundCountsOf(sets: readonly (readonly number[])[]): RoundCounts {
  const counting = sets.filter((s) => s.length > 0);
  if (counting.length > 0 && counting.every((s) => s.length >= 2)) {
    return { rounds: Math.min(...counting.map((s) => s.length)), counts: sets.map((s) => s.at(-1) ?? 0) };
  }
  return { rounds: null, counts: sets.map((s) => Math.min(sum(s), INT_MAX)) };
}

/** The unit a line is counted in, that of its first set; null when it counts reps. */
export const sessionInputLineUnit = (line: LineFields): QuantityUnit | null =>
  partMovementCountedUnit(setQuantities(newLineSetFields(line.reps, line.quantities)));

/** Extra reps spread over the lines of a last round in order, each up to its count; null when they are over a round. */
export function sessionInputSpread(extraReps: number, counts: readonly number[]): readonly number[] | null {
  if (extraReps < 0 || extraReps > sum(counts)) return null;
  let left = extraReps;
  return counts.map((most) => {
    const done = Math.min(left, most);
    left -= done;
    return done;
  });
}

/** What the sets of the lines count, times the times the part is done: the result an EMOM starts with. */
export function sessionInputSumOfSets(fields: PartFields): number {
  const times = wholeBetween(typed(fields.times), 1, SESSION_PART_MAX_TIMES) ?? 1;
  return Math.min(sum((fields.movements ?? []).map(sessionInputLineCount)) * times, INT_MAX);
}

const setReps = (set: LineSetFields) => wholeBetween(typed(set.reps), 1, PART_MOVEMENT_MAX_REPS);

const setQuantities = (set: LineSetFields): readonly UnitValue[] =>
  (set.quantities ?? []).flatMap((q) => {
    const unit = quantityFromCode(q.unit);
    const text = typed(q.value);
    if (unit === null || text === "") return [];
    const { value, problem } = quantityParse(text, unit);
    return problem ? [] : [{ unit, value }];
  });

// --- The score of a part of a plan ---

/** The fields of a planned AMRAP, For Time or EMOM as a form gives them, with no score. */
export function sessionInputPlannedFields(planned: AmrapPart | ForTimePart | EmomPart): PartFields {
  const seconds = planned.type === "amrap" ? planned.durationSeconds : null;
  const cap = planned.type === "for_time" ? planned.timeCapSeconds : null;
  const quantities = (set: PartMovement) =>
    partMovementOrderedQuantities(set).map((q) =>
      newQuantityFields(quantityCode(q.unit), q.value.round(2, "awayFromZero").toString(), q.pair),
    );
  return newPartFields(planned.type, {
    description: planned.description,
    durationMinutes: whole(seconds, 60),
    durationSeconds: rest(seconds, 60),
    capMinutes: whole(cap, 60),
    capSeconds: rest(cap, 60),
    intervalSeconds: planned.type === "emom" ? String(planned.intervalSeconds) : null,
    intervalCount: planned.type === "emom" ? String(planned.intervalCount) : null,
    movements: sessionPartLines(planned).map(([first, ...others]) =>
      newLineFields(first.movementId, {
        reps: text(first.reps),
        quantities: quantities(first),
        isRest: first.restSeconds !== null,
        moreSets: others.map((set) => newLineSetFields(text(set.reps), quantities(set))),
        buyIn: first.isBuyIn,
        block: first.block,
        ...(first.maxUnit && { maxUnit: first.maxUnit }),
      }),
    ),
    times: String(planned.times),
    benchmarkKey: planned.benchmarkKey,
    blockRounds: planned.blockRounds?.map(String) ?? null,
  });
}

const text = (value: number | null) => (value === null ? null : String(value));

const whole = (value: number | null, by: number) => (value === null ? null : String(Math.trunc(value / by)));

const rest = (value: number | null, by: number) => (value === null ? null : String(value % by));

/**
 * Checks the score of a planned part done in a run. `score` gives the fields of the score, and the last round of each line
 * in its `movements`; everything else is the part as planned. Gives a part of the same type that has the score.
 */
export function sessionInputScore(
  planned: AmrapPart | ForTimePart | EmomPart,
  score: PartFields,
  newId: NewId,
): { readonly scored: SessionPart | null; readonly errors: readonly FormError[] } {
  const plan = sessionInputPlannedFields(planned);
  const movements = (plan.movements ?? []).map((line, l) => ({
    ...line,
    lastRound: score.movements?.[l]?.lastRound ?? null,
  }));
  const { rounds, extraReps, fullRound, outcome, timeMinutes, timeSeconds, repsMissing, repsAtCap, totalReps } = score;
  const { part, errors } = checkFields(
    {
      ...plan,
      rounds,
      extraReps,
      fullRound,
      outcome,
      timeMinutes,
      timeSeconds,
      repsMissing,
      repsAtCap,
      totalReps,
      movements,
    },
    movements.some((l) => !l.isRest && !l.buyIn),
    false,
    newId,
  );
  return { scored: part, errors };
}

// --- The fields ---

/** Digits only, from a least to a most; null for anything else, blank included. */
function wholeBetween(text: string, least: number, most: number): number | null {
  const value = text === "" ? null : wholeNumber(text);
  return value !== null && value >= least && value <= most ? value : null;
}

/** A required whole number. */
function bounded(
  text: string | null,
  least: number,
  most: number,
  missing: SessionError,
  invalid: SessionError,
  errors: FormError[],
): number | null {
  const value = wholeBetween(typed(text), least, most);
  if (value === null) errors.push(formError(isBlank(text) ? missing : invalid));
  return value;
}

/** A whole number from 0; blank is 0. */
function count(text: string | null, invalid: SessionError, errors: FormError[]): number | null {
  const value = wholeNumber(typed(text));
  if (value === null) errors.push(formError(invalid));
  return value;
}

/** A duration typed as minutes and seconds, one of them blank as 0. Without a code for a missing one, it is optional. */
function duration(
  minutes: string | null,
  seconds: string | null,
  most: number,
  errors: FormError[],
  codes: { readonly missing: SessionError | null; readonly invalid: SessionError; readonly outOfRange: SessionError },
): number | null {
  if (isBlank(minutes) && isBlank(seconds)) {
    if (codes.missing) errors.push(formError(codes.missing));
    return null;
  }
  const [m, s] = [wholeNumber(typed(minutes)), wholeNumber(typed(seconds))];
  if (m === null || s === null || s > 59) {
    errors.push(formError(codes.invalid));
    return null;
  }
  const total = m * 60 + s;
  if (total >= 1 && total <= most) return total;
  errors.push(formError(codes.outOfRange));
  return null;
}

/** The text of a WOD: optional when it has lines. */
function wodText(text: string | null, hasLines: boolean, errors: FormError[]): string | null {
  const description = clean(text);
  if (description === null && !hasLines) errors.push(formError("descriptionOrMovementsRequired"));
  else if (description !== null && description.length > SESSION_PART_DESCRIPTION_MAX_LENGTH) {
    errors.push(formError("descriptionTooLong"));
  }
  return description;
}

/** The text a part was read from; null when it is blank or too long, which leaves the part manual. */
function sourceText(text: string | null): string | null {
  const read = text?.replaceAll("\r\n", "\n") ?? null;
  return read === null || isBlank(read) || read.length > SESSION_PART_DESCRIPTION_MAX_LENGTH ? null : read;
}

/** Line breaks as LF, without the spaces around; null when blank. */
const clean = (text: string | null) => trim((text ?? "").replaceAll("\r\n", "\n").replaceAll("\r", "\n")) || null;
