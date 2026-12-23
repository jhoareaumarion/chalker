import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { type Movement, type Movements, movementIsSeeded } from "./movement";
import {
  type MovementCatalogue,
  type MuscleLevels,
  movementCatalogueFind,
  type SeedMovement,
} from "./movement-catalogue";
import { type OneRepMax, oneRepMaxesOf, setEffortFactor, setEffortRepsInReserve } from "./one-rep-maxes";
import type { RepMaxRecord } from "./rep-max-record";
import type { SessionPart } from "./session";
import {
  type EffortOfSet,
  type MovementWork,
  type MuscleScores,
  SESSION_MUSCLES_THRESHOLDS,
  sessionMusclesLevels,
  sessionMusclesScores,
  sessionMusclesWork,
} from "./session-muscles";

// SessionMap.cs of the site: the muscles a session worked, the effort of its sets from the athlete's own records.

export interface SessionMap {
  readonly catalogue: MovementCatalogue;
  /** Every movement. */
  readonly movements: Movements;
  /** The athlete's own, of any lift. */
  readonly records: readonly RepMaxRecord[];
  /** False when the warm-up feature is off (ADR 0022): the marks are not read and every set counts. */
  readonly withWarmups: boolean;
  /** The ratios of a lift and of its family: `MovementCatalogue.RatiosFor(lift, lifts)` of the C#. */
  readonly ratiosFor: (lift: Movement, lifts: readonly Movement[]) => Readonly<Record<string, Decimal>>;
}

/** The levels of a session of this date, in the order of `muscles`; null when no muscle reaches one. */
export const sessionMapOf = (
  map: SessionMap,
  parts: readonly SessionPart[],
  performedOn: Day,
  muscles: readonly string[],
): MuscleLevels | null =>
  sessionMusclesLevels(sessionMapScores(map, parts, performedOn), SESSION_MUSCLES_THRESHOLDS, muscles);

/** The score of each muscle a session of this date worked, for a sum over several sessions. */
export const sessionMapScores = (map: SessionMap, parts: readonly SessionPart[], performedOn: Day): MuscleScores =>
  sessionMusclesScores(
    parts,
    (id) => sessionMapLevelsOf(map, id),
    (id) => seeded(map, id)?.isRest === true,
    effortOn(map, performedOn),
    map.withWarmups,
  );

/** What each movement of a session of this date gave to the muscles it worked. */
export const sessionMapWork = (
  map: SessionMap,
  parts: readonly SessionPart[],
  performedOn: Day,
): readonly MovementWork[] =>
  sessionMusclesWork(
    parts,
    (id) => sessionMapLevelsOf(map, id),
    (id) => seeded(map, id)?.isRest === true,
    effortOn(map, performedOn),
    map.withWarmups,
  );

/** The levels of a movement of the seed; null for one an athlete added, until the seed holds it (ADR 0040). */
export const sessionMapLevelsOf = (map: SessionMap, movementId: string): MuscleLevels | null =>
  seeded(map, movementId)?.muscles ?? null;

/** The effort against the 1RM of that day: a later record does not change an old session. */
function effortOn({ movements, records, ratiosFor }: SessionMap, performedOn: Day): EffortOfSet {
  const lifts = [...movements.values()].filter((m) => m.isLift);
  const maxes = new Map<string, OneRepMax | null>();
  const maxOf = (lift: Movement) => {
    let max = maxes.get(lift.id);
    if (max === undefined) {
      max = oneRepMaxesOf(lift.id, records, ratiosFor(lift, lifts), performedOn);
      maxes.set(lift.id, max);
    }
    return max;
  };
  return (movementId, reps, loadKg) => {
    const movement = movements.get(movementId);
    if (reps === null || loadKg === null || !movement?.isLift) return setEffortFactor(null);
    const max = maxOf(movement);
    return setEffortFactor(max && setEffortRepsInReserve(reps, loadKg, max.loadKg));
  };
}

function seeded({ catalogue, movements }: SessionMap, movementId: string): SeedMovement | null {
  const movement = movements.get(movementId);
  return movement && movementIsSeeded(movement) ? movementCatalogueFind(catalogue, movement.nameKey) : null;
}
