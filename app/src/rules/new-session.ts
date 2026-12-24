import type { Athlete } from "./athlete";
import { athleteDefaultFor } from "./athlete";
import { automaticPrsApply } from "./automatic-prs";
import type { BenchmarkCatalogue } from "./benchmark-catalogue";
import { type Movement, type Movements, movementKeyOf } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { newMovementChoices } from "./movement-choices";
import { movementIsValidName } from "./movement-rules";
import type { RepMaxRecord } from "./rep-max-record";
import type { Session } from "./session";
import { type PartForm, partFormOneQuantityPerLine, partFormShareUnits, partFormToFields } from "./session-form";
import { type FormError, sessionInputValidate } from "./session-input";
import { sessionCreate, sessionPlanFor, sessionPlanForLifts } from "./session-rules";
import type { StepsProposal } from "./steps-flow";
import { trim } from "./strings";

// SessionFormModel.cs and New.cshtml.cs, « Enregistrer »: what a form makes of the data, then PrRecorder.Apply.

/** A movement that the catalogue lacks is « new:Sandbag carry » in a form, until the session is saved. */
export const NEW_MOVEMENT_PREFIX = "new:";

/** A session as the forms give it. */
export interface SessionTyped {
  /** "2026-12-24T18:30", in the time zone of the phone. */
  readonly performed: string;
  readonly notes: string;
  readonly rpe: number | null;
  readonly parts: readonly PartForm[];
  /** For a session that was proposed, which is a plan whatever its time: what it was made for. */
  readonly proposal?: Pick<StepsProposal, "skills" | "lifts" | "area"> | null;
}

export interface NewSessionData {
  readonly movements: Movements;
  readonly catalogue: MovementCatalogue;
  readonly benchmarks: BenchmarkCatalogue;
  readonly athlete: Athlete;
  /** The id of the one athlete, who adds the new movements. */
  readonly athleteId: string;
  readonly records: readonly RepMaxRecord[];
}

/** All that recording it changes, in one transaction and in this order. */
export interface SessionRecorded {
  readonly movements: readonly Movement[];
  readonly session: Session;
  /** The records it no longer supports; none for a new session. */
  readonly removed: readonly RepMaxRecord[];
  readonly added: readonly RepMaxRecord[];
}

export type RecordedOrNot =
  | { readonly recorded: SessionRecorded; readonly errors: readonly [] }
  | { readonly recorded: null; readonly errors: readonly FormError[] };

/** The forms with the movements that they name: those of the catalogue, or new ones, added once each. */
export function newSessionResolve(
  parts: readonly PartForm[],
  movements: Movements,
  athleteId: string,
  now: string,
  newId: () => string,
): { readonly parts: readonly PartForm[]; readonly added: readonly Movement[] } {
  const byKey = new Map([...movements.values()].map((movement) => [movement.nameKey, movement]));
  const added: Movement[] = [];
  const idOf = (given: string) => {
    if (!given.startsWith(NEW_MOVEMENT_PREFIX)) return given;
    const name = trim(given.slice(NEW_MOVEMENT_PREFIX.length));
    if (!movementIsValidName(name)) return given;
    const nameKey = movementKeyOf(name);
    let movement = byKey.get(nameKey);
    if (!movement) {
      movement = {
        id: newId(),
        name,
        nameKey,
        isLift: false,
        createdByAthleteId: athleteId,
        createdAt: now,
        completedAt: null,
        completionNotifiedAt: null,
        completionSeenAt: null,
      };
      byKey.set(nameKey, movement);
      added.push(movement);
    }
    return movement.id;
  };
  return { parts: parts.map((part) => ({ ...part, movements: part.movements.map(idOf) })), added };
}

/** What the forms post, once their new movements are added: `Submit` of SessionFormModel.cs, up to the check. */
export function newSessionFields(forms: readonly PartForm[], data: NewSessionData, now: string, newId: () => string) {
  const { parts, added } = newSessionResolve(forms, data.movements, data.athleteId, now, newId);
  const movements = [...data.movements.values(), ...added];
  const choices = newMovementChoices(movements, data.catalogue);
  const fields = parts
    .map(partFormShareUnits)
    .map((part) => partFormOneQuantityPerLine(part, choices, (kind) => athleteDefaultFor(data.athlete, kind)))
    .map((part) => partFormToFields(part, choices));
  return { fields, movements, added };
}

/** Keeps the skills or the lifts a proposed session was made for, and the area. */
const plannedFor = (session: Session, proposal: Pick<StepsProposal, "skills" | "lifts" | "area">): Session =>
  proposal.lifts.length > 0
    ? sessionPlanForLifts(session, proposal.lifts, proposal.area)
    : sessionPlanFor(
        session,
        proposal.skills.map((key) => ({ key })),
        proposal.area,
      );

/**
 * Checks a new session and says all that recording it changes. A date to come makes a plan, which has neither an RPE nor
 * records. `now` is the instant, `localNow` the same one in the time zone of the phone: "2026-12-24T18:30:00".
 */
export function newSessionRecord(
  typed: SessionTyped,
  data: NewSessionData,
  now: string,
  localNow: string,
  newId: () => string,
): RecordedOrNot {
  const proposal = typed.proposal ?? null;
  const { fields, movements, added } = newSessionFields(typed.parts, data, now, newId);
  const { value, errors } = sessionInputValidate(
    typed.performed,
    typed.notes,
    fields,
    localNow,
    proposal !== null,
    true,
    data.benchmarks,
    newId,
  );
  if (!value) return { recorded: null, errors };
  const created = sessionCreate({ ...value, rpe: proposal ? null : typed.rpe }, now, newId);
  const session = proposal ? plannedFor(created, proposal) : created;
  const lifts = new Set(movements.filter((movement) => movement.isLift).map(({ id }) => id));
  const records = automaticPrsApply(session, data.records, now, lifts, newId);
  return { recorded: { movements: added, session, ...records }, errors: [] };
}
