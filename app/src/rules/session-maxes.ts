import { automaticPrsMarked } from "./automatic-prs";
import type { Day } from "./days";
import type { Movement, Movements } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { movementCatalogueRatiosFor } from "./movement-catalogue-rules";
import { type OneRepMax, oneRepMaxesOf } from "./one-rep-maxes";
import type { RepMaxRecord } from "./rep-max-record";
import { type Session, type SessionPart, strengthPartLiftIds } from "./session";

// SessionMaxes.cs of the site: the 1RM of each lift of a session on its date, from the athlete's own records (ADR 0020).

export interface SessionMaxes {
  readonly records: readonly RepMaxRecord[];
  /** Every lift. */
  readonly lifts: readonly Movement[];
  readonly catalogue: MovementCatalogue;
}

/** The 1RM shown next to a lift. */
export interface LiftMaxView {
  readonly max: OneRepMax;
  /** The name of the related lift that a converted one comes from; else "". */
  readonly convertedFrom: string;
}

/** The ids of the sets of the session to mark as a PR. */
export const sessionMaxesPrSets = ({ records, lifts }: SessionMaxes, session: Session): ReadonlySet<string> =>
  automaticPrsMarked(session, records, new Set(lifts.map((l) => l.id)));

/** The 1RM of every lift on that date, by id, as the steps of a Force part show them; a lift without one is missing. */
export const sessionMaxesOfAll = (maxes: SessionMaxes, asOf: Day): Readonly<Record<string, LiftMaxView>> =>
  byLift(maxes, maxes.lifts, asOf, () => "");

/** The 1RM of the lifts of these parts on that date, by id; a lift without one is missing. */
export function sessionMaxesOf(
  maxes: SessionMaxes,
  parts: readonly SessionPart[],
  movements: Movements,
  asOf: Day,
): Readonly<Record<string, LiftMaxView>> {
  const ids = new Set([
    ...parts.flatMap((p) => (p.type === "strength" ? strengthPartLiftIds(p) : [])),
    ...parts.flatMap((p) => p.movements.map((m) => m.movementId)).filter((id) => movements.get(id)?.isLift),
  ]);
  const names = new Map(maxes.lifts.map((l) => [l.id, l.name]));
  const lifts = maxes.lifts.filter((l) => ids.has(l.id));
  return byLift(maxes, lifts, asOf, (max) => (max.converted ? (names.get(max.record.movementId) ?? "") : ""));
}

const byLift = (
  { records, lifts, catalogue }: SessionMaxes,
  of: readonly Movement[],
  asOf: Day,
  convertedFrom: (max: OneRepMax) => string,
): Readonly<Record<string, LiftMaxView>> =>
  Object.fromEntries(
    of.flatMap((lift) => {
      const max = oneRepMaxesOf(lift.id, records, movementCatalogueRatiosFor(catalogue, lift, lifts), asOf);
      return max ? [[lift.id, { max, convertedFrom: convertedFrom(max) }]] : [];
    }),
  );
