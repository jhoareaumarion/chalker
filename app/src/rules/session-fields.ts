import type { Decimal } from "./decimal";
import type { ForTimeOutcome, MaxUnit, PartType } from "./session";
import { PART_MOVEMENT_MAX_REST_SECONDS, PART_MOVEMENT_MIN_REST_SECONDS } from "./session-rules";
import { trim } from "./strings";

// SessionInput.cs: a session as typed, before it is checked, and the numbers read in it. Apart from session-input.ts, as
// older-formats.ts reads them too.

/**
 * A movement line as typed. `reps` and `quantities` are those of its first set, `moreSets` the others. On a rest line the
 * `reps` of each set hold its duration, "1:00" or "1".
 */
export interface LineFields {
  readonly movementId: string;
  readonly reps: string | null;
  readonly quantities: readonly QuantityFields[] | null;
  readonly isRest: boolean;
  readonly moreSets: readonly LineSetFields[] | null;
  readonly warmup: boolean;
  /** What was done of the line in the last round of an AMRAP. */
  readonly lastRound: string | null;
  /** Done once before the rounds of an AMRAP. */
  readonly buyIn: boolean;
  /** How long the line lasts in an EMOM done in turn: "0:30" or "1". */
  readonly interval: string | null;
  /** Its block among `blockRounds`, from 0. */
  readonly block: number;
  /** As many as possible is asked of it, in this unit. */
  readonly maxUnit?: MaxUnit | undefined;
}

export interface LineSetFields {
  readonly reps: string | null;
  readonly quantities: readonly QuantityFields[] | null;
  readonly warmup: boolean;
}

export interface QuantityFields {
  /** The code of a unit. */
  readonly unit: string | null;
  readonly value: string | null;
  readonly pair: boolean;
  /** The only values a standard quantity takes; null when the value is typed. */
  readonly allowed: readonly Decimal[] | null;
}

/** A set of a Force part as typed. */
export interface SetFields {
  readonly reps: string | null;
  readonly load: string | null;
  /** The index of its lift among those of the part. */
  readonly lift: number;
  readonly warmup: boolean;
  readonly failed: boolean;
  readonly repsInReserve: number | null;
  readonly percent: string | null;
  /** Its load may be blank, for one that is not noted (ADR 0078). Of the app only: the site refuses it. */
  readonly loadOptional?: true;
}

/** A part as typed. Only the fields of its type are read. */
export interface PartFields {
  /** Null for a part whose type is not chosen yet, which is refused. */
  readonly type: PartType | null;
  readonly description: string | null;
  readonly durationMinutes: string | null;
  readonly durationSeconds: string | null;
  readonly rounds: string | null;
  readonly extraReps: string | null;
  readonly capMinutes: string | null;
  readonly capSeconds: string | null;
  readonly outcome: ForTimeOutcome | null;
  readonly timeMinutes: string | null;
  readonly timeSeconds: string | null;
  /** The reps done when the cap rang: only for a score saved so. */
  readonly repsAtCap: string | null;
  readonly intervalSeconds: string | null;
  readonly intervalCount: string | null;
  readonly lifts: readonly (string | null)[] | null;
  readonly sets: readonly SetFields[] | null;
  /** The seconds between the sets of a Force part, in place of its duration (ADR 0078). Of the app only. */
  readonly setRestSeconds?: string;
  readonly note: string | null;
  readonly movements: readonly LineFields[] | null;
  readonly times: string | null;
  readonly warmup: boolean;
  /** The text of the whiteboard the part was read from. */
  readonly sourceText: string | null;
  readonly totalReps: string | null;
  /** Whether the last round of an AMRAP is complete; null when it is not told movement by movement. */
  readonly fullRound: boolean | null;
  readonly firstPrSearch: boolean;
  readonly benchmarkKey: string | null;
  readonly benchmarkVersion: string | null;
  /** The extra reps are one total, less than a round. */
  readonly totalRound: boolean;
  /** The reps left when the cap rang. */
  readonly repsMissing: string | null;
  /** The rounds of each block of a For Time or a Renfo. */
  readonly blockRounds: readonly (string | null)[] | null;
  /** The duration of a rest between two parts: "2:00" or "2". */
  readonly rest: string | null;
}

export const newLineFields = (movementId: string, more: Partial<LineFields> = {}): LineFields => ({
  movementId,
  reps: null,
  quantities: null,
  isRest: false,
  moreSets: null,
  warmup: false,
  lastRound: null,
  buyIn: false,
  interval: null,
  block: 0,
  ...more,
});

export const newLineSetFields = (
  reps: string | null = null,
  quantities: readonly QuantityFields[] | null = null,
  warmup = false,
): LineSetFields => ({ reps, quantities, warmup });

export const newQuantityFields = (
  unit: string | null,
  value: string | null,
  pair = false,
  allowed: readonly Decimal[] | null = null,
): QuantityFields => ({ unit, value, pair, allowed });

export const newSetFields = (reps: string | null, load: string | null, more: Partial<SetFields> = {}): SetFields => ({
  reps,
  load,
  lift: 0,
  warmup: false,
  failed: false,
  repsInReserve: null,
  percent: null,
  ...more,
});

export const newPartFields = (type: PartType | null, more: Partial<PartFields> = {}): PartFields => ({
  type,
  description: null,
  durationMinutes: null,
  durationSeconds: null,
  rounds: null,
  extraReps: null,
  capMinutes: null,
  capSeconds: null,
  outcome: null,
  timeMinutes: null,
  timeSeconds: null,
  repsAtCap: null,
  intervalSeconds: null,
  intervalCount: null,
  lifts: null,
  sets: null,
  note: null,
  movements: null,
  times: null,
  warmup: false,
  sourceText: null,
  totalReps: null,
  fullRound: null,
  firstPrSearch: false,
  benchmarkKey: null,
  benchmarkVersion: null,
  totalRound: false,
  repsMissing: null,
  blockRounds: null,
  rest: null,
  ...more,
});

/** The largest count a field accepts. */
export const SESSION_INPUT_MAX_COUNT = 99_999;

/** A value as typed, trimmed. */
export const typed = (text: string | null | undefined) => trim(text ?? "");

/** `string.IsNullOrWhiteSpace`. */
export const isBlank = (text: string | null | undefined) => typed(text) === "";

/** Digits only, at most `SESSION_INPUT_MAX_COUNT`; "" is 0. Null for anything else. */
export function wholeNumber(text: string): number | null {
  if (text === "") return 0;
  if (!/^[0-9]+$/.test(text)) return null;
  const value = Number(text);
  return value <= SESSION_INPUT_MAX_COUNT ? value : null;
}

/** A duration typed on a line, "m:ss" or whole minutes: null when blank, 0 when it is wrong or out of its bounds. */
export function lineDuration(text: string | null, least: number, most: number): number | null {
  const given = typed(text);
  if (given === "") return null;
  const seconds = secondsOf(given.split(":"));
  return seconds !== null && seconds >= least && seconds <= most ? seconds : 0;
}

function secondsOf([first = "", second, ...others]: readonly string[]): number | null {
  const minutes = wholeNumber(first);
  if (minutes === null || others.length > 0) return null;
  if (second === undefined) return minutes * 60;
  const seconds = wholeNumber(second);
  return second.length === 2 && seconds !== null && seconds < 60 ? minutes * 60 + seconds : null;
}

/** The length of a rest line, or of a rest between two parts: null when blank, 0 when it is wrong or out of its bounds. */
export const sessionInputRestDuration = (text: string | null) =>
  lineDuration(text, PART_MOVEMENT_MIN_REST_SECONDS, PART_MOVEMENT_MAX_REST_SECONDS);
