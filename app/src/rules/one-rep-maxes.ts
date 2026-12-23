import type { Day } from "./days";
import { Decimal } from "./decimal";
import { prRulesCurrentPr } from "./pr-rules";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// OneRepMaxes.cs: the only estimate of a 1RM (ADR 0020), and the effort of a set against it (ADR 0021).

/** Where a 1RM comes from. */
export type OneRepMaxSource = "recorded" | "fromThreeRepMax" | "fromFiveRepMax";

/**
 * A 1RM, recorded or estimated. `record` is the record the value comes from; `converted` says that it is of a related
 * lift. `loadKg` is not rounded: the screens round it to 0.5 kg.
 */
export interface OneRepMax {
  readonly loadKg: Decimal;
  readonly source: OneRepMaxSource;
  readonly record: RepMaxRecord;
  readonly converted: boolean;
}

/** The rep counts whose PR gives a 1RM, in the order of preference. */
const SOURCES = [
  [1, "recorded"],
  [3, "fromThreeRepMax"],
  [5, "fromFiveRepMax"],
] as const;

/**
 * The 1RM of a lift on a day, from one athlete's records of any lift and rep count made by then; null when none
 * applies. `ratios` holds, by movement id, those of the lift and its related lifts; it is empty for a lift without one.
 */
export function oneRepMaxesOf(
  liftId: string,
  records: readonly RepMaxRecord[],
  ratios: Readonly<Record<string, Decimal>>,
  asOf: Day,
): OneRepMax | null {
  const known = records.filter((r) => r.performedOn <= asOf);
  const own = ownMax(known.filter((r) => r.movementId === liftId));
  if (own) return own;

  const target = ratios[liftId];
  if (!target) return null;

  // Converted once, from records only: the most recent source, then the higher ratio.
  const [best] = Object.entries(ratios)
    .filter(([id]) => id !== liftId)
    .flatMap(([id, ratio]) => {
      const max = ownMax(known.filter((r) => r.movementId === id));
      return max ? [{ ratio, max }] : [];
    })
    .sort(
      (a, b) =>
        compareText(b.max.record.performedOn, a.max.record.performedOn) ||
        b.ratio.compare(a.ratio) ||
        b.max.loadKg.compare(a.max.loadKg),
    );
  return best ? { ...best.max, loadKg: best.max.loadKg.times(target).dividedBy(best.ratio), converted: true } : null;
}

function ownMax(records: readonly RepMaxRecord[]): OneRepMax | null {
  for (const [reps, source] of SOURCES) {
    const record = prRulesCurrentPr(records.filter((r) => r.reps === reps));
    if (record) {
      // Epley: load x (30 + reps) / 30.
      const loadKg = reps === 1 ? record.loadKg : record.loadKg.times(30 + reps).dividedBy(30);
      return { loadKg, source, record, converted: false };
    }
  }
  return null;
}

/** Two reps or more left; near the maximum; beyond it. */
export type EffortZone = "inReserve" | "nearMax" | "beyondMax";

/** What a set counts in the muscle load, from its reps in reserve; null when they are not known. */
export function setEffortFactor(repsInReserve: number | null): Decimal {
  if (repsInReserve === null || repsInReserve <= 4) return Decimal.of(1);
  return Decimal.of(repsInReserve <= 10 ? "0.5" : "0.25");
}

/** 100 x load / max, not rounded; null without a load. */
export function setEffortPercentOfMax(loadKg: Decimal, maxKg: Decimal): Decimal | null {
  return loadKg.greaterThan(0) ? loadKg.times(100).dividedBy(maxKg) : null;
}

/** The reps that were left, never below 0; null without a load. */
export function setEffortRepsInReserve(reps: number, loadKg: Decimal, maxKg: Decimal): number | null {
  return loadKg.greaterThan(0) ? Math.max(0, possibleReps(loadKg, maxKg) - reps) : null;
}

/** The zone of a set; null without a load. */
export function setEffortZone(reps: number, loadKg: Decimal, maxKg: Decimal): EffortZone | null {
  if (!loadKg.greaterThan(0)) return null;
  const margin = possibleReps(loadKg, maxKg) - reps;
  if (loadKg.greaterThan(maxKg) || margin <= -2) return "beyondMax";
  return margin >= 2 ? "inReserve" : "nearMax";
}

/** Epley inverted, 30 x (max / load - 1), rounded: at least 1 up to the max, 0 above it. */
function possibleReps(loadKg: Decimal, maxKg: Decimal): number {
  if (loadKg.greaterThan(maxKg)) return 0;
  const reps = maxKg.minus(loadKg).times(30).dividedBy(loadKg).round(0, "awayFromZero").toInteger();
  return Math.max(1, reps);
}
