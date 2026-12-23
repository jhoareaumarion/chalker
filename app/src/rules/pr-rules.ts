import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// PrRules.cs, only what the 1RM needs: the rest comes with #1076.

/** The current PR among the records of one lift and rep count: the heaviest, then the earliest; null without any. */
export function prRulesCurrentPr(records: readonly RepMaxRecord[]): RepMaxRecord | null {
  const [first] = records.toSorted(
    (a, b) =>
      b.loadKg.compare(a.loadKg) || compareText(a.performedOn, b.performedOn) || compareText(a.createdAt, b.createdAt),
  );
  return first ?? null;
}
