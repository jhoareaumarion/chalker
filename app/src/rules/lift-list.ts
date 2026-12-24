import { type Movement, movementKeyOf } from "./movement";
import { MOVEMENT_NAME_MAX_LENGTH } from "./movement-rules";
import { compareFrench, trim } from "./strings";

// Lifts/Index.cshtml.cs: every lift by name, filtered by a part of it.

export interface LiftList {
  readonly total: number;
  /** The filter as applied: trimmed, cut to the length of a name; empty without one. */
  readonly filter: string;
  readonly lifts: readonly Movement[];
}

export function liftListOf(movements: readonly Movement[], query: string): LiftList {
  const filter = trim(query).slice(0, MOVEMENT_NAME_MAX_LENGTH);
  const key = movementKeyOf(filter);
  // The site has PostgreSQL order the names, by the collation of its database, not by their code points.
  const lifts = movements.filter((m) => m.isLift).sort((a, b) => compareFrench(a.nameKey, b.nameKey));
  return { total: lifts.length, filter, lifts: lifts.filter((m) => m.nameKey.includes(key)) };
}
