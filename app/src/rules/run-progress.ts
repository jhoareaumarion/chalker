import { Decimal } from "./decimal";
import { KILOGRAMS_MAX } from "./kilograms";
import { PR_ATTEMPTS_RETRY_REST_SECONDS } from "./pr-attempts-rules";
import {
  newRunScore,
  RUN_SEARCH_RESTS,
  type RunDone,
  type RunScore,
  type RunWod,
  runScoreFields,
  type WodPart,
} from "./run-model";
import type { PlayedStep, RunPlan, RunPlanPart } from "./run-plan";
import { amrapPartMaxUnit } from "./session";
import { SESSION_INPUT_MAX_COUNT } from "./session-fields";
import { type FormError, sessionInputScore } from "./session-input";
import { stepsSecondsOf } from "./steps-rules";
import { type WodClock, wodClockAt, wodClockScore } from "./wod-clock";

// assets/run.js: a run, one step at a time. The progress is all that is kept on the phone; every function here gives the
// next one. A timer is kept as the instant it ends, never counted: the app can be stopped and opened again. `now` is in ms
// since 1970.

/** What was done at a step. Null stands for the plan. */
export interface StepProgress {
  /** For a step the run added, what it is; null for one of the plan. */
  readonly added: AddedStep | null;
  readonly skipped: boolean;
  readonly reps: number | null;
  readonly loadKg: Decimal | null;
  /** The seconds a loaded hold was held. */
  readonly heldSeconds: number | null;
  readonly failed: boolean;
  /** The reps in reserve said after a set of the search of a first max, or after the last one of a movement. */
  readonly reserve: number | null;
  /** The rung of its ladder it is done at, when it is not the planned one. */
  readonly rung: number | null;
  /** The seconds the clock of a WOD had run when it was stopped. A progress kept before #1120 has none. */
  readonly clockSeconds?: number | null;
}

/** A step the run added after a set, which it is like but for this. */
export type AddedStep =
  | { readonly how: "rest"; readonly seconds: number }
  | { readonly how: "retry" | "lowered"; readonly loadKg: Decimal; readonly reps: number | null }
  | { readonly how: "search"; readonly loadKg: Decimal; readonly moreKg: Decimal };

export interface PartProgress {
  /** The step being done; as many as the part has once it is done. */
  readonly step: number;
  /** One for each step, those added included. */
  readonly steps: readonly StepProgress[];
  /** The step the part ends at when its lift was ended early; the sets after it are neither done nor missing. */
  readonly cut: number | null;
  /** What is left of the timer when it does not run, to the millisecond; null without one. */
  readonly leftSeconds: number | null;
  /** When the timer ends, in ms since 1970; null when it does not run. */
  readonly endsAt: number | null;
  readonly paused: boolean;
  /** The timer is the countdown before an effort. */
  readonly preparing: boolean;
  /** A done part opened to correct it: left as it was, it stays done. */
  readonly reopened: boolean;
  /** What the athlete is asked after a set: what to do after a failed attempt, or the reps left. */
  readonly asks: "advice" | "reserve" | null;
}

export type RunScreen = "start" | "step" | "score" | "end" | "duration";

export interface RunProgress {
  readonly screen: RunScreen;
  /** The part being done, from 0. */
  readonly part: number;
  readonly startedAt: number | null;
  /** The bar chosen for this run; null for the one of the athlete. */
  readonly barKg: number | null;
  /** The duration of the session typed on the summary. */
  readonly durationMinutes: number | null;
  /** The scores as typed, by the position of the part. */
  readonly scores: Readonly<Record<number, RunScore>>;
  readonly parts: readonly PartProgress[];
}

const newStep = (added: AddedStep | null = null): StepProgress => ({
  added,
  skipped: false,
  reps: null,
  loadKg: null,
  heldSeconds: null,
  failed: false,
  reserve: null,
  rung: null,
  clockSeconds: null,
});

/** Without a timer, and not away. */
const NO_TIMER = { leftSeconds: null, endsAt: null, paused: false, preparing: false } as const;

/** A run that is not begun. */
export const newRunProgress = ({ parts }: RunPlan): RunProgress => ({
  screen: "start",
  part: 0,
  startedAt: null,
  barKg: null,
  durationMinutes: null,
  scores: Object.fromEntries(parts.flatMap(({ wod }) => (wod ? [[wod.part.position, runScoreStart(wod)]] : []))),
  parts: parts.map(({ steps }) => ({
    ...NO_TIMER,
    step: 0,
    steps: steps.map(() => newStep()),
    cut: null,
    reopened: false,
    asks: null,
  })),
});

/** What a score starts with. */
export function runScoreStart({ part, tiles, sum, setRounds }: RunWod): RunScore {
  if (part.type === "for_time") return newRunScore({ outcome: "finished" });
  if (part.type === "emom") {
    return newRunScore({ totalReps: sum > 0 && sum <= SESSION_INPUT_MAX_COUNT ? String(sum) : "" });
  }
  // Its score is one number.
  if (amrapPartMaxUnit(part)) return newRunScore({ rounds: "0", extraReps: "" });
  const isTiled = tiles.some((tile) => tile.count > 0);
  return newRunScore({
    rounds: setRounds === null ? "" : String(setRounds),
    ...(isTiled ? { lastRoundState: "partial", lastRound: tiles.map(() => null) } : { extraReps: "" }),
  });
}

/**
 * The progress kept on the phone, when the app is opened again: another run when it does not fit the plan. After a refused
 * save, or on a part that is done, it opens on the first screen.
 */
export function runRestore(plan: RunPlan, kept: RunProgress | null, isRefused = false): RunProgress {
  const fits =
    kept?.parts.length === plan.parts.length &&
    plan.parts.every((part, i) => kept.parts[i]?.steps.filter((s) => s.added === null).length === part.steps.length);
  if (!kept || !fits) return newRunProgress(plan);
  const isOver = kept.screen === "step" && runIsDone(partAt(kept));
  return isRefused || isOver ? { ...kept, screen: "start" } : kept;
}

// --- The steps of a part ---

function partAt(progress: RunProgress, i = progress.part): PartProgress {
  const part = progress.parts[i];
  if (!part) throw new RangeError(`The run has no part ${i}`);
  return part;
}

function planAt(plan: RunPlan, i: number): RunPlanPart {
  const part = plan.parts[i];
  if (!part) throw new RangeError(`The plan has no part ${i}`);
  return part;
}

/** The steps of a part, those the run added in their place. */
export function runSteps(plan: RunPlan, progress: RunProgress, i = progress.part): readonly PlayedStep[] {
  const planned = planAt(plan, i).steps.values();
  const steps: PlayedStep[] = [];
  let set: PlayedStep | undefined;
  for (const { added } of partAt(progress, i).steps) {
    const step = added ? set && addedStep(added, set, plan.restName) : planned.next().value;
    if (!step) throw new RangeError(`The part ${i} has not the steps of its plan`);
    steps.push(step);
    if (step.kind !== "rest") set = step;
  }
  return steps;
}

/** An added step, from the set it follows. */
function addedStep(added: AddedStep, set: PlayedStep, restName: string): PlayedStep {
  switch (added.how) {
    case "rest":
      return {
        kind: "rest",
        name: restName,
        detail: "",
        reps: null,
        side: null,
        loadKg: null,
        loadable: false,
        pair: false,
        usesBar: false,
        isForce: false,
        isWarmup: false,
        isAttempt: false,
        searchAdds: null,
        seconds: added.seconds,
        clock: null,
        maxSeconds: null,
        cost: added.seconds,
        betweenParts: false,
        betweenSets: false,
        round: 1,
        rounds: null,
        skillset: null,
        rungs: null,
        rung: null,
        added: { how: "rest", moreKg: null },
      };
    case "search":
      return { ...set, loadKg: added.loadKg, added: { how: "search", moreKg: added.moreKg } };
    case "retry":
    case "lowered":
      return { ...set, loadKg: added.loadKg, reps: added.reps, added: { how: added.how, moreKg: null } };
  }
}

/** A step as it is done: the plan, until it is corrected. */
export interface PlayedSet {
  readonly step: PlayedStep;
  readonly progress: StepProgress;
  /** The movement, or the variant in its place. */
  readonly name: string;
  readonly reps: number | null;
  /** The load of the planned movement: a variant has none. */
  readonly loadKg: Decimal | null;
  readonly side: string | null;
  readonly rung: number | null;
  readonly isVariant: boolean;
  /** The height of the box of a variant done on one. */
  readonly boxCm: Decimal | null;
}

/** The steps of a part as they are done. A load that was changed holds for the later sets of the same movement. */
export function runSets(plan: RunPlan, progress: RunProgress, i = progress.part): readonly PlayedSet[] {
  const { steps: done } = partAt(progress, i);
  const steps = runSteps(plan, progress, i);
  return steps.map((step, index): PlayedSet => {
    const own = done[index] ?? newStep();
    const variant = own.rung === null ? undefined : step.rungs?.[own.rung];
    return {
      step,
      progress: own,
      name: variant?.name ?? step.name,
      reps: own.reps ?? step.reps,
      loadKg: loadOf(steps, done, index),
      side: variant ? variant.side : step.side,
      rung: variant ? own.rung : step.rung,
      isVariant: variant !== undefined,
      boxCm: variant?.isBox ? plan.settings.boxCm : null,
    };
  });
}

function loadOf(steps: readonly PlayedStep[], done: readonly StepProgress[], index: number): Decimal | null {
  const step = steps[index];
  const own = done[index]?.loadKg ?? null;
  // An added set has its own load, and gives none to the sets planned after it.
  if (own || !step || step.added) return own ?? step?.loadKg ?? null;
  const changed = done.findLastIndex(
    ({ loadKg }, j) => j < index && loadKg !== null && !steps[j]?.added && steps[j]?.name === step.name,
  );
  return done[changed]?.loadKg ?? step.loadKg;
}

/** The step where a part ends. */
export const runPartEnd = ({ cut, steps }: PartProgress) => cut ?? steps.length;

export const runIsDone = (part: PartProgress) => part.step >= runPartEnd(part);

/** Whether a part is not done as it was planned. */
export const runIsChanged = (plan: RunPlan, progress: RunProgress, i: number) =>
  runSets(plan, progress, i).some(
    ({ step, progress: own, reps, loadKg, isVariant }) =>
      own.skipped ||
      isVariant ||
      own.failed ||
      (own.reserve !== null && !step.isRated) ||
      step.added !== null ||
      (step.kind !== "rest" &&
        ((!step.isMax && reps !== step.reps) ||
          (step.loadKg !== null && loadKg !== null && !loadKg.equals(step.loadKg)))),
  ) || partAt(progress, i).cut !== null;

/** The next part left to do; the ones before it are not looked for. */
export function runNextPart({ parts, part }: RunProgress): number | null {
  const next = parts.findIndex((p, i) => i > part && !runIsDone(p));
  return next < 0 ? null : next;
}

/** The last step before this one that is not a rest. */
function workBefore(steps: readonly PlayedStep[], index: number): number | null {
  const found = steps.findLastIndex((step, i) => i < index && step.kind !== "rest");
  return found < 0 ? null : found;
}

// --- The timer ---

/** The seconds left, read from the clock so that a phone asleep loses nothing; null without a timer. */
export const runSecondsLeft = ({ endsAt, leftSeconds }: PartProgress, now: number): number | null =>
  endsAt === null ? leftSeconds && Math.ceil(leftSeconds) : Math.max(0, Math.ceil((endsAt - now) / 1000));

const started = (part: PartProgress, seconds: number, now: number): PartProgress => ({
  ...part,
  leftSeconds: seconds,
  endsAt: now + Math.round(seconds * 1000),
  paused: false,
});

const frozen = (part: PartProgress, now: number): PartProgress =>
  part.endsAt === null
    ? part
    : { ...part, leftSeconds: Math.max(0, part.endsAt - now) / 1000, endsAt: null, paused: true };

/** A loaded hold is timed for up to its longest: how long it was held judges its load. */
const effort = (part: PartProgress, step: PlayedStep, now: number): PartProgress => ({
  ...started(part, step.maxSeconds ?? step.seconds ?? 0, now),
  preparing: false,
});

/** The timer that runs, and all that its sounds need: what a timer in the background is given. */
export interface RunTimer {
  readonly endsAt: number;
  /** The whole seconds of the step, or of the countdown, whatever was given or taken since. */
  readonly seconds: number;
  /** A short sound for each of the last seconds. */
  readonly countdownSeconds: number;
  /** The seconds left when a loaded hold has lasted what was planned: the rest is a bonus. */
  readonly bonusAt: number | null;
  /** The clock of a WOD, once its countdown is over: `wodClockAt` says its interval, `wodClockShown` what it shows. */
  readonly clock: WodClock | null;
}

/** Null when no timer runs. */
export function runTimer(plan: RunPlan, progress: RunProgress): RunTimer | null {
  const { endsAt, preparing, step: index } = partAt(progress);
  const step = runSteps(plan, progress)[index];
  if (progress.screen !== "step" || endsAt === null || !step?.seconds) return null;
  const { countdownSeconds } = plan.settings;
  if (preparing) return { endsAt, seconds: countdownSeconds, countdownSeconds, bonusAt: null, clock: null };
  const { seconds, maxSeconds, clock } = step;
  const bonusAt = maxSeconds ? maxSeconds - seconds : null;
  return { endsAt, seconds: maxSeconds ?? seconds, countdownSeconds, bonusAt, clock };
}

/** The seconds left of a timer that warn of its end. */
const WARN_AT = 10;

/**
 * The sound of a second, once: "count" in the countdown, "warn" near the end. At 0 what comes next starts, "go". Each
 * interval of a WOD sounds as a timer of its own.
 */
export function runTimerSound(timer: RunTimer, left: number): "count" | "warn" | "go" | null {
  if (left <= 0) return "go";
  const { clock } = timer;
  if (clock) {
    if (clock.isOpen) return null;
    const { interval, ...own } = wodClockAt(clock, left);
    if (interval > 1 && own.left === own.seconds) return "go";
    return runTimerSound({ ...timer, seconds: own.seconds, clock: null }, own.left);
  }
  if (left <= timer.countdownSeconds) return "count";
  return (left === WARN_AT && timer.seconds > WARN_AT) || left === timer.bonusAt ? "warn" : null;
}

// --- From a step to the next ---

const withPart = (progress: RunProgress, change: (part: PartProgress) => PartProgress): RunProgress => ({
  ...progress,
  parts: progress.parts.map((part, i) => (i === progress.part ? change(part) : part)),
});

const patched = (progress: RunProgress, patch: Partial<PartProgress>): RunProgress =>
  withPart(progress, (part) => ({ ...part, ...patch }));

/** Changes what was done at a step of the part, the one being done unless another is given. */
const patchedStep = (progress: RunProgress, patch: Partial<StepProgress>, index = partAt(progress).step): RunProgress =>
  withPart(progress, (part) => ({
    ...part,
    steps: part.steps.map((step, i) => (i === index ? { ...step, ...patch } : step)),
  }));

/** The step being done. */
export function runCurrent(plan: RunPlan, progress: RunProgress): PlayedSet {
  const current = runSets(plan, progress)[partAt(progress).step];
  if (!current) throw new RangeError("The part is done");
  return current;
}

/** Comes to the step of the part: a rest starts by itself, an effort waits for the athlete. */
function entered(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  const next = patched(progress, NO_TIMER);
  const part = partAt(next);
  const step = runIsDone(part) ? undefined : runSteps(plan, next)[part.step];
  // Nothing to set up when no part follows, the later ones being done already.
  if (step?.betweenParts && runNextPart(next) === null) {
    return entered(plan, patched(next, { step: part.step + 1 }), now);
  }
  const { seconds } = step ?? {};
  return step?.kind === "rest" && seconds ? withPart(next, (p) => started(p, seconds, now)) : next;
}

/** A done part that was opened and left as it was is done again. */
const closed = (progress: RunProgress): RunProgress => {
  const part = partAt(progress);
  return part.reopened ? patched(progress, { ...NO_TIMER, step: runPartEnd(part), reopened: false }) : progress;
};

/** Opens a part where it was left; a done one at its last set. */
function opened(plan: RunPlan, progress: RunProgress, i: number, now: number): RunProgress {
  const left = withPart(closed(progress), (part) => frozen(part, now));
  const next: RunProgress = { ...left, part: i, screen: "step" };
  const part = partAt(next);
  if (!runIsDone(part)) return next;
  const last = workBefore(runSteps(plan, next), part.step);
  // A search stopped before its first set has none to correct: it goes on.
  return last === null
    ? patched(next, { ...NO_TIMER, step: 0, cut: null })
    : patched(next, { ...NO_TIMER, ...clockLeft(plan, next, last), step: last, reopened: true });
}

/** The clock of a WOD that was stopped, where it was: it can go on, or be said done again. */
function clockLeft(plan: RunPlan, progress: RunProgress, index: number): Partial<PartProgress> {
  const seconds = runSteps(plan, progress)[index]?.clock?.seconds;
  const ran = partAt(progress).steps[index]?.clockSeconds ?? null;
  return seconds === undefined || ran === null ? {} : { leftSeconds: seconds - ran, paused: true };
}

/** The WODs that were done, whose score is asked before the summary. */
export const runScoredParts = (plan: RunPlan, { parts }: RunProgress): readonly number[] =>
  plan.parts.flatMap(({ wod }, i) => {
    const part = parts[i];
    return wod && part && runIsDone(part) && !part.steps[0]?.skipped ? [i] : [];
  });

const ending = (plan: RunPlan, progress: RunProgress): RunProgress => ({
  ...progress,
  screen: runScoredParts(plan, progress).length > 0 ? "score" : "end",
});

/** The last set of a part leads to the next part, that of the last one to the scores, then to the summary. */
function leftWhenDone(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  if (!runIsDone(partAt(progress))) return progress;
  const next = runNextPart(progress);
  return next === null ? ending(plan, progress) : opened(plan, progress, next, now);
}

function advanced(plan: RunPlan, progress: RunProgress, now: number, skipped = false): RunProgress {
  const part = partAt(progress);
  const { step } = runCurrent(plan, progress);
  const left = runSecondsLeft(part, now);
  const isHeld = !skipped && step.maxSeconds !== null && left !== null;
  const held = isHeld ? { heldSeconds: Math.max(0, (step.maxSeconds ?? 0) - left) } : {};
  const timed =
    !skipped && step.clock && left !== null ? clockStopped(plan, progress, step.clock.seconds - left) : progress;
  const next = patched(patchedStep(timed, { skipped, ...held }), { step: part.step + 1, reopened: false });
  return leftWhenDone(plan, entered(plan, next, now), now);
}

/** Notes when the clock of the WOD was stopped, and what that says of its score, unless it was stopped there already. */
function clockStopped(plan: RunPlan, progress: RunProgress, seconds: number): RunProgress {
  const { step, steps } = partAt(progress);
  const { wod } = planAt(plan, progress.part);
  if (!wod || steps[step]?.clockSeconds === seconds) return progress;
  return runTypeScore(
    patchedStep(progress, { clockSeconds: seconds }),
    wod.part.position,
    wodClockScore(wod.part, seconds),
  );
}

/** What a move gives. `starts` when what follows begins at once, with the sound "go". */
export interface RunMove {
  readonly progress: RunProgress;
  readonly starts: boolean;
}

/** A timer has run out, or its rest is passed. */
function finished(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  const { step } = runCurrent(plan, progress);
  // The clock of a WOD runs from the end of its countdown, whenever that is seen.
  if (partAt(progress).preparing) {
    return withPart(progress, (part) => effort(part, step, step.clock ? (part.endsAt ?? now) : now));
  }
  const next = advanced(plan, progress, now);
  // A new part waits for the athlete: it may not be set up yet.
  if (step.kind !== "rest" || step.betweenParts || next.screen !== "step" || runIsDone(partAt(next))) return next;
  // The countdown of the rest has already announced the effort that follows it.
  const { step: following } = runCurrent(plan, next);
  return following.kind === "timed" ? withPart(next, (part) => effort(part, following, now)) : next;
}

/**
 * To call about ten times a second, and when the app is opened again. A timer that ran out leads to what comes next, which
 * starts now, however long ago that was.
 */
export function runTick(plan: RunPlan, progress: RunProgress, now: number): RunMove {
  if (progress.screen !== "step") return { progress, starts: false };
  const { step } = runCurrent(plan, progress);
  if (!step.seconds || runSecondsLeft(partAt(progress), now) !== 0) return { progress, starts: false };
  // The clock of a WOD that ran out, whose part was opened again.
  if (step.clock && partAt(progress).endsAt === null) return { progress, starts: false };
  return { progress: finished(plan, progress, now), starts: true };
}

// --- After the app was stopped ---

/** What the athlete is told when a run goes on after the app was stopped, with the movement of a timed effort. */
export type RunStopped =
  | { readonly what: "restGoesOn" | "restOver" | "countdownOver"; readonly name: null }
  | { readonly what: "wodGoesOn" | "wodOver"; readonly name: WodPart["type"] }
  | { readonly what: "effortGoesOn" | "effortOver"; readonly name: string };

export interface RunResumed {
  readonly progress: RunProgress;
  /** Null when no timer was running. */
  readonly stopped: RunStopped | null;
}

/**
 * The app alone: a run found again once the app was stopped (#1115, decision D). A timer that has not run out goes on. One
 * that has is over, and nothing starts by itself after it, unlike `runTick`: a timed effort waits for its button and a
 * rest is paused at its full time. A loaded hold counts for the time planned: how long it was held is not known.
 *
 * `isAsleep` when the app was not stopped, only frozen with the phone locked: the WOD whose clock was launched before that
 * has begun at the end of its countdown.
 */
export function runResume(plan: RunPlan, progress: RunProgress, now: number, isAsleep = false): RunResumed {
  const part = partAt(progress);
  if (progress.screen !== "step" || part.endsAt === null || runIsDone(part)) return { progress, stopped: null };
  const { step, name } = runCurrent(plan, progress);
  const isRest = step.kind === "rest";
  if (part.preparing && step.clock && isAsleep) return runResume(plan, finished(plan, progress, now), now);
  // A few seconds that nobody counted.
  if (part.preparing) return { progress: patched(progress, NO_TIMER), stopped: { what: "countdownOver", name: null } };
  const wod = planAt(plan, progress.part).wod?.part.type;
  const isWod = step.clock !== null && wod !== undefined;
  if (runSecondsLeft(part, now) !== 0) {
    if (isWod) return { progress, stopped: { what: "wodGoesOn", name: wod } };
    return { progress, stopped: isRest ? { what: "restGoesOn", name: null } : { what: "effortGoesOn", name } };
  }
  const left = step.maxSeconds === null ? 0 : step.maxSeconds - (step.seconds ?? 0);
  const next = advanced(
    plan,
    withPart(progress, (p) => ({ ...p, endsAt: null, leftSeconds: left })),
    now,
  );
  const after = next.screen === "step" ? withPart(next, (p) => frozen(p, now)) : next;
  if (isWod) return { progress: after, stopped: { what: "wodOver", name: wod } };
  return {
    progress: after,
    stopped: isRest ? { what: "restOver", name: null } : { what: "effortOver", name },
  };
}

/** The clock of the phone was moved by `by` ms: the timer and the start of the run move with it. */
export const runMoveClock = (progress: RunProgress, by: number): RunProgress => ({
  ...progress,
  startedAt: progress.startedAt === null ? null : progress.startedAt + by,
  parts: progress.parts.map((part) => (part.endsAt === null ? part : { ...part, endsAt: part.endsAt + by })),
});

// --- What the athlete does ---

/** « Commencer », or « Reprendre »: the first part that is not done. */
export function runBegin(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  const begun = { ...progress, startedAt: progress.startedAt ?? now };
  const first = progress.parts.findIndex((part) => !runIsDone(part));
  return first < 0 ? ending(plan, begun) : opened(plan, begun, first, now);
}

/** Opens a part, in any order. */
export const runOpen = (plan: RunPlan, progress: RunProgress, i: number, now: number): RunProgress =>
  opened(plan, { ...progress, startedAt: progress.startedAt ?? now }, i, now);

/** Back to the parts. */
export const runHome = (progress: RunProgress, now: number): RunProgress => ({
  ...withPart(closed(progress), (part) => frozen(part, now)),
  screen: "start",
});

/** Pauses, or goes on. During a set no timer runs: it only says that the athlete is away. */
export const runPause = (progress: RunProgress, now: number): RunProgress =>
  withPart(progress, (part) => {
    if (!part.paused) return part.endsAt === null ? { ...part, paused: true } : frozen(part, now);
    if (part.leftSeconds === null) return { ...part, paused: false };
    // The clock of a WOD that goes on makes its part one to finish again.
    const isClock = (part.steps[part.step]?.clockSeconds ?? null) !== null;
    return { ...started(part, part.leftSeconds, now), ...(isClock && { reopened: false }) };
  });

/** Gives a rest 15 seconds more. */
export const runMore = (progress: RunProgress, now: number): RunProgress =>
  withPart(progress, (part) => {
    const seconds = (runSecondsLeft(part, now) ?? 0) + 15;
    return part.paused ? { ...part, leftSeconds: seconds } : started(part, seconds, now);
  });

/** The reps a set in max starts from: those of the set before of its movement, 0 for the first one. */
export function runMaxStart(plan: RunPlan, progress: RunProgress): number {
  const sets = runSets(plan, progress);
  const { step: at } = partAt(progress);
  const name = sets[at]?.step.name;
  const before = sets.findLast(
    ({ step, progress: own, reps }, i) => i < at && step.isMax && step.name === name && !own.skipped && reps !== null,
  );
  return before?.reps ?? 0;
}

/** The main button: it ends a set or a rest, starts an effort after its countdown, or asks the reps left. */
export function runMain(plan: RunPlan, progress: RunProgress, now: number): RunMove {
  const part = partAt(progress);
  const { step, reps } = runCurrent(plan, progress);
  const { countdownSeconds } = plan.settings;
  const quiet = (next: RunProgress) => ({ progress: next, starts: false });
  if (step.kind === "rest") {
    // Passing a rest goes to its countdown; pressed again, to its end.
    return step.seconds && (runSecondsLeft(part, now) ?? 0) > countdownSeconds
      ? quiet(withPart(progress, (p) => started(p, countdownSeconds, now)))
      : { progress: finished(plan, progress, now), starts: true };
  }
  if (part.preparing) return { progress: withPart(progress, (p) => effort(p, step, now)), starts: true };
  if ((step.kind === "timed" || step.clock) && part.leftSeconds === null) {
    // A WOD timed again is one to finish, whatever its first clock said.
    const next = step.clock ? patched(patchedStep(progress, { clockSeconds: null }), { reopened: false }) : progress;
    return quiet(withPart(next, (p) => ({ ...started(p, countdownSeconds, now), preparing: true })));
  }
  const said = step.isMax ? (reps ?? runMaxStart(plan, progress)) : null;
  // A set in max waits for its reps.
  if (said === 0) return quiet(progress);
  const noted = said === null ? progress : patchedStep(progress, { reps: said });
  const back = patched(noted, { paused: false });
  return quiet(step.searchAdds ? patched(back, { asks: "reserve" }) : advanced(plan, back, now));
}

export const runSkip = (plan: RunPlan, progress: RunProgress, now: number): RunProgress =>
  advanced(plan, progress, now, true);

/** Takes back all that a set led to: the sets added after it, and the end of the lift. */
const withoutAdded = (progress: RunProgress, index: number): RunProgress =>
  withPart(progress, (part) => {
    const next = part.steps.findIndex((step, i) => i > index && step.added === null);
    const after = next < 0 ? part.steps.length : next;
    return { ...part, cut: null, steps: part.steps.filter((_, i) => i <= index || i >= after) };
  });

/** Back to the last set done or skipped, over the rest, to do it again. */
export function runUndo(plan: RunPlan, progress: RunProgress): RunProgress {
  const part = partAt(progress);
  // A set waiting for an answer is taken back first.
  if (part.asks === "advice") return patchedStep(patched(progress, { asks: null }), { failed: false });
  if (part.asks === "reserve") return patched(progress, { asks: null });
  const previous = workBefore(runSteps(plan, progress), part.step);
  if (previous === null) return progress;
  const undone = patched(withoutAdded(progress, previous), { ...NO_TIMER, step: previous, reopened: false });
  const planned = runSteps(plan, undone);
  // The reps in reserve of a movement are asked again with the answer given.
  const reserveOf = (step: StepProgress, i: number) => (planned[i]?.isRated ? step.reserve : null);
  return withPart(undone, (p) => ({
    ...p,
    ...undoneClock(plan, undone, previous),
    steps: p.steps.map((step, i) =>
      i < previous ? step : { ...step, skipped: false, failed: false, reserve: reserveOf(step, i) },
    ),
  }));
}

/** A WOD said done too soon goes on from there; one whose clock ran out is done again. */
function undoneClock(plan: RunPlan, progress: RunProgress, index: number): Partial<PartProgress> {
  const back = clockLeft(plan, progress, index);
  return back.leftSeconds ? back : {};
}

/** Adds sets after the one being done, in place of those it led to before. With `ends`, the lift ends after them. */
function inserted(progress: RunProgress, added: readonly AddedStep[], ends: boolean): RunProgress {
  const index = partAt(progress).step;
  return withPart(withoutAdded(progress, index), (part) => ({
    ...part,
    asks: null,
    cut: ends ? index + 1 + added.length : null,
    steps: part.steps.toSpliced(index + 1, 0, ...added.map(newStep)),
  }));
}

/** A Force set failed. An attempt of a PR session asks what to do; it ends the search of a first max; any other is noted. */
export function runFail(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  const { step } = runCurrent(plan, progress);
  const failed = patchedStep(patched(progress, { paused: false }), { failed: true });
  if (step.searchAdds) return advanced(plan, inserted(failed, [], true), now);
  return step.isAttempt ? patched(failed, { asks: "advice" }) : advanced(plan, failed, now);
}

const RETRY_REST: AddedStep = { how: "rest", seconds: PR_ATTEMPTS_RETRY_REST_SECONDS };

/** The same load once more after a rest; the attempts planned after it are kept. */
export function runRetry(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  const { reps, loadKg } = runCurrent(plan, progress);
  if (!loadKg) return progress;
  return advanced(plan, inserted(progress, [RETRY_REST, { how: "retry", loadKg, reps }], false), now);
}

/** A lighter load, one of `prAttemptsLowerings`, which ends the lift. */
export function runLower(plan: RunPlan, progress: RunProgress, loadKg: Decimal, now: number): RunProgress {
  const { reps } = runCurrent(plan, progress);
  return advanced(plan, inserted(progress, [RETRY_REST, { how: "lowered", loadKg, reps }], true), now);
}

/** The lift ends with the failed set. */
export const runEndLift = (plan: RunPlan, progress: RunProgress, now: number): RunProgress =>
  advanced(plan, inserted(progress, [], true), now);

/**
 * The reps left after a set of the search, 0 to 5. The next set of 3 comes after its rest, with the load of that answer; the
 * search ends when it is the max, or when the bar could not hold more.
 */
export function runReserve(plan: RunPlan, progress: RunProgress, reserve: number, now: number): RunProgress {
  const { step, loadKg } = runCurrent(plan, progress);
  const moreKg = step.searchAdds?.[reserve];
  const seconds = RUN_SEARCH_RESTS[reserve];
  if (!moreKg || !loadKg || seconds === undefined) return progress;
  const answered = patchedStep(progress, { reserve });
  const next = loadKg.plus(moreKg);
  const isOver = moreKg.equals(0) || next.greaterThan(KILOGRAMS_MAX);
  const added: AddedStep[] = isOver
    ? []
    : [
        { how: "rest", seconds },
        { how: "search", loadKg: next, moreKg },
      ];
  return advanced(plan, inserted(answered, added, isOver), now);
}

/** The athlete stops the search where it is: the set not done yet is left, and what was found is kept. */
export function runStopSearch(plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  const { step } = partAt(progress);
  return leftWhenDone(plan, patched(progress, { ...NO_TIMER, cut: step, reopened: false }), now);
}

/** The last set of a movement, whose reps in reserve are asked; null without an answer. */
export interface RatedSet {
  readonly part: number;
  readonly index: number;
  readonly name: string;
  readonly reserve: number | null;
}

/** What was not done as asked says nothing of its movement. */
const isRatedDone = ({ step, progress: own, reps, isVariant }: PlayedSet) =>
  step.isRated === true && !own.skipped && !isVariant && reps !== 0;

/**
 * The questions to ask now (ADR 0075): on a rest, those of the movements that ended since the one before; on the summary,
 * those that no rest followed. None waits for its answer.
 */
export function runRatedSets(plan: RunPlan, progress: RunProgress): readonly RatedSet[] {
  const { screen, part: current } = progress;
  if (screen !== "step" && screen !== "end") return [];
  return progress.parts.flatMap((part, i) => {
    if (screen === "step" && i !== current) return [];
    const sets = runSets(plan, progress, i);
    return sets.flatMap((set, index): RatedSet[] => {
      if (index >= part.step || !isRatedDone(set)) return [];
      const rest = sets.findIndex(({ step }, j) => j > index && step.kind === "rest");
      const isNow =
        screen === "step"
          ? rest === part.step
          : // The rest before the next part was not taken when none was left.
            rest < 0 || (i === current && sets[rest]?.step.betweenParts === true);
      return isNow ? [{ part: i, index, name: set.step.name, reserve: set.progress.reserve }] : [];
    });
  });
}

/** Says the reps in reserve of one of `runRatedSets`, 0 to 5; null takes the answer back. */
export const runRate = (
  progress: RunProgress,
  { part, index }: Pick<RatedSet, "part" | "index">,
  reserve: number | null,
): RunProgress => ({
  ...progress,
  parts: progress.parts.map((own, i) =>
    i === part ? { ...own, steps: own.steps.map((step, j) => (j === index ? { ...step, reserve } : step)) } : own,
  ),
});

/** One rung easier (-1) or harder (1) along the ladder of the set. */
export function runScale(plan: RunPlan, progress: RunProgress, by: -1 | 1): RunProgress {
  const { step, rung } = runCurrent(plan, progress);
  const next = (rung ?? 0) + by;
  if (rung === null || !step.rungs?.[next]) return progress;
  return patchedStep(progress, { rung: next === step.rung ? null : next });
}

/** Back to the planned movement. */
export const runUnscale = (progress: RunProgress): RunProgress => patchedStep(progress, { rung: null });

/** One rep less (-1) or more (1) at the set. */
export function runChangeReps(plan: RunPlan, progress: RunProgress, by: -1 | 1): RunProgress {
  const { step, reps: said } = runCurrent(plan, progress);
  const reps = said ?? (step.isMax ? runMaxStart(plan, progress) : null);
  return reps === null ? progress : patchedStep(progress, { reps: Math.max(0, reps + by) });
}

const LOAD_STEP = Decimal.of("2.5");
const FIRST_LOAD = Decimal.of("12.5");
const NO_LOAD = Decimal.of(0);

export const runBarKg = (plan: RunPlan, { barKg }: RunProgress) => barKg ?? plan.settings.barKg;

/** 2.5 kg less (-1) or more (1). Without a load, the first press gives 12.5 kg, or the empty bar for a hold of it. */
export function runChangeLoad(plan: RunPlan, progress: RunProgress, by: -1 | 1): RunProgress {
  const { step, loadKg } = runCurrent(plan, progress);
  if (!loadKg) {
    const isBarHeld = step.maxSeconds !== null && step.usesBar;
    return patchedStep(progress, { loadKg: isBarHeld ? Decimal.of(runBarKg(plan, progress)) : FIRST_LOAD });
  }
  const changed = loadKg.plus(LOAD_STEP.times(by));
  return patchedStep(progress, { loadKg: changed.lessThan(0) ? NO_LOAD : changed });
}

export const runChooseBar = (progress: RunProgress, barKg: number): RunProgress => ({ ...progress, barKg });

// --- The scores and the summary ---

/** Changes the score of a WOD, by the position of its part. */
export const runTypeScore = (progress: RunProgress, position: number, typed: Partial<RunScore>): RunProgress => ({
  ...progress,
  scores: { ...progress.scores, [position]: { ...(progress.scores[position] ?? newRunScore()), ...typed } },
});

/** The fields of a time typed as digits, "13:42" or 1342 being 13 and 42. */
export function runScoreTime(time: string): Pick<RunScore, "timeMinutes" | "timeSeconds"> {
  if (time === "") return { timeMinutes: "", timeSeconds: "" };
  const seconds = stepsSecondsOf(time);
  return { timeMinutes: String(Math.trunc(seconds / 60)), timeSeconds: String(seconds % 60) };
}

/** The extra reps of an AMRAP as its tiles are typed; 0 on a full round, or while a tile is not a number. */
export function runScoreExtra({ lastRoundState, lastRound }: RunScore, { tiles }: RunWod): number {
  if (lastRoundState === "full") return 0;
  const typed = tiles.flatMap(({ count }, i) => (count > 0 ? [(lastRound[i] ?? "").trim()] : []));
  return typed.every((done) => /^[0-9]{0,5}$/.test(done)) ? typed.reduce((sum, done) => sum + Number(done), 0) : 0;
}

/** What is wrong with the scores of the WODs done, the first error of each: `runScoreError` says it. */
export const runCheckScores = (
  plan: RunPlan,
  progress: RunProgress,
  newId: () => string,
): readonly { readonly part: number; readonly error: FormError }[] =>
  runScoredParts(plan, progress).flatMap((i) => {
    const { wod } = planAt(plan, i);
    const score = wod && (progress.scores[wod.part.position] ?? newRunScore());
    const [error] = score ? sessionInputScore(wod.part, runScoreFields(score), newId).errors : [];
    return error ? [{ part: i, error }] : [];
  });

/** To the summary, once `runCheckScores` finds nothing. */
export const runToSummary = (progress: RunProgress): RunProgress => ({ ...progress, screen: "end" });

export const runToScores = (progress: RunProgress): RunProgress => ({ ...progress, screen: "score" });

/** Corrects the duration of the session, on a screen of its own: `durationOpensOn` gives what it opens on. */
export const runToDuration = (progress: RunProgress): RunProgress => ({ ...progress, screen: "duration" });

export const runTypeDuration = (progress: RunProgress, minutes: number | null): RunProgress => ({
  ...progress,
  durationMinutes: minutes,
  screen: "end",
});

/** The minutes since the start of the run; null for one that was not begun, or kept for more than a day. */
export function runMinutes({ startedAt }: RunProgress, now: number): number | null {
  const minutes = startedAt === null ? 0 : Math.round((now - startedAt) / 60_000);
  return minutes >= 1 && minutes <= 1440 ? minutes : null;
}

/** The steps done, by their place in `sessionRunSteps`: the rests between parts and between Force sets are not among them. */
export function runResults(plan: RunPlan, progress: RunProgress): readonly RunDone[] {
  let next = 0;
  return progress.parts.flatMap((part, i) =>
    runSets(plan, progress, i).flatMap((set, index): RunDone[] => {
      const { step, progress: own } = set;
      if (step.betweenParts || step.betweenSets) return [];
      const extra = step.added !== null;
      // An added set is told by the step it follows.
      const place = extra ? next - 1 : next++;
      if (step.kind === "rest" || index >= part.step || own.skipped) return [];
      const { reps, isVariant, name } = set;
      return [
        {
          step: place,
          extra,
          reps,
          loadKg: set.loadKg,
          seconds: own.heldSeconds,
          failed: own.failed,
          reserve: step.isRated && !isRatedDone(set) ? null : own.reserve,
          movement: isVariant ? name : null,
        },
      ];
    }),
  );
}

// --- The time of the whole run ---

export interface RunGauge {
  /** In planned seconds, not those of the clock. */
  readonly spent: number;
  /** Null while a first max is searched: how long it takes is not known. */
  readonly total: number | null;
  /** When the run should end, in ms since 1970: being late pushes it back, a set passed brings it forward. */
  readonly endsAt: number | null;
}

/** Null for a run without a planned time. */
export function runGauge(plan: RunPlan, progress: RunProgress, now: number): RunGauge | null {
  const cost = (steps: readonly PlayedStep[]) => steps.reduce((sum, step) => sum + step.cost, 0);
  let [total, spent] = [0, 0];
  for (const [i, part] of progress.parts.entries()) {
    const steps = runSteps(plan, progress, i);
    const current = steps[part.step];
    const left = runSecondsLeft(part, now);
    total += cost(steps.slice(0, runPartEnd(part)));
    spent += cost(steps.slice(0, part.step));
    if (current?.seconds && !part.preparing && left !== null) {
      const used = (current.maxSeconds ?? current.seconds) - left;
      // Without a cap, a For Time has no planned time.
      spent += Math.min(current.clock ? current.cost : current.seconds, Math.max(0, used));
    }
  }
  if (total === 0) return null;
  const isSearching = plan.parts.some(({ searches }, i) => searches && !runIsDone(partAt(progress, i)));
  return isSearching ? { spent, total: null, endsAt: null } : { spent, total, endsAt: now + (total - spent) * 1000 };
}
