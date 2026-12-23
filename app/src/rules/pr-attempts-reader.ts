import type { Day } from "./days";
import { type Movement, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import type { PrAttemptDismissal } from "./pr-attempt-dismissal";
import { type LiftPrsToAttempt, type PrToAttempt, prsToAttemptOf } from "./prs-to-attempt";
import type { RepMaxRecord } from "./rep-max-record";
import type { Session } from "./session";
import { compareText } from "./strings";

// PrAttemptsReader.cs of the site: the PRs to attempt as the PR board, the page of a lift and the home page read them.

/** What an athlete has, of any date and any lift. */
export interface PrAttemptsData {
  readonly sessions: readonly Session[];
  readonly records: readonly RepMaxRecord[];
  readonly movements: readonly Movement[];
  readonly dismissals: readonly PrAttemptDismissal[];
}

/**
 * The lifts with a PR to attempt, in the order of `prsToAttemptOf`; `liftId` keeps one lift. A lift that an athlete added
 * has no seed: it is read as a lift that is not dropped.
 */
export function prAttemptsReaderLoad(
  { sessions, records, movements, dismissals }: PrAttemptsData,
  catalogue: MovementCatalogue,
  today: Day,
  liftId: string | null = null,
): readonly LiftPrsToAttempt[] {
  const read = records.filter((r) => liftId === null || r.movementId === liftId);
  const recorded = new Set(read.map((r) => r.movementId));
  const lifts = movements
    .filter((m) => m.isLift && recorded.has(m.id))
    .map((m) => [m.id, movementIsSeeded(m) && movementCatalogueFind(catalogue, m.nameKey)?.drop === true]);
  return prsToAttemptOf(sessions, read, Object.fromEntries(lifts), today, dismissals);
}

/** The earliest plan of today or later that holds a Force set of the lift at one of its rep counts to attempt. */
export function prAttemptsReaderPlanHolding(
  sessions: readonly Session[],
  today: Day,
  liftId: string,
  attempts: readonly PrToAttempt[],
): Session | null {
  const reps = attempts.map((a) => a.reps);
  const [plan] = sessions
    .filter((s) => s.isPlanned && s.performedOn >= today)
    .filter((s) =>
      s.parts.some(
        (p) =>
          p.type === "strength" && p.sets.some((x) => !x.isWarmup && x.movementId === liftId && reps.includes(x.reps)),
      ),
    )
    .sort(
      (a, b) =>
        compareText(a.performedOn, b.performedOn) ||
        compareText(a.performedAt, b.performedAt) ||
        compareText(a.createdAt, b.createdAt) ||
        compareText(a.id, b.id),
    );
  return plan ?? null;
}

/** The lifts whose PR to attempt a set of a WOD of this session raised, with those rep counts: what is told after a save. */
export const prAttemptsReaderRaisedBy = (
  lifts: readonly LiftPrsToAttempt[],
  sessionId: string,
): readonly LiftPrsToAttempt[] =>
  lifts
    .map((lift) => ({
      ...lift,
      attempts: lift.attempts.filter(
        ({ source }) => source.sessionId === sessionId && source.part !== "renfo" && source.part !== "force",
      ),
    }))
    .filter((lift) => lift.attempts.length > 0);
