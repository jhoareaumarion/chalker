import type { Day } from "./days";
import type { Decimal } from "./decimal";
import type { MovementCatalogue } from "./movement-catalogue";
import { type PrAttemptDismissal, prAttemptDismissalsAfter } from "./pr-attempt-dismissal";
import { type PrAttemptsData, prAttemptsReaderLoad } from "./pr-attempts-reader";
import { type EntryOutcome, prRulesOnEntry } from "./pr-rules";
import type { RepMaxRecord } from "./rep-max-record";
import { type WeightOfDay, weightOfDayOn } from "./weight-of-day";

// What the page of a lift works out after a record is saved, and what « Ignorer » stores (Lifts/Lift.cshtml.cs and
// Prs/Attempts.cshtml.cs of the site).

export interface SavedRecord {
  readonly record: RepMaxRecord;
  readonly outcome: EntryOutcome;
  /** The weight of the day of the record; null when it is not shown or the day has none. */
  readonly weightKg: Decimal | null;
}

/** What the athlete is told of a record just saved. `records` holds those of its lift; null when it is not among them. */
export function savedRecordOf(
  recordId: string,
  records: readonly RepMaxRecord[],
  weights: WeightOfDay | null,
): SavedRecord | null {
  const record = records.find((r) => r.id === recordId);
  if (!record) return null;
  return {
    record,
    outcome: prRulesOnEntry(
      record,
      records.filter((r) => r.reps === record.reps),
    ),
    weightKg: weights && weightOfDayOn(weights, record.performedOn),
  };
}

/**
 * The dismissals to write when the athlete ignores the PRs to attempt of a lift: at one rep count from its page, or at all
 * of them (`reps` null) from the list. None for a rep count with nothing to attempt.
 */
export function dismissalsToWrite(
  data: PrAttemptsData,
  catalogue: MovementCatalogue,
  today: Day,
  liftId: string,
  reps: number | null,
  now: string,
  newId: () => string,
): readonly PrAttemptDismissal[] {
  const attempts = prAttemptsReaderLoad(data, catalogue, today, liftId)
    .flatMap((lift) => lift.attempts)
    .filter((attempt) => reps === null || attempt.reps === reps);
  const after = prAttemptDismissalsAfter(data.dismissals, liftId, attempts, now, newId);
  return after.filter((dismissal) => !data.dismissals.includes(dismissal));
}
