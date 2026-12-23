import type { Day } from "./days";
import { Decimal } from "./decimal";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";
import { type WeightOfDay, weightOfDayOn, weightOfDayRatioOf } from "./weight-of-day";

// WeightSincePr.cs: what a PR session says of the weight of the athlete since the PR of a lift. Information only: it
// changes no load and no target.

export interface WeightSincePr {
  /** The weight on the day of the PR. */
  readonly prKg: Decimal;
  readonly todayKg: Decimal;
  /** The record with the best ratio; the heaviest, then the latest, of equal ones. */
  readonly best: RepMaxRecord;
  readonly bestRatio: Decimal;
  /** The weight of today times the best ratio, to the nearest 0.5 kg. */
  readonly bestAtTodayKg: Decimal;
}

/** The change of weight that is said, as a share of the weight at the PR. */
export const WEIGHT_SINCE_PR_THRESHOLD = Decimal.of("0.02");

/**
 * Null when the day of the PR or today has no weight, or when the two are closer than the threshold. `records` are those
 * of the lift and the rep count of the PR.
 */
export function weightSincePrOf(
  weights: WeightOfDay,
  pr: RepMaxRecord,
  records: readonly RepMaxRecord[],
  today: Day,
): WeightSincePr | null {
  const then = weightOfDayOn(weights, pr.performedOn);
  const now = weightOfDayOn(weights, today);
  if (!then || !now) return null;
  const change = now.lessThan(then) ? then.minus(now) : now.minus(then);
  if (change.lessThan(then.times(WEIGHT_SINCE_PR_THRESHOLD))) return null;
  const [best] = [...records.filter((r) => r.performedOn <= today), pr]
    .flatMap((record) => {
      const ratio = weightOfDayRatioOf(weights, record);
      return ratio ? [{ record, ratio }] : [];
    })
    .sort(
      (a, b) =>
        b.ratio.compare(a.ratio) ||
        b.record.loadKg.compare(a.record.loadKg) ||
        compareText(b.record.performedOn, a.record.performedOn),
    );
  // The day of the PR has a weight, so there is one.
  if (!best) return null;
  const { record, ratio } = best;
  const bestAtTodayKg = now.times(ratio).times(2).round(0, "awayFromZero").dividedBy(2);
  return { prKg: then, todayKg: now, best: record, bestRatio: ratio, bestAtTodayKg };
}
