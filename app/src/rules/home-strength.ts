import type { Day } from "./days";
import type { Decimal } from "./decimal";
import type { PrRetestsCandidate } from "./pr-retests";
import { prRulesCurrentPr } from "./pr-rules";
import { type LiftPrsToAttempt, liftPrsToAttemptBest, type PrToAttempt } from "./prs-to-attempt";
import type { RepMaxRecord } from "./rep-max-record";
import { retestCandidatesMonths } from "./retest-candidates";
import { compareText } from "./strings";

// The line « Force » of the home page of the site (Index.cshtml.cs, LoadForce; ADR 0064).

export type HomeStrength =
  /** The PR to attempt with the largest expected gain. `others` counts the other ones, `retests` the lifts to retest. */
  | {
      readonly kind: "attempt";
      readonly liftId: string;
      readonly best: PrToAttempt;
      readonly others: number;
      readonly retests: number;
    }
  /** The lift to retest, and the age of its PR. */
  | {
      readonly kind: "retest";
      readonly liftId: string;
      readonly reps: number;
      readonly loadKg: Decimal;
      readonly months: number;
    }
  /** The latest PR. */
  | { readonly kind: "latest"; readonly liftId: string; readonly reps: number; readonly loadKg: Decimal };

/**
 * A PR to attempt, else a lift to retest, which is not offered with a plan today or PR offers waiting, else the latest PR;
 * null without a record. `attempts` and `retests` are in the order of their rules.
 */
export function homeStrengthOf(
  records: readonly RepMaxRecord[],
  attempts: readonly LiftPrsToAttempt[],
  retests: readonly PrRetestsCandidate[],
  plansToday: boolean,
  offers: number,
  today: Day,
): HomeStrength | null {
  const [lift] = attempts;
  const [retest] = retests;
  if (records.length > 0 && lift) {
    const others = attempts.reduce((sum, l) => sum + l.attempts.length, 0) - 1;
    return { kind: "attempt", liftId: lift.liftId, best: liftPrsToAttemptBest(lift), others, retests: retests.length };
  }
  if (records.length > 0 && retest && !plansToday && offers === 0) {
    const { liftId, reps, pr } = retest;
    return { kind: "retest", liftId, reps, loadKg: pr.loadKg, months: retestCandidatesMonths(retest, today) };
  }

  const groups = new Map<string, RepMaxRecord[]>();
  for (const record of records) {
    const key = `${record.movementId}:${record.reps}`;
    groups.set(key, [...(groups.get(key) ?? []), record]);
  }
  const [latest] = [...groups.values()]
    .flatMap((group) => prRulesCurrentPr(group) ?? [])
    .sort((a, b) => compareText(b.performedOn, a.performedOn) || compareText(b.createdAt, a.createdAt));
  return latest ? { kind: "latest", liftId: latest.movementId, reps: latest.reps, loadKg: latest.loadKg } : null;
}
