import type { Day } from "./days";
import { Decimal } from "./decimal";
import { liftEstimatesOf } from "./lift-estimates-rules";
import type { Movement } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { type OneRepMax, oneRepMaxesOf } from "./one-rep-maxes";
import type { RepMaxRecord } from "./rep-max-record";
import type { Sex } from "./sex";

// LiftStart.cs: the 1RM a Renfo for a lift starts from (ADR 0046). It is for that lift of the proposal only, never a PR, a
// 1RM or a record elsewhere, and is not stored.

/** In the order of preference: the athlete's own record, an estimate from another lift, a base easy for a beginner. */
export type LiftStartKind = "own" | "estimate" | "base";

export interface LiftStartMax {
  readonly loadKg: Decimal;
  readonly kind: LiftStartKind;
  /** The athlete's own record of the lift at 1, 3 or 5 reps; null unless `kind` is "own". */
  readonly own: OneRepMax | null;
  /** The name of the lift an estimate comes from. */
  readonly from: string | null;
}

/** The athlete's PR at 1 rep: a 3RM or a 5RM is converted to an estimate. */
export const liftStartMaxIsRecord = (max: LiftStartMax) => max.own?.source === "recorded";

/** The bases in kg by the key of the lift, for men then for women (the owner's convention, 2026-12-18). */
const BASES: ReadonlyMap<string, readonly [men: string, women: string]> = new Map([
  ["deadlift", ["50", "35"]],
  ["sumo deadlift", ["50", "35"]],
  ["back squat", ["40", "25"]],
  ["front squat", ["35", "20"]],
  ["bench press", ["35", "20"]],
  ["push press", ["30", "20"]],
  ["push jerk", ["30", "20"]],
  ["split jerk", ["30", "20"]],
  ["clean", ["30", "20"]],
  ["squat clean", ["30", "20"]],
  ["power clean", ["30", "20"]],
  ["clean and jerk", ["30", "20"]],
  ["strict press", ["25", "17.5"]],
  ["snatch", ["25", "17.5"]],
  ["power snatch", ["25", "17.5"]],
]);

/** The starting base of a lift in kg, that of women when the sex is not chosen; null for a lift with none. */
export function liftStartBase(nameKey: string, sex: Sex | null): Decimal | null {
  const base = BASES.get(nameKey);
  return base ? Decimal.of(base[sex === "men" ? 0 : 1]) : null;
}

/**
 * The 1RM a Renfo loads `lift` from; null only for a lift with no base, which the Renfo does not offer. `lifts` are those
 * an estimate may come from.
 */
export function liftStartOf(
  lift: Movement,
  lifts: readonly Movement[],
  records: readonly RepMaxRecord[],
  catalogue: MovementCatalogue,
  today: Day,
  sex: Sex | null,
): LiftStartMax | null {
  // No ratios: a record of another lift, in the family or not, is an estimate of the PR session, never converted here.
  const own = oneRepMaxesOf(lift.id, records, {}, today);
  if (own) return { loadKg: own.loadKg, kind: "own", own, from: null };

  const estimate = liftEstimatesOf(lift, 1, lifts, records, catalogue, today);
  if (estimate?.fromAnotherLift) {
    return { loadKg: estimate.loadKg, kind: "estimate", own: null, from: estimate.from.name };
  }

  const loadKg = liftStartBase(lift.nameKey, sex);
  return loadKg && { loadKg, kind: "base", own: null, from: null };
}
