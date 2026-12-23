import { automaticPrsSets } from "./automatic-prs";
import { addDays, type Day } from "./days";
import { Decimal } from "./decimal";
import type { PrAttemptDismissal } from "./pr-attempt-dismissal";
import { prRulesCurrentPr } from "./pr-rules";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import type { PartType, Session } from "./session";
import { compareText } from "./strings";

// PrsToAttempt.cs: the PRs worth attempting (ADR 0060, ADR 0064), a lift and a rep count where the athlete has a record and
// where the sets of the last 12 weeks let them expect a higher one. Never stored.

/** Where the set a PR to attempt comes from was done. */
export type PrSourcePart = "amrap" | "forTime" | "emom" | "renfo" | "force";

export interface PrSourceSet {
  readonly sessionId: string;
  readonly part: PrSourcePart;
  /** The reps it was counted at: a set of a WOD at 5 at most. */
  readonly reps: number;
  readonly loadKg: Decimal;
  readonly on: Day;
}

export interface PrToAttempt {
  readonly reps: number;
  /** The current PR. */
  readonly prKg: Decimal;
  readonly estimateKg: Decimal;
  readonly source: PrSourceSet;
}

/** The PRs to attempt of one lift, by rep count. */
export interface LiftPrsToAttempt {
  readonly liftId: string;
  readonly attempts: readonly PrToAttempt[];
}

/** The sets read are those of the last 12 weeks. */
export const PRS_TO_ATTEMPT_WEEKS_READ = 12;

/** A set of a WOD may have been split: it counts as this many reps at most. */
export const PRS_TO_ATTEMPT_WOD_MAX_REPS = 5;

/** A Renfo or a Force set counts up to this many reps. */
export const PRS_TO_ATTEMPT_MAX_REPS = 10;

/** A lift that is dropped gets a 1RM only, from sets of this many reps or fewer. */
export const PRS_TO_ATTEMPT_DROP_MAX_REPS = 3;

/** The estimate is rounded down to this step, in kg, and must beat the PR by at least one. */
export const PRS_TO_ATTEMPT_STEP = Decimal.of("2.5");

/** The expected gain, the estimate over the PR minus 1: 0.05 for +5 %. */
export const prToAttemptGain = (attempt: PrToAttempt): Decimal => attempt.estimateKg.dividedBy(attempt.prKg).minus(1);

/** The rep count most worth a session: the largest expected gain, then the newest set, then the lowest rep count. */
export function liftPrsToAttemptBest(lift: LiftPrsToAttempt): PrToAttempt {
  const [best] = lift.attempts.toSorted((a, b) => byGain(a, b) || a.reps - b.reps);
  if (!best) throw new RangeError("A lift without a PR to attempt");
  return best;
}

/**
 * The lifts with a PR to attempt, the largest expected gain first, then the newest set. `lifts` holds the lifts concerned,
 * by id, with whether each is dropped. What `dismissed` holds stays hidden until an estimate is higher.
 */
export function prsToAttemptOf(
  sessions: readonly Session[],
  records: readonly RepMaxRecord[],
  lifts: Readonly<Record<string, boolean>>,
  today: Day,
  dismissed: readonly PrAttemptDismissal[],
): readonly LiftPrsToAttempt[] {
  const liftIds = new Set(Object.keys(lifts));
  const oldest = addDays(today, -PRS_TO_ATTEMPT_WEEKS_READ * 7);
  const best = new Map<string, { liftId: string; reps: number; estimateKg: Decimal; source: PrSourceSet }>();
  const read = sessions
    .filter((s) => !s.isPlanned && s.performedOn >= oldest && s.performedOn <= today)
    .sort((a, b) => compareText(a.performedOn, b.performedOn) || compareText(a.performedAt, b.performedAt));
  for (const session of read) {
    for (const { part, set } of automaticPrsSets(session, liftIds, true)) {
      const { part: kind, wod } = SOURCES[part.type];
      const reps = wod ? Math.min(set.reps, PRS_TO_ATTEMPT_WOD_MAX_REPS) : set.reps;
      if (reps < 1 || reps > PRS_TO_ATTEMPT_MAX_REPS || !set.loadKg.greaterThan(0)) continue;
      // A Force set may be of a lift that was not asked for.
      if (!liftIds.has(set.movementId)) continue;

      const drop = lifts[set.movementId] === true;
      const oneRepMax = set.loadKg.times(epley(reps));
      const source = { sessionId: session.id, part: kind, reps, loadKg: set.loadKg, on: session.performedOn };
      for (const n of REP_MAX_RECORD_REP_CHOICES) {
        if (drop && (n !== 1 || reps > PRS_TO_ATTEMPT_DROP_MAX_REPS)) continue;
        const loadKg = oneRepMax.dividedBy(n === 1 ? 1 : epley(n));
        const estimateKg = loadKg.dividedBy(PRS_TO_ATTEMPT_STEP).floor().times(PRS_TO_ATTEMPT_STEP);
        const key = `${set.movementId}:${n}`;
        const held = best.get(key);
        // The oldest session comes first: an equal estimate from a later set takes the place.
        if (!held || !estimateKg.lessThan(held.estimateKg)) {
          best.set(key, { liftId: set.movementId, reps: n, estimateKg, source });
        }
      }
    }
  }

  const attempts = new Map<string, PrToAttempt[]>();
  for (const { liftId, reps, estimateKg, source } of best.values()) {
    const pr = prRulesCurrentPr(records.filter((r) => r.movementId === liftId && r.reps === reps));
    if (!pr || estimateKg.lessThan(pr.loadKg.plus(PRS_TO_ATTEMPT_STEP))) continue;
    const ignored = dismissed.find((d) => d.movementId === liftId && d.reps === reps);
    if (ignored && !estimateKg.greaterThan(ignored.estimateKg)) continue;
    attempts.set(liftId, [...(attempts.get(liftId) ?? []), { reps, prKg: pr.loadKg, estimateKg, source }]);
  }

  return [...attempts]
    .map(([liftId, ofLift]) => ({ liftId, attempts: ofLift.sort((a, b) => a.reps - b.reps) }))
    .sort((a, b) => byGain(liftPrsToAttemptBest(a), liftPrsToAttemptBest(b)) || compareText(a.liftId, b.liftId));
}

/** 1 + reps / 30. */
const epley = (reps: number) => Decimal.of(1).plus(Decimal.of(reps).dividedBy(30));

/** The largest expected gain, then the newest set. */
const byGain = (a: PrToAttempt, b: PrToAttempt) =>
  prToAttemptGain(b).compare(prToAttemptGain(a)) || compareText(b.source.on, a.source.on);

const FORCE = { part: "force", wod: false } as const;

const SOURCES: Readonly<Record<PartType, { readonly part: PrSourcePart; readonly wod: boolean }>> = {
  amrap: { part: "amrap", wod: true },
  for_time: { part: "forTime", wod: true },
  emom: { part: "emom", wod: true },
  accessory: { part: "renfo", wod: false },
  strength: FORCE,
  free_form: FORCE,
  rest: FORCE,
};
