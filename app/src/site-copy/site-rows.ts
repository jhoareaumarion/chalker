import type { Athlete } from "../rules/athlete";
import type { BodyWeight } from "../rules/body-weight";
import { Decimal } from "../rules/decimal";
import type { Movement } from "../rules/movement";
import type { Night } from "../rules/night";
import type { PrAttemptDismissal } from "../rules/pr-attempt-dismissal";
import type { RepMaxRecord } from "../rules/rep-max-record";
import type { Session, SessionPart } from "../rules/session";
import type { SkillAchievement } from "../rules/skill-achievement";
import type { SkillState } from "../rules/skill-catalogue";
import type { Workout } from "../rules/workout";
import { type Change, save } from "../storage/database";
import {
  ATHLETE_ID,
  achievements,
  athletes,
  bodyWeights,
  dismissals,
  movements,
  nights,
  records,
  sessions,
  type WearableRecord,
  workouts,
} from "../storage/tables";

// The export of the site as values of the app (docs/reference/athlete-export.md): its rows have the names and the forms
// of the types of the rules, but for their decimals, which are texts, and for the ids of their movements.

/** The version of the export this app reads. */
export const FORMAT = 1;

/** The figures of the site, to compare a copy with. */
export interface SiteFigures {
  readonly counts: Readonly<Record<string, number>>;
  readonly totalsKg: Readonly<Record<string, string>>;
  readonly prs: readonly {
    readonly movementId: string;
    readonly reps: number;
    readonly loadKg: string;
    readonly performedOn: string;
  }[];
  readonly skills: readonly { readonly key: string; readonly state: SkillState; readonly level: number | null }[];
}

export interface SiteMovement extends Omit<Movement, "createdByAthleteId"> {
  readonly addedByMe: boolean;
}

/** A record of the archive of the watches, as the export lists it. */
export type ListedRecord = Pick<WearableRecord, "id" | "fetchedAt">;

/** The id here of a movement of the site. */
export type MovementIds = (siteId: string) => string;

const DECIMALS = new Set([
  "defaultBoxCm",
  "defaultDumbbellKg",
  "defaultKettlebellKg",
  "loadKg",
  "value",
  "estimateKg",
  "weightKg",
  "fatMassKg",
  "muscleMassKg",
]);

function withDecimals(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(withDecimals);
  if (typeof value !== "object" || value === null) return value;
  return Object.fromEntries(
    Object.entries(value).map(([key, one]) => [
      key,
      DECIMALS.has(key) && one !== null ? Decimal.of(String(one)) : withDecimals(one),
    ]),
  );
}

/**
 * A movement of the site in this database. One of the catalogue is found by its key and stays as the catalogue has it.
 * One that the athlete added, or that another athlete did, comes with its own id; one of the athlete's that the
 * catalogue has too takes the id it has here, and stays theirs.
 */
export function movementHere(row: SiteMovement, here: Movement | undefined): Movement {
  const { addedByMe, ...movement } = row;
  if (here && !addedByMe) return here;
  return { ...movement, id: here?.id ?? row.id, createdByAthleteId: addedByMe ? ATHLETE_ID : null };
}

function sessionHere(session: Session, id: MovementIds): Session {
  const named = <T extends { readonly movementId: string }>(rows: readonly T[]) =>
    rows.map((row) => ({ ...row, movementId: id(row.movementId) }));
  const part = (one: SessionPart): SessionPart => ({
    ...one,
    ...(one.type === "strength" && { sets: named(one.sets) }),
    movements: named(one.movements),
  });
  return {
    ...session,
    plannedLifts: session.plannedLifts.map(id),
    plannedSets: named(session.plannedSets),
    parts: session.parts.map(part),
  };
}

/** What writes a row of each list of the export. The movements and the archive of the watches are apart (copy.ts). */
export const rowsHere: Readonly<Record<string, (row: unknown, id: MovementIds) => Change>> = {
  sessions: (row, id) => save(sessions, sessionHere(withDecimals(row) as Session, id)),
  records: (row, id) => save(records, withMovement(withDecimals(row) as RepMaxRecord, id)),
  dismissals: (row, id) => save(dismissals, withMovement(withDecimals(row) as PrAttemptDismissal, id)),
  achievements: (row) => save(achievements, row as SkillAchievement),
  bodyWeights: (row) => save(bodyWeights, withDecimals(row) as BodyWeight),
  workouts: (row) => save(workouts, row as Workout),
  nights: (row) => save(nights, row as Night),
};

export const athleteHere = (row: unknown): Change => save(athletes, withDecimals(row) as Athlete);

export const movementChange = (movement: Movement): Change => save(movements, movement);

const withMovement = <T extends { readonly movementId: string }>(row: T, id: MovementIds): T => ({
  ...row,
  movementId: id(row.movementId),
});
