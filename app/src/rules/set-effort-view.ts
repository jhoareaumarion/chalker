import type { Decimal } from "./decimal";
import { type EffortZone, setEffortPercentOfMax, setEffortZone } from "./one-rep-maxes";

// SetEffortView.cs of the site: what the effort of a set shows (ADR 0021), and a 1RM as shown (ADR 0020).

/** What the percentage is a share of: the 1RM, or for a lift without a record an estimated one or the starting base. */
export type EffortOf = "max" | "estimate" | "start";

export interface SetEffortView {
  /** A whole number. */
  readonly percent: number;
  /** How full the bar is, in steps of 5, at most 100. */
  readonly fill: number;
  readonly zone: EffortZone;
  readonly basis: EffortOf;
}

/** Null when the set has no load. */
export function setEffortViewOf(
  reps: number,
  loadKg: Decimal,
  maxKg: Decimal,
  basis: EffortOf = "max",
): SetEffortView | null {
  const percent = setEffortPercentOfMax(loadKg, maxKg);
  const zone = setEffortZone(reps, loadKg, maxKg);
  if (!percent || !zone) return null;
  const fill = Math.min(100, percent.dividedBy(5).round(0, "awayFromZero").times(5).toInteger());
  return { percent: percent.round(0, "awayFromZero").toInteger(), fill, zone, basis };
}

/** A 1RM as shown: rounded to 0.5 kg. */
export const setEffortViewRounded = (loadKg: Decimal): Decimal => loadKg.times(2).round(0, "awayFromZero").dividedBy(2);
