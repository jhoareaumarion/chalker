import type { Decimal } from "./decimal";
import { prRulesDisplayOrder, prRulesPrsAtTheirDate } from "./pr-rules";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";
import { type WeightOfDay, weightOfDayOn, weightOfDayRatio } from "./weight-of-day";

// The history of a lift at a rep count, on its page of the site (Lifts/Lift.cshtml.cs).

export interface LiftHistoryRow {
  readonly record: RepMaxRecord;
  readonly isCurrentPr: boolean;
  readonly isPastPr: boolean;
  /** Over the PR before, for a record that was a PR at its date; null for the first and for any other. */
  readonly gain: Decimal | null;
  /** The athlete's weight on that day; null when unknown. */
  readonly weightKg: Decimal | null;
  /** The load as a multiple of the weight. */
  readonly ratio: Decimal | null;
  /** The best ratio, named only when that of the PR is lower or unknown. */
  readonly isBestRatio: boolean;
}

/** The records of one lift and rep count, in display order. */
export function liftHistoryOf(records: readonly RepMaxRecord[], weights: WeightOfDay): readonly LiftHistoryRow[] {
  const prs = prRulesPrsAtTheirDate(records);
  const rows = prRulesDisplayOrder(records).map((record, i) => {
    const weightKg = weightOfDayOn(weights, record.performedOn);
    const wasPr = Object.hasOwn(prs, record.id);
    return {
      record,
      isCurrentPr: i === 0,
      isPastPr: i > 0 && wasPr,
      gain: wasPr ? (prs[record.id] ?? null) : null,
      weightKg,
      ratio: weightKg && weightOfDayRatio(record.loadKg, weightKg),
    };
  });

  // The heaviest, then the latest, of equal ratios.
  const [best] = rows
    .flatMap((row) => (row.ratio ? [{ row, ratio: row.ratio }] : []))
    .sort(
      (a, b) =>
        b.ratio.compare(a.ratio) ||
        b.row.record.loadKg.compare(a.row.record.loadKg) ||
        compareText(b.row.record.performedOn, a.row.record.performedOn),
    );
  const named = best?.ratio.greaterThan(rows[0]?.ratio ?? 0) ? best.row : null;
  return rows.map((row) => ({ ...row, isBestRatio: row === named }));
}
