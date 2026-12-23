import type { Day } from "./days";
import { Decimal } from "./decimal";
import { type KilogramsProblem, kilogramsParse } from "./kilograms";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import { trim } from "./strings";

// RepMaxRecord.cs: the form of a record, and a record made or corrected from it.

export const REP_MAX_RECORD_NOTE_MAX_LENGTH = 300;

/** What can be wrong with the form of a record. Codes, not sentences: the screen picks the French text. */
export type RepMaxError =
  | "liftRequired"
  | "repsRequired"
  | "loadRequired"
  | "loadNotANumber"
  | "loadTooPrecise"
  | "loadOutOfRange"
  | "dateRequired"
  | "dateInFuture"
  | "noteTooLong";

/** A form without an error. */
export interface RepMaxInputValid {
  readonly reps: number;
  readonly loadKg: Decimal;
  readonly performedOn: Day;
  readonly note: string | null;
}

const LOAD_ERRORS: Record<KilogramsProblem, RepMaxError> = {
  notANumber: "loadNotANumber",
  outOfRange: "loadOutOfRange",
  tooPrecise: "loadTooPrecise",
};

/**
 * Checks the reps (1, 3 or 5), the load (above 0, at most 500 kg, up to 2 decimals, comma or point), the date (not after
 * `today`) and the note (up to 300 characters): the values, or null with every error.
 */
export function repMaxInputValidate(
  reps: number | null,
  load: string | null,
  performedOn: Day | null,
  note: string | null,
  today: Day,
): { readonly value: RepMaxInputValid | null; readonly errors: readonly RepMaxError[] } {
  const errors: RepMaxError[] = [];
  if (!REP_MAX_RECORD_REP_CHOICES.some((n) => n === reps)) errors.push("repsRequired");

  const loadText = trim(load ?? "");
  const { value: loadKg, problem } =
    loadText === "" ? { value: Decimal.of(0), problem: null } : kilogramsParse(loadText);
  if (loadText === "") errors.push("loadRequired");
  else if (problem) errors.push(LOAD_ERRORS[problem]);

  if (performedOn === null) errors.push("dateRequired");
  else if (performedOn > today) errors.push("dateInFuture");

  const noteText = trim(note ?? "") || null;
  if (noteText && noteText.length > REP_MAX_RECORD_NOTE_MAX_LENGTH) errors.push("noteTooLong");

  return errors.length > 0 || reps === null || performedOn === null
    ? { value: null, errors }
    : { value: { reps, loadKg, performedOn, note: noteText }, errors };
}

/**
 * A record from a valid form; `sessionId` is null for one entered by hand. It is created already notified unless
 * `celebrate`, which only an automatic PR asks for.
 */
export const repMaxRecordCreate = (
  movementId: string,
  input: RepMaxInputValid,
  now: string,
  sessionId: string | null,
  celebrate: boolean,
  newId: () => string,
): RepMaxRecord => ({
  id: newId(),
  movementId,
  sessionId,
  reps: input.reps,
  loadKg: input.loadKg,
  performedOn: input.performedOn,
  note: input.note,
  notifiedAt: celebrate ? null : now,
  createdAt: now,
  updatedAt: now,
});

/** The record corrected with a valid form. Its lift and `createdAt`, the last tie-breaker of the PR rules, stay. */
export const repMaxRecordCorrect = (record: RepMaxRecord, input: RepMaxInputValid, now: string): RepMaxRecord => ({
  ...record,
  reps: input.reps,
  loadKg: input.loadKg,
  performedOn: input.performedOn,
  note: input.note,
  updatedAt: now,
});
