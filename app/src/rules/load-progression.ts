import type { Decimal } from "./decimal";
import { loadStepsMaxReps, loadStepsNext } from "./load-steps";
import type { Movements } from "./movement";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_POWER,
  PRESCRIPTION_STRENGTH,
  type Prescription,
  prescriptionEquals,
  RENFO_PLANNER_HOLD_SECONDS,
  RENFO_PLANNER_MAX_HOLD_SECONDS,
} from "./renfo-planner";
import type { PlannedSet, Session } from "./session";
import type { RunStep } from "./session-run";
import { sessionRunSteps } from "./session-run-steps";
import type { StandardKind } from "./standards";

// LoadProgression.cs: the load to propose for a movement from what the athlete really lifted.

/**
 * The load that follows the last plan in which the athlete did the movement: the heaviest whose sets all reached the
 * bottom of the target, a step up from the heaviest when every planned set reached the top, a step down from the lightest
 * when each load has a set short of the bottom. The target is that of the prescription it was planned with. Only the
 * working sets of Renfo parts count: a Force part aims at other reps.
 *
 * A session whose loads were lightened before its run tells nothing (#1366): the one before it does.
 *
 * The site always starts from the heaviest load, and steps down when any set was short: an accepted difference (#1350).
 * Its steps are others too, and so is the top of the target when the next load is far (load-steps.ts): `asSite`.
 *
 * `sessions` are the plans done, the most recent first. `bell` is the list the load is taken from, for a dumbbell or a
 * kettlebell. Null when no session tells anything, or when the last that does was planned with another prescription than
 * `proposed`: the load then starts again from the 1RM.
 */
export function loadProgressionNext(
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  bell: StandardKind | null,
  barbell: boolean,
  proposed: Prescription,
  asSite = false,
): { readonly loadKg: Decimal; readonly pair: boolean } | null {
  const kind = { bell, barbell };
  const step = (load: Decimal, move: Move) => (move === 0 ? load : loadStepsNext(load, move, kind, asSite));
  for (const session of sessions) {
    if (session.adjustment === "lighten") continue;
    const planned = session.plannedSets.filter((p) => p.movementId === movementId && !p.isWarmup);
    const reps = planned.flatMap((p) => p.reps ?? []);
    // A loaded hold has no reps: its sets are timed. One planned without its load tells the load chosen in the run.
    const held = planned.filter((p) => p.reps === null && p.seconds !== null);
    if (reps.length === 0 && held.length === 0) continue;

    const done = sessionRunSteps(session, movements).filter(
      (s) =>
        s.movementId === movementId && s.part.type === "accessory" && !s.part.isWarmup && s.line?.isWarmup !== true,
    );
    const top = heaviestOf(done);
    if (!top) continue;

    const next = (move: Move) => ({ loadKg: step(top.loadKg, move), pair: top.pair });
    if (reps.length === 0) return next(heldMove(held));

    const was = plannedWith(reps, proposed);
    if (!prescriptionEquals(was, proposed)) return null;
    // A power load stays at its share of the 1RM, so that the bar stays fast: it never steps.
    if (prescriptionEquals(was, PRESCRIPTION_POWER)) return next(0);
    const short = done.filter((s) => s.reps !== null && s.reps < was.minReps);
    if (short.length === 0) {
      const most = loadStepsMaxReps(was, top.loadKg, kind, asSite);
      const reached = done.length >= reps.length && done.every((s) => s.reps !== null && s.reps >= most);
      return next(reached ? 1 : 0);
    }
    const missed = (load: Decimal) => short.some((s) => s.loadKg?.equals(load));
    const kept = heaviestOf(done.filter((s) => s.loadKg !== null && !missed(s.loadKg)));
    if (kept) return kept;
    const lightest = lightestOf(done) ?? top;
    return { loadKg: step(lightest.loadKg, -1), pair: lightest.pair };
  }
  return null;
}

type Move = -1 | 0 | 1;

interface Load {
  readonly loadKg: Decimal;
  readonly pair: boolean;
}

const loadsOf = (steps: readonly RunStep[]): readonly Load[] =>
  steps.flatMap(({ loadKg, pair }) => (loadKg?.greaterThan(0) ? [{ loadKg, pair }] : []));

/** The first of the heaviest steps that have a load. */
const heaviestOf = (steps: readonly RunStep[]): Load | null =>
  loadsOf(steps).toSorted((a, b) => b.loadKg.compare(a.loadKg))[0] ?? null;

const lightestOf = (steps: readonly RunStep[]): Load | null =>
  loadsOf(steps).toSorted((a, b) => a.loadKg.compare(b.loadKg))[0] ?? null;

/** Up when every set was held for the longest time, down when one was held for less than planned; null is not timed. */
function heldMove(sets: readonly PlannedSet[]): Move {
  if (sets.some((s) => s.heldSeconds !== null && s.heldSeconds < RENFO_PLANNER_HOLD_SECONDS)) return -1;
  return sets.every((s) => s.heldSeconds !== null && s.heldSeconds >= RENFO_PLANNER_MAX_HOLD_SECONDS) ? 1 : 0;
}

/**
 * The prescription a movement was planned with, which nothing stores: power for one that is proposed so, as it always is;
 * else strength when its sets had at most the top reps of strength; else base.
 */
function plannedWith(reps: readonly number[], proposed: Prescription): Prescription {
  if (prescriptionEquals(proposed, PRESCRIPTION_POWER)) return PRESCRIPTION_POWER;
  return Math.max(...reps) <= PRESCRIPTION_STRENGTH.maxReps ? PRESCRIPTION_STRENGTH : PRESCRIPTION_BASE;
}
