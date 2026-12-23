import type { Decimal } from "./decimal";
import { compareText, type Day } from "./local-time";

// PrRules.cs, only what the 1RM needs: the rest comes with #1076.

/** A rep-max result an athlete enters. */
export interface RepMaxRecord {
  id: string;
  movementId: string;
  reps: number;
  loadKg: Decimal;
  performedOn: Day;
  /** An instant in UTC, as Date.toISOString writes it. */
  createdAt: string;
}

/** The current PR among the records of one lift and rep count: the heaviest, then the earliest; null without any. */
export function currentPr<R extends RepMaxRecord>(records: readonly R[]): R | null {
  const [first] = records.toSorted(
    (a, b) =>
      b.loadKg.compare(a.loadKg) || compareText(a.performedOn, b.performedOn) || compareText(a.createdAt, b.createdAt),
  );
  return first ?? null;
}
