import { type Day, dayNumber } from "./days";
import type { Decimal } from "./decimal";
import { type LoadKind, loadStepsMaxReps, loadStepsNext, loadStepsRepsAfter } from "./load-steps";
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

// LoadProgression.cs: the load to propose for a movement from what the athlete really lifted. In the app, a movement
// counted in reps goes up in reps, then in load: `loadProgressionOf` (ADR 0075), with some time between two rises of load
// (ADR 0076).

/** The days between two rises of load of a movement: a cautious convention, no study gives one (ADR 0076). */
export const LOAD_RISE_DAYS = 28;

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
 * A hold missed on one of the `heavyDays` (ids of sessions) is not a miss: the session before it tells, or the load stays.
 *
 * The app follows it for holds, power movements, and a session done with several loads. With `today`, a hold that would
 * step up too soon after a rise keeps its load, and `waitDays` tells for how long (ADR 0076).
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
  heavyDays: ReadonlySet<string> = NO_DAYS,
  today: Day | null = null,
): (Load & { readonly waitDays?: number }) | null {
  const kind = { bell, barbell };
  const step = (load: Decimal, move: Move) => (move === 0 ? load : loadStepsNext(load, move, kind, asSite));
  let spared: Load | null = null;
  for (const session of sessions) {
    if (session.adjustment === "lighten") continue;
    const planned = session.plannedSets.filter((p) => p.movementId === movementId && !p.isWarmup);
    const reps = planned.flatMap((p) => p.reps ?? []);
    // A loaded hold has no reps: its sets are timed. One planned without its load tells the load chosen in the run.
    const held = planned.filter((p) => p.reps === null && p.seconds !== null);
    if (reps.length === 0 && held.length === 0) continue;

    const done = doneOf(session, movements, movementId);
    const top = heaviestOf(done);
    if (!top) continue;

    const next = (move: Move) => ({ loadKg: step(top.loadKg, move), pair: top.pair });
    if (reps.length === 0) {
      const move = heldMove(held);
      const asked = lightestPlanned(held);
      if (heavyDays.has(session.id) && (move === -1 || asked?.greaterThan(top.loadKg))) {
        spared ??= { ...top, loadKg: asked ?? top.loadKg };
        continue;
      }
      const risen = next(move);
      const lifted = () => holdsLifted(sessions, movements, movementId, heavyDays);
      const waitDays = today !== null && move === 1 ? waitOf(lifted(), risen.loadKg, today) : null;
      return waitDays === null ? risen : { ...top, waitDays };
    }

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
  return spared;
}

const NO_DAYS: ReadonlySet<string> = new Set();

/** Why a movement is proposed as it is, since the last time (ADR 0075, section 2). */
export type ProgressionReason =
  /** Every set was done: more reps. */
  | { readonly why: "reps"; readonly more: number }
  /** Every set was at the top of the target: more load. */
  | { readonly why: "up"; readonly moreKg: Decimal; readonly reps: number }
  /** Under the target twice in a row: less load. */
  | { readonly why: "down"; readonly lessKg: Decimal }
  /** 0 or 1 rep in reserve. */
  | { readonly why: "reserve"; readonly reserve: number }
  /** At the top, too soon after the last rise of load: the days left (ADR 0076). */
  | { readonly why: "wait"; readonly days: number }
  /** At the top, with no load to add. */
  | { readonly why: "top"; readonly reps: number }
  /** `short` of the plan, `missed` the target, or done with `several` loads. */
  | { readonly why: "short" | "missed" | "several" };

/** What a movement is proposed with, from the last time it was done. */
export interface Progression {
  readonly reps: number;
  /** Null for a movement without a load. */
  readonly load: Load | null;
  readonly reason: ProgressionReason;
}

/** What a session tells of a movement counted in reps. */
interface Told {
  readonly session: Session;
  readonly was: Prescription;
  /** The fewest reps planned in a set, and done. */
  readonly planned: number;
  readonly fewest: number;
  /** Every planned set was done. */
  readonly isWhole: boolean;
  /** The heaviest one. */
  readonly load: Load | null;
  readonly isOneLoad: boolean;
  /** Null without an answer. */
  readonly reserve: number | null;
  /** Less than planned was done, on a heavy day: it is not a miss (ADR 0075, section 6). */
  readonly isSpared: boolean;
}

function* toldBy(
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  proposed: Prescription,
  loaded: boolean,
  heavyDays: ReadonlySet<string>,
): Generator<Told> {
  for (const session of sessions) {
    if (session.adjustment === "lighten") continue;
    const planned = session.plannedSets.filter((p) => p.movementId === movementId && !p.isWarmup);
    const reps = planned.flatMap((p) => p.reps ?? []);
    const done = doneOf(session, movements, movementId);
    const load = heaviestOf(done);
    if (reps.length === 0 || done.length === 0 || (load !== null) !== loaded) continue;
    const asked = lightestPlanned(planned);
    const fewest = Math.min(...done.map((s) => s.reps ?? 0));
    const isWhole = done.length >= reps.length;
    const isLess = !isWhole || fewest < Math.min(...reps) || done.some((s) => s.loadKg && asked?.greaterThan(s.loadKg));
    const isSpared = heavyDays.has(session.id) && isLess;
    yield {
      session,
      // Without a load, few reps are those of the athlete's best (ADR 0073), not of strength.
      was: loaded ? plannedWith(reps, proposed) : proposed,
      planned: Math.min(...reps),
      fewest,
      isWhole,
      // The one planned, whatever was lifted that day.
      load: isSpared && load && asked ? { ...load, loadKg: asked } : load,
      isOneLoad: load === null || done.every((s) => s.loadKg?.equals(load.loadKg)),
      reserve: planned.findLast((p) => p.repsInReserve !== undefined)?.repsInReserve ?? null,
      isSpared,
    };
  }
}

/** The next one that is not spared. */
function nextOf(told: Generator<Told>): Told | null {
  for (let next = told.next(); !next.done; next = told.next()) if (!next.value.isSpared) return next.value;
  return null;
}

/** The last time, of the same prescription; a spared one only when no other before it is. Null when none tells anything. */
function lastOf(told: Generator<Told>, proposed: Prescription): Told | null {
  const first = told.next();
  if (first.done) return null;
  const isAlike = (one: Told | null) => one !== null && prescriptionEquals(one.was, proposed);
  const last = first.value.isSpared ? nextOf(told) : first.value;
  if (isAlike(last)) return last;
  return first.value.isSpared && isAlike(first.value) ? first.value : null;
}

const bottomOf = ({ was, planned }: Told) => Math.min(was.minReps, planned);

/**
 * The reps and the load that follow the last plan in which the athlete did a movement counted in reps, in the app: one
 * rep more when it went well, up to the top of the target, then one step of load (ADR 0075, section 2), once 28 days have
 * passed since the last rise (ADR 0076). A power movement and a hold follow `loadProgressionNext`.
 *
 * `loaded` reads the sessions done with a load, else those done without one. `heavyDays` are the ids of those done on a
 * heavy day: what was missed there does not count. Null when none tells anything, or when the
 * last one was planned with another prescription.
 */
export function loadProgressionOf(
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  kind: LoadKind,
  proposed: Prescription,
  loaded: boolean,
  today: Day,
  heavyDays: ReadonlySet<string> = NO_DAYS,
): Progression | null {
  const told = toldBy(sessions, movements, movementId, proposed, loaded, heavyDays);
  const last = lastOf(told, proposed);
  if (!last) return null;
  const { was, planned, fewest, load, reserve } = last;
  const most = load ? loadStepsMaxReps(was, load.loadKg, kind) : was.maxReps;
  const same = (reason: ProgressionReason, reps = planned): Progression => ({
    reps: Math.min(reps, most),
    load,
    reason,
  });

  const waitBefore = (heavier: Decimal) =>
    waitOf(setsLifted(sessions, movements, movementId, proposed, heavyDays), heavier, today);

  if (last.isSpared) return same({ why: fewest < bottomOf(last) ? "missed" : "short" });
  if (!last.isOneLoad) {
    const { bell, barbell } = kind;
    const found = loadProgressionNext([last.session], movements, movementId, bell, barbell, proposed);
    const held = same({ why: "several" });
    // Every set at the top, whatever its load, is a step up all the same.
    const isUp = load !== null && found?.loadKg.greaterThan(load.loadKg) === true;
    const days = isUp ? waitBefore(found.loadKg) : null;
    if (days !== null) return same({ why: "wait", days }, most);
    return {
      ...held,
      load: found ?? load,
      reps: isUp ? loadStepsRepsAfter(was, most, load.loadKg, found.loadKg) : held.reps,
    };
  }

  if (fewest < bottomOf(last)) {
    const before = nextOf(told);
    const isTwice =
      load !== null &&
      before?.load?.loadKg.equals(load.loadKg) === true &&
      before.isOneLoad &&
      prescriptionEquals(before.was, was) &&
      before.fewest < bottomOf(before);
    const lower = isTwice ? loadStepsNext(load.loadKg, -1, kind) : null;
    if (!load || !lower?.lessThan(load.loadKg)) return same({ why: "missed" });
    return {
      reps: Math.min(Math.max(planned, was.minReps), was.maxReps),
      load: { ...load, loadKg: lower },
      reason: { why: "down", lessKg: load.loadKg.minus(lower) },
    };
  }

  if (!last.isWhole || (fewest < planned && fewest < most)) return same({ why: "short" });
  if (fewest < most) {
    if (reserve !== null && reserve < 2) return same({ why: "reserve", reserve }, fewest);
    return same({ why: "reps", more: 1 }, fewest + 1);
  }
  // At the top, one rep in reserve is enough.
  if (reserve === 0) return same({ why: "reserve", reserve }, most);
  const heavier = load && loadStepsNext(load.loadKg, 1, kind);
  if (!load || !heavier?.greaterThan(load.loadKg)) return same({ why: "top", reps: most }, most);
  const days = waitBefore(heavier);
  if (days !== null) return same({ why: "wait", days }, most);
  return {
    reps: loadStepsRepsAfter(was, most, load.loadKg, heavier),
    load: { ...load, loadKg: heavier },
    reason: { why: "up", moreKg: heavier.minus(load.loadKg), reps: most },
  };
}

/**
 * The reps and the load of the last time a movement was done as `reps` of today plan it, for a day that asks for no more:
 * the reps that every set reached, or those planned when one did not. Null when no session tells them, or when the last
 * one was planned with another prescription.
 */
export function loadProgressionLast(
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  kind: LoadKind,
  reps: number,
  loaded: boolean,
  heavyDays: ReadonlySet<string>,
): Pick<Progression, "reps" | "load"> | null {
  const proposed = loaded ? plannedWith([reps], PRESCRIPTION_BASE) : PRESCRIPTION_BASE;
  const last = lastOf(toldBy(sessions, movements, movementId, proposed, loaded, heavyDays), proposed);
  if (!last) return null;
  const { was, planned, fewest, isWhole, load } = last;
  const most = load ? loadStepsMaxReps(was, load.loadKg, kind) : was.maxReps;
  return { reps: Math.min(isWhole ? Math.max(planned, fewest) : planned, most), load };
}

/** The load of the last time a loaded hold was done; null when no session tells it. */
export function loadProgressionLastHold(
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  heavyDays: ReadonlySet<string>,
): Load | null {
  let spared: Load | null = null;
  for (const session of sessions) {
    if (session.adjustment === "lighten") continue;
    const held = session.plannedSets.filter((p) => p.movementId === movementId && !p.isWarmup && p.seconds !== null);
    const top = held.length > 0 ? heaviestOf(doneOf(session, movements, movementId)) : null;
    if (!top) continue;
    const asked = lightestPlanned(held);
    if (!heavyDays.has(session.id) || !asked?.greaterThan(top.loadKg)) return top;
    spared ??= { ...top, loadKg: asked };
  }
  return spared;
}

/** The heaviest load a movement was done with in a session. */
interface Lifted {
  readonly on: Day;
  readonly loadKg: Decimal;
  /** The heaviest planned; null when the plan had none. */
  readonly askedKg: Decimal | null;
}

/**
 * What was lifted in the sessions whose planned sets of the movement are `counts`, the most recent first. A load lowered
 * for the nights or on a heavy day is left out: going back to the usual one is no rise.
 */
const liftedIn = (
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  heavyDays: ReadonlySet<string>,
  counts: (planned: readonly PlannedSet[]) => boolean,
): readonly Lifted[] =>
  sessions.flatMap((session) => {
    if (session.adjustment === "lighten") return [];
    const planned = session.plannedSets.filter((p) => p.movementId === movementId && !p.isWarmup);
    const load = counts(planned) ? heaviestOf(doneOf(session, movements, movementId)) : null;
    if (!load) return [];
    const askedKg = heaviestPlanned(planned);
    if (heavyDays.has(session.id) && askedKg?.greaterThan(load.loadKg)) return [];
    return [{ on: session.performedOn, loadKg: load.loadKg, askedKg }];
  });

/** Of the same prescription only: the loads of base and of strength are not on one scale. */
const setsLifted = (
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  proposed: Prescription,
  heavyDays: ReadonlySet<string>,
) =>
  liftedIn(sessions, movements, movementId, heavyDays, (planned) => {
    const reps = planned.flatMap((p) => p.reps ?? []);
    return reps.length > 0 && prescriptionEquals(plannedWith(reps, proposed), proposed);
  });

const holdsLifted = (
  sessions: readonly Session[],
  movements: Movements,
  movementId: string,
  heavyDays: ReadonlySet<string>,
) =>
  liftedIn(
    sessions,
    movements,
    movementId,
    heavyDays,
    (planned) => planned.every((p) => p.reps === null) && planned.some((p) => p.seconds !== null),
  );

/**
 * The days left before this load may be proposed; null when it may be now. The last rise is the last session done with a
 * heavier load than the one before it, or than its plan for the first one. A load already lifted the last time is no rise.
 */
function waitOf(lifted: readonly Lifted[], next: Decimal, today: Day): number | null {
  if (!lifted[0] || !next.greaterThan(lifted[0].loadKg)) return null;
  const rise = lifted.find(({ loadKg, askedKg }, i) => {
    const before = lifted[i + 1]?.loadKg ?? askedKg;
    return before !== null && loadKg.greaterThan(before);
  });
  if (!rise) return null;
  const left = LOAD_RISE_DAYS - (dayNumber(today) - dayNumber(rise.on));
  return left > 0 ? left : null;
}

const heaviestPlanned = (sets: readonly PlannedSet[]): Decimal | null =>
  sets.flatMap(({ loadKg }) => (loadKg?.greaterThan(0) ? [loadKg] : [])).toSorted((a, b) => b.compare(a))[0] ?? null;

const lightestPlanned = (sets: readonly PlannedSet[]): Decimal | null =>
  sets.flatMap(({ loadKg }) => (loadKg?.greaterThan(0) ? [loadKg] : [])).toSorted((a, b) => a.compare(b))[0] ?? null;

/** The working sets of a movement in the Renfo parts of a session. */
const doneOf = (session: Session, movements: Movements, movementId: string) =>
  sessionRunSteps(session, movements).filter(
    (s) => s.movementId === movementId && s.part.type === "accessory" && !s.part.isWarmup && s.line?.isWarmup !== true,
  );

type Move = -1 | 0 | 1;

export interface Load {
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
