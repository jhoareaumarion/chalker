import { type Day, dayNumber } from "./days";
import { prRulesCurrentPr } from "./pr-rules";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// PrRetests.cs: the lifts worth retesting (ADR 0048), a lift and a rep count whose current PR is old and that the athlete
// trained since. Never stored.

/** A PR is old enough to retest at 12 weeks. */
export const PR_RETESTS_MIN_AGE_DAYS = 12 * 7;

/** The done sessions with a Force part of the lift, after the PR, that count as training. */
export const PR_RETESTS_MIN_SESSIONS = 3;

/** One lift trained in one done session: a Force part with a set that is not a warm-up, or (`renfo`) a Renfo planned for it. */
export interface PrRetestsTraining {
  readonly sessionId: string;
  readonly on: Day;
  readonly liftId: string;
  readonly renfo: boolean;
}

/** A lift and rep count to retest. */
export interface PrRetestsCandidate {
  readonly liftId: string;
  readonly reps: number;
  /** The current PR. */
  readonly pr: RepMaxRecord;
  /** The day it was last trained since. */
  readonly lastTrained: Day;
}

/**
 * The candidates, the one trained most recently first, then the oldest PR, then the lowest rep count. `records` holds only
 * the lifts and rep counts that can be offered.
 */
export function prRetestsOf(
  records: readonly RepMaxRecord[],
  trained: readonly PrRetestsTraining[],
  today: Day,
): readonly PrRetestsCandidate[] {
  const groups = new Map<string, RepMaxRecord[]>();
  for (const record of records) {
    const key = `${record.movementId}:${record.reps}`;
    groups.set(key, [...(groups.get(key) ?? []), record]);
  }
  return [...groups.values()]
    .flatMap((group): PrRetestsCandidate[] => {
      const pr = prRulesCurrentPr(group);
      if (!pr || dayNumber(today) - dayNumber(pr.performedOn) < PR_RETESTS_MIN_AGE_DAYS) return [];

      const since = trained.filter((t) => t.liftId === pr.movementId && t.on > pr.performedOn);
      const lastTrained = since
        .map((t) => t.on)
        .sort(compareText)
        .at(-1);
      const enough =
        since.some((t) => t.renfo) || new Set(since.map((t) => t.sessionId)).size >= PR_RETESTS_MIN_SESSIONS;
      return lastTrained && enough ? [{ liftId: pr.movementId, reps: pr.reps, pr, lastTrained }] : [];
    })
    .sort(
      (a, b) =>
        compareText(b.lastTrained, a.lastTrained) || compareText(a.pr.performedOn, b.pr.performedOn) || a.reps - b.reps,
    );
}
