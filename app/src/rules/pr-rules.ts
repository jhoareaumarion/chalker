import type { Decimal } from "./decimal";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// PrRules.cs: PR status, worked out from an athlete's records of one lift and one rep count (ADR 0007). Every function
// expects records of a single lift and rep count.

/** What the athlete is told when a record is saved. */
export type EntryOutcome =
  /** Strictly heavier than every other record. `previous` is the former current PR; null for a first record. */
  | { readonly kind: "newPr"; readonly previous: RepMaxRecord | null }
  /** Equal to the heaviest other record. `current` is the earlier of the equal records. */
  | { readonly kind: "equalsCurrentPr"; readonly current: RepMaxRecord }
  /** Lighter than the heaviest. `wasPrAtItsDate`: a backdated record that is a past PR. */
  | { readonly kind: "notPr"; readonly current: RepMaxRecord; readonly wasPrAtItsDate: boolean };

/** Display order: the heaviest first, then the earliest date, then the earliest created. */
export const prRulesDisplayOrder = (records: readonly RepMaxRecord[]): readonly RepMaxRecord[] =>
  records.toSorted((a, b) => b.loadKg.compare(a.loadKg) || inTime(a, b));

/** The first record in display order; null when there is none. */
export const prRulesCurrentPr = (records: readonly RepMaxRecord[]): RepMaxRecord | null =>
  prRulesDisplayOrder(records)[0] ?? null;

/**
 * The records that were a PR at their date, strictly heavier than every record before them in time, by id: each with its
 * gain over the one before; null for the first.
 */
export function prRulesPrsAtTheirDate(records: readonly RepMaxRecord[]): Readonly<Record<string, Decimal | null>> {
  const prs: [string, Decimal | null][] = [];
  let best: Decimal | null = null;
  for (const { id, loadKg } of records.toSorted(inTime)) {
    if (best === null || loadKg.greaterThan(best)) {
      prs.push([id, best && loadKg.minus(best)]);
      best = loadKg;
    }
  }
  return Object.fromEntries(prs);
}

/**
 * The message for `entered`, which depends only on the loads of the other records, whatever their dates. `records` holds
 * every record of the lift and rep count, the entered one included.
 */
export function prRulesOnEntry(entered: RepMaxRecord, records: readonly RepMaxRecord[]): EntryOutcome {
  const previous = prRulesCurrentPr(records.filter((r) => r.id !== entered.id));
  if (previous === null || entered.loadKg.greaterThan(previous.loadKg)) return { kind: "newPr", previous };

  const current = prRulesCurrentPr(records) ?? previous;
  return entered.loadKg.equals(previous.loadKg)
    ? { kind: "equalsCurrentPr", current }
    : { kind: "notPr", current, wasPrAtItsDate: Object.hasOwn(prRulesPrsAtTheirDate(records), entered.id) };
}

const inTime = (a: RepMaxRecord, b: RepMaxRecord) =>
  compareText(a.performedOn, b.performedOn) || compareText(a.createdAt, b.createdAt);
