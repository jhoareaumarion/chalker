import { automaticPrsApply } from "./automatic-prs";
import { type NewSessionData, newSessionFields, type RecordedOrNot, type SessionTyped } from "./new-session";
import type { Session, SessionPart } from "./session";
import { sessionInputValidate } from "./session-input";
import { sessionReplace, sessionTypeDuration } from "./session-rules";
import { trim } from "./strings";

// Edit.cshtml.cs, « Enregistrer » on a saved session, then PrRecorder.Apply.

/** The minutes that the page of the duration takes (Duration.cshtml.cs). */
export const SESSION_CORRECT_MIN_MINUTES = 1;
export const SESSION_CORRECT_MAX_MINUTES = 240;

export interface SessionCorrected extends SessionTyped {
  /** The minutes typed for the duration of the session; null when the athlete did not correct it. */
  readonly durationMinutes: string | null;
  /**
   * For each part of `parts`, the part of the session that it is still, which is saved as it is and not as the form
   * gives it: an untouched part loses nothing. Null, or nothing, for a part to read from its form.
   */
  readonly kept?: readonly (SessionPart | null)[];
}

/** Whether saving it validates it: a plan whose day has come, `today` in the time zone of the phone. */
export const sessionCorrectValidates = ({ isPlanned, performedOn }: Session, today: string) =>
  isPlanned && performedOn <= today;

/**
 * Checks the correction of a session and says all that saving it changes. A plan whose day has come is done, unless its
 * date is put ahead; before its day it stays a plan; a done session is never planned again. `data.records` holds the
 * records of the athlete, `now` is the instant and `localNow` the same one on the phone: "2026-12-24T18:30:00".
 */
export function sessionCorrect(
  session: Session,
  typed: SessionCorrected,
  data: NewSessionData,
  now: string,
  localNow: string,
  newId: () => string,
): RecordedOrNot {
  const validating = sessionCorrectValidates(session, localNow.slice(0, 10));
  const { fields, movements, added } = newSessionFields(typed.parts, data, now, newId);
  const { value, errors } = sessionInputValidate(
    typed.performed,
    typed.notes,
    fields,
    localNow,
    session.isPlanned && !validating,
    validating,
    data.benchmarks,
    newId,
  );
  if (!value) return { recorded: null, errors };
  const byId = new Map(movements.map((movement) => [movement.id, movement]));
  const replaced = sessionReplace(session, { ...value, rpe: typed.rpe }, now, null, byId, newId);
  const parts = replaced.parts.map((part, position) => {
    const kept = typed.kept?.[position];
    return kept ? { ...kept, position } : part;
  });
  let corrected: Session = { ...replaced, parts };
  const minutes = trim(typed.durationMinutes ?? "");
  const count = /^[0-9]+$/.test(minutes) ? Number(minutes) : 0;
  if (count >= SESSION_CORRECT_MIN_MINUTES && count <= SESSION_CORRECT_MAX_MINUTES) {
    corrected = sessionTypeDuration(corrected, count * 60, now) ?? corrected;
  }
  const lifts = new Set(movements.filter((movement) => movement.isLift).map(({ id }) => id));
  const records = automaticPrsApply(corrected, data.records, now, lifts, newId);
  return { recorded: { movements: added, session: corrected, ...records }, errors: [] };
}
