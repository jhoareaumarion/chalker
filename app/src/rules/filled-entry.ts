import type { BenchmarkCatalogue } from "./benchmark-catalogue";
import { addDays } from "./days";
import type { Movements } from "./movement";
import type { MovementChoices } from "./movement-choices";
import type { Session } from "./session";
import { type PartForm, partFormCopyOf, partFormToFields } from "./session-form";
import { sessionInputValidate } from "./session-input";
import { sessionCreate } from "./session-rules";
import { type StepsPart, type StepsSource, sessionStepsOf } from "./session-steps";

// FilledFormModel.cs and Filled.cshtml.cs: a new session that opens with its parts.

export interface FilledData {
  readonly choices: MovementChoices;
  readonly source: StepsSource;
  readonly benchmarks: BenchmarkCatalogue;
}

/**
 * Parts as the entry of a new session holds them: as a plan of them would be saved, which has no score, then as the steps
 * hold a saved part. An older way of writing a part is thus read as it is converted at each save. Null when a rule of
 * today refuses one of them. `now` is the instant, `localNow` the same one on the phone: "2026-12-24T18:30:00".
 */
export function filledEntryPartsOf(
  forms: readonly PartForm[],
  { choices, source, benchmarks }: FilledData,
  now: string,
  localNow: string,
  newId: () => string,
): readonly StepsPart[] | null {
  const tomorrow = `${addDays(localNow.slice(0, 10), 1)}${localNow.slice(10)}`;
  const fields = forms.map((form) => partFormToFields(form, choices));
  const { value } = sessionInputValidate(tomorrow, null, fields, localNow, true, true, benchmarks, newId);
  return value && sessionStepsOf(sessionCreate(value, now, newId), source);
}

/** Whether a session has a WOD, which has a score. */
export const sessionAgainIsScored = ({ parts }: Session) =>
  parts.some(({ type }) => type === "amrap" || type === "for_time" || type === "emom");

/**
 * When a session is done again: now with a WOD, to log one done again, else the next day at the time it was done, which
 * makes it a plan. "2026-12-25T18:30".
 */
export const sessionAgainDate = (session: Session, localNow: string): string =>
  sessionAgainIsScored(session)
    ? localNow.slice(0, 16)
    : `${addDays(localNow.slice(0, 10), 1)}T${session.performedAt.slice(0, 5)}`;

/** Its parts to be done again: what they are made of, without the results of that day. */
export const sessionAgainPartsOf = (
  session: Session,
  movements: Movements,
  data: FilledData,
  now: string,
  localNow: string,
  newId: () => string,
): readonly StepsPart[] | null =>
  filledEntryPartsOf(
    session.parts.toSorted((a, b) => a.position - b.position).map((part) => partFormCopyOf(part, movements)),
    data,
    now,
    localNow,
    newId,
  );
