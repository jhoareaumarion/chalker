import { LIFT_ESTIMATES_BAR } from "./lift-estimates-rules";
import type { SeedMovement } from "./movement-catalogue";
import {
  PR_ATTEMPTS_ESTIMATE_FIRST_REPS,
  PR_ATTEMPTS_OPEN_REST_SECONDS,
  PR_ATTEMPTS_WARMUP_REST_SECONDS,
  prAttemptsAttemptRest,
  prAttemptsIsAttempt,
} from "./pr-attempts-rules";
import { PRESCRIPTION_DROP_LIFT, PRESCRIPTION_LIFT, RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS } from "./renfo-planner";
import { type StrengthPart, type StrengthSet, strengthPartLiftIds } from "./session";

// ForceRests.cs: the rests a run plays between the sets of a Force part the app proposed. A plan stores its sets only (ADR
// 0045): the rests its page showed are worked out again, from what the part is.

/**
 * The seconds after each set but the last; null for an ordinary Force part, which has no rest. `seed` is the lift of the
 * part, `proposed` whether the session is a Renfo proposed for this lift.
 */
export function forceRestsOf(part: StrengthPart, seed: SeedMovement, proposed: boolean): readonly number[] | null {
  const sets = part.sets.toSorted((a, b) => a.position - b.position);
  const [first, ...next] = sets;
  const last = next.at(-1);
  if (part.times > 1 || !first || !last || strengthPartLiftIds(part).length !== 1) return null;

  if (proposed) {
    const { restSeconds } = seed.drop ? PRESCRIPTION_DROP_LIFT : PRESCRIPTION_LIFT;
    return sets.slice(0, -1).map((s) => (s.isWarmup ? RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS : restSeconds));
  }

  if (part.firstPrSearch || (seed.drop && isFirstSingle(sets))) return next.map(() => PR_ATTEMPTS_OPEN_REST_SECONDS);
  if (!prAttemptsIsAttempt(part)) return null;

  // The ramp of an estimate starts with 3 reps, that of a record with 5; a dropped lift rests as long in both.
  const ofEstimate = first.reps === PR_ATTEMPTS_ESTIMATE_FIRST_REPS;
  const rest = ofEstimate ? PR_ATTEMPTS_OPEN_REST_SECONDS : prAttemptsAttemptRest(seed, last.reps);
  return next.map((s) => (s.isWarmup ? PR_ATTEMPTS_WARMUP_REST_SECONDS : rest));
}

/** The rests chosen by the athlete (ADR 0078), after each set but the last; null for a part timed by its duration. */
export const forceRestsChosen = ({ setRestSeconds, sets, times }: StrengthPart): readonly number[] | null =>
  setRestSeconds === undefined ? null : Array.from({ length: sets.length * times - 1 }, () => setRestSeconds);

/** The first PR of a dropped lift is planned as the empty bar, then one single; it is not a guided search. */
function isFirstSingle([bar, single, ...others]: readonly StrengthSet[]): boolean {
  if (!bar || !single || others.length > 0) return false;
  return bar.isWarmup && bar.loadKg?.equals(LIFT_ESTIMATES_BAR) === true && !single.isWarmup && single.reps === 1;
}
