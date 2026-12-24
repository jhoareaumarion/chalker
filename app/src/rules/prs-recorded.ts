import type { Decimal } from "./decimal";
import { prRulesPrsAtTheirDate } from "./pr-rules";
import type { PrToAttempt } from "./prs-to-attempt";
import type { RepMaxRecord } from "./rep-max-record";
import { compareFrench, compareText } from "./strings";
import { type WeightOfDay, weightOfDayRatioOf } from "./weight-of-day";

// `LoadRecorded` of Pages/Sessions/Index.cshtml.cs and `Source` of Pages/Prs/PrTryLines.cs: what is told after a save.

export interface PrRecorded {
  readonly record: RepMaxRecord;
  /** The name of the lift. */
  readonly lift: string;
  /** What it adds to the PR it beats; null for a first one. */
  readonly gainKg: Decimal | null;
  /** « 1,25 » times the weight of the athlete that day; null without a weight, or when it does not show. */
  readonly ratio: Decimal | null;
}

/** The records of these ids, by lift then by reps. A session told again after a record was deleted leaves it out. */
export function prsRecordedOf(
  ids: readonly string[],
  records: readonly RepMaxRecord[],
  nameOf: (movementId: string) => string,
  weights: WeightOfDay | null,
): readonly PrRecorded[] {
  return records
    .filter(({ id }) => ids.includes(id))
    .map((record) => {
      const beside = records.filter((r) => r.movementId === record.movementId && r.reps === record.reps);
      return {
        record,
        lift: nameOf(record.movementId),
        gainKg: prRulesPrsAtTheirDate(beside)[record.id] ?? null,
        ratio: weights && weightOfDayRatioOf(weights, record),
      };
    })
    .sort((a, b) => compareFrench(a.lift, b.lift) || a.record.reps - b.record.reps);
}

/** The set that a lift to attempt says it comes from: the newest of its rep counts. */
export const prTryLineSource = (attempts: readonly PrToAttempt[]) =>
  [...attempts].sort((a, b) => compareText(b.source.on, a.source.on))[0]?.source ?? null;
