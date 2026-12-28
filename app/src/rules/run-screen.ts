import { Decimal } from "./decimal";
import { partTextDuration } from "./part-text";
import { prAttemptsLowerings } from "./pr-attempts-rules";
import { RUN_RESERVES } from "./run-model";
import type { PlayedStep, RunPlan } from "./run-plan";
import {
  type PlayedSet,
  type RunProgress,
  runBarKg,
  runIsChanged,
  runIsDone,
  runMaxStart,
  runNextPart,
  runPartEnd,
  runSecondsLeft,
  runSets,
  runSteps,
} from "./run-progress";
import { runNumber, runRepsWord } from "./run-text";
import type { RunWords } from "./run-words";
import { wodClockAt, wodClockShown } from "./wod-clock";

// assets/run.js, `renderStep`: what the screen of a step says and offers. The drawings, the bar and its plates included
// (`runLoading`), are for the screen.

/** Where a part stands in the row of parts. */
export type RunPartState = "current" | "done" | "next" | "started" | "todo";

export interface RunPartTab {
  readonly short: string;
  readonly title: string;
  readonly state: RunPartState;
  readonly isDone: boolean;
  readonly isChanged: boolean;
  /** The word under its letter; null when it is done or changed, which a mark says. */
  readonly word: string | null;
  /** « Force A, en cours, À faire · ajustée ». */
  readonly label: string;
}

/** « À faire », « à finir » or « Terminée », and « ajustée » when it is not done as planned. */
export function runPartStatus({ run }: RunWords, plan: RunPlan, progress: RunProgress, i: number): string {
  const part = progress.parts[i];
  const status = run(!part || part.step === 0 ? "Run.State.Todo" : "Run.State.Started");
  const said = part && runIsDone(part) ? run("Run.State.Done") : status;
  return runIsChanged(plan, progress, i) ? `${said} · ${run("Run.State.Changed")}` : said;
}

export function runPartTabs(words: RunWords, plan: RunPlan, progress: RunProgress): readonly RunPartTab[] {
  const { run } = words;
  const next = runNextPart(progress);
  return progress.parts.map((part, i): RunPartTab => {
    const { short = "", title = "" } = plan.parts[i] ?? {};
    const [isDone, isChanged] = [runIsDone(part), runIsChanged(plan, progress, i)];
    const state =
      i === progress.part ? "current" : isDone ? "done" : i === next ? "next" : part.step > 0 ? "started" : "todo";
    const word =
      state === "current"
        ? run("Run.State.Current")
        : state === "next"
          ? run("Run.State.Next")
          : state === "started"
            ? run("Run.State.Started")
            : null;
    const place = state === "current" || state === "next" ? word : null;
    const label = [title, place, runPartStatus(words, plan, progress, i)].filter((said) => said !== null).join(", ");
    return { short, title, state, isDone, isChanged, word: isDone || isChanged ? null : word, label };
  });
}

/** A round of a part: one slice for each of its sets, in the colour of its skillset. */
export interface RunRound {
  readonly isCurrent: boolean;
  readonly sets: readonly { readonly skillset: string | null; readonly isDone: boolean }[];
}

/** The rounds of a step's part and what they say, « Tour 2 sur 5 »; null when it has one. */
export function runRounds({ run }: RunWords, plan: RunPlan, progress: RunProgress) {
  const sets = runSets(plan, progress);
  const at = progress.parts[progress.part]?.step ?? 0;
  const { round = 0, rounds, clock } = sets[at]?.step ?? {};
  // A WOD done several times is one step: `runInterval`.
  if (!rounds || clock) return null;
  return {
    label: run("Run.RoundOf", String(round), String(rounds)),
    rounds: Array.from({ length: rounds }, (_, r): RunRound => {
      const own = sets.map((set, i) => ({ ...set, isDone: i < at && !set.progress.skipped }));
      return {
        isCurrent: round === r + 1,
        sets: own
          .filter(({ step }) => step.kind !== "rest" && step.round === r + 1)
          .map(({ step, isDone }) => ({ skillset: step.skillset, isDone })),
      };
    }),
  };
}

const kilograms = (loadKg: Decimal, pair: boolean) => `${pair ? "2 × " : ""}${runNumber(loadKg)} kg`;

/** What a set asks, « 5 reps · 100 kg », with its corrections. */
export function runPlanned(words: RunWords, { step, reps, loadKg }: PlayedSet): string {
  const said = [
    reps ? `${reps} ${runRepsWord(words, step.side)}` : step.isMax ? words.run("Run.Max.Line") : null,
    loadKg && kilograms(loadKg, step.pair),
    step.seconds ? partTextDuration(step.seconds) : null,
    step.kind === "free" ? null : step.detail || null,
  ];
  return said.filter((text) => text !== null).join(" · ");
}

/** The same for a set as it is done: a variant is told by its reps and its box. */
function asDone(words: RunWords, set: PlayedSet): string {
  if (!set.isVariant) return runPlanned(words, set);
  const reps = `${set.reps ?? 0} ${runRepsWord(words, set.side)}`;
  return set.boxCm ? `${reps} · ${runNumber(set.boxCm)} cm` : reps;
}

/** A number and its unit that never part at the end of a line. */
const unbroken = (text: string) => text.replace(/(\d) (?=kg|cm)|× /g, (found) => found.replace(" ", "\u00a0"));

/** An answer to the reps left: "5+", and what a screen reader says of it. */
export interface RunReserve {
  readonly reserve: number;
  readonly text: string;
  readonly label: string;
}

/** A number to correct with − and +. */
export interface RunStepper {
  /** "–" for a load that the plan does not give. */
  readonly value: string;
  readonly unit: string;
  readonly isChanged: boolean;
}

/** What to do after a failed attempt of a PR session. */
export interface RunAdvice {
  readonly title: string;
  readonly text: string;
  /** Null after a set tried again already, or lowered. */
  readonly retry: string | null;
  readonly lower: readonly { readonly loadKg: Decimal; readonly text: string }[];
  readonly stop: string;
}

export interface RunStepView {
  readonly title: string;
  /** « À toi », « Récupère », « Prêt ? »… */
  readonly phase: string;
  /** Null for a rest that its countdown tells. */
  readonly name: string | null;
  /** The text of a part in words, what a WOD asks, or what goes with the reps. */
  readonly target: string;
  /** For a variant: « Variante 2 sur 7 », and the way back to the planned movement. */
  readonly variant: { readonly position: string; readonly back: string } | null;
  readonly reps: RunStepper | null;
  readonly load: RunStepper | null;
  /** The load to draw on the bar. */
  readonly barLoadKg: Decimal | null;
  /** The reps are those of each side: the smaller number is noted. */
  readonly isSided: boolean;
  /** The rungs next to the set on its ladder. */
  readonly easier: string | null;
  readonly harder: string | null;
  readonly hint: string | null;
  readonly advice: RunAdvice | null;
  /** The answers to the reps left, when they are asked. */
  readonly reserves: readonly RunReserve[] | null;
  readonly canStopSearch: boolean;
  /** During the rest between two parts: the next one and its movements. */
  readonly setUp: { readonly part: number; readonly title: string; readonly movements: readonly string[] } | null;
  readonly next: { readonly name: string; readonly detail: string } | null;
  /** The main button; `isTimer` when it starts a timer. */
  readonly main: {
    readonly text: string;
    readonly isTimer: boolean;
    /** A set in max with no rep noted yet. */
    readonly isWaiting?: true;
  } | null;
  readonly canFail: boolean;
  /** For a WOD whose clock was launched, its only control: whether it is paused. */
  readonly clock: { readonly isPaused: boolean } | null;
  /** Null for a WOD. */
  readonly controls: {
    readonly isPaused: boolean;
    readonly canUndo: boolean;
    readonly canAddTime: boolean;
    readonly canSkip: boolean;
  } | null;
}

export function runStepView(words: RunWords, plan: RunPlan, progress: RunProgress): RunStepView {
  const { run } = words;
  const part = progress.parts[progress.part];
  const { title = "", searches = false } = plan.parts[progress.part] ?? {};
  const sets = runSets(plan, progress);
  const current = part && sets[part.step];
  if (!part || !current) throw new RangeError("The part is done");
  const { step, reps, loadKg, isVariant, boxCm, rung } = current;
  const { asks, paused, preparing } = part;
  const isRest = step.kind === "rest";
  const isWod = step.kind === "wod";
  const isLaunched = part.leftSeconds !== null;
  // Its clock ran out, and its part was opened again to go back to its score.
  const isOver = isWod && isLaunched && part.endsAt === null && Math.ceil(part.leftSeconds ?? 0) === 0;
  const isTimed = step.kind === "timed" || isWod;
  const isCorrectable = !isRest && asks === null;
  const side = step.reps === null && !step.isMax ? null : current.side;
  const shown = step.isMax ? (reps ?? runMaxStart(plan, progress)) : reps;
  const following = runNextPart(progress);

  const phase = () => {
    if (asks === "advice") return run("Run.Failed");
    if (asks === "reserve") return run("Run.SetDone");
    if (isOver) return run("Run.State.Done");
    if (paused) return run("Run.Phase.Paused");
    if (preparing) return run("Run.Phase.Ready");
    return run(isRest ? "Run.Phase.Rest" : "Run.Phase.Go");
  };
  const target = () => {
    // Once a WOD is launched, the room is for its time.
    if (isRest || (isWod && isLaunched)) return "";
    if (step.isMax) return [run("Run.Max"), boxCm && `${runNumber(boxCm)} cm`].filter(Boolean).join(" · ");
    if (step.target && !isVariant) {
      const { minReps, maxReps } = step.target;
      const aim = run("Run.Target", String(minReps), String(maxReps), runRepsWord(words, side));
      return [aim, step.detail].filter(Boolean).join(" · ");
    }
    if (side !== null) return unbroken(asDone(words, current));
    if (isVariant) return boxCm ? `${runNumber(boxCm)} cm` : "";
    return step.detail;
  };
  const main = () => {
    if (preparing) return run("Run.Now");
    if (isRest) return run("Run.Continue");
    if (isTimed && !isLaunched) return run("Run.Start");
    if (isTimed) return run(isWod ? "Run.WodDone" : "Run.Finished");
    return run("Run.SetDone");
  };
  const next = () => {
    // The rest between two parts already says what follows it.
    if (step.betweenParts || asks !== null) return null;
    // A lift that ends with this set leads to none of those planned after it.
    const after = part.step + 1 < runPartEnd(part) ? sets[part.step + 1] : undefined;
    if (after) {
      const { seconds } = after.step;
      const rest = seconds ? partTextDuration(seconds) : "";
      return { name: after.step.name, detail: after.step.kind === "rest" ? rest : runPlanned(words, after) };
    }
    const name = isWod && following === null ? run("Run.Score.Title") : `${run("Run.PartEnd")} ${title}`;
    if (following === null) return { name, detail: run("Run.ThenRecap") };
    return { name, detail: `${run("Run.Then")} ${plan.parts[following]?.title ?? ""}` };
  };
  const setUp = () => {
    if (!step.betweenParts || following === null) return null;
    const names = runSteps(plan, progress, following).filter((s) => s.kind !== "rest");
    return {
      part: following,
      title: `${run("Run.Then")} ${plan.parts[following]?.title ?? ""}`,
      movements: [...new Set(names.map((s) => s.name))],
    };
  };

  return {
    title,
    phase: phase(),
    name: isRest && step.seconds !== null ? null : current.name,
    target: target(),
    variant:
      isVariant && rung !== null
        ? {
            position: run("Run.Scale.Position", String(rung + 1), String(step.rungs?.length ?? 0)),
            back: run("Run.Scale.Back", step.name),
          }
        : null,
    reps:
      isCorrectable && shown !== null
        ? { value: String(shown), unit: runRepsWord(words, current.side), isChanged: !step.isMax && reps !== step.reps }
        : null,
    load:
      isCorrectable && step.loadable && !isVariant
        ? {
            value: loadKg ? runNumber(loadKg) : "–",
            unit: step.pair ? "kg × 2" : "kg",
            isChanged: loadKg !== null && !(step.loadKg?.equals(loadKg) ?? false),
          }
        : null,
    barLoadKg: isCorrectable && step.loadable && !isVariant && step.usesBar && loadKg?.greaterThan(0) ? loadKg : null,
    isSided: isCorrectable && side !== null,
    easier: step.rungs?.[(rung ?? 0) - 1]?.name ?? null,
    harder: step.rungs?.[(rung ?? 0) + 1]?.name ?? null,
    hint: asks === null ? hintOf(words, step, searches) : null,
    advice: asks === "advice" && loadKg ? adviceOf(words, step, loadKg, Decimal.of(runBarKg(plan, progress))) : null,
    reserves: asks === "reserve" ? runReserves(words) : null,
    canStopSearch: searches && asks === null && (step.searchAdds !== null || (isRest && step.added !== null)),
    setUp: setUp(),
    next: next(),
    main:
      asks === null
        ? {
            text: main(),
            isTimer: !isRest && (preparing || (isTimed && !isLaunched)),
            ...(step.isMax && shown === 0 && { isWaiting: true as const }),
          }
        : null,
    canFail: step.isForce && asks === null,
    clock: isWod && isLaunched && !isOver ? { isPaused: paused } : null,
    controls: isWod
      ? null
      : {
          isPaused: paused,
          canUndo: sets.some((set, i) => i < part.step && set.step.kind !== "rest"),
          canAddTime: isRest && Boolean(step.seconds),
          canSkip: isCorrectable,
        },
  };
}

const MOST_RESERVE = RUN_RESERVES.length - 1;

/** "3", or "5+" for the last answer. */
export const reserveText = (reserve: number) => (reserve === MOST_RESERVE ? `${reserve}+` : String(reserve));

/** The answers to the reps left, the fewest first. */
export const runReserves = (words: RunWords): readonly RunReserve[] =>
  RUN_RESERVES.map((reserve) => ({ reserve, text: reserveText(reserve), label: reserveLabel(words, reserve) }));

const reserveLabel = ({ run }: RunWords, reserve: number) => {
  if (reserve === MOST_RESERVE) return run("Run.Search.AriaMax");
  return run(reserve > 1 ? "Run.Search.AriaMany" : "Run.Search.Aria", String(reserve));
};

/** Why a set has its load: a retry, a lighter one, or where the search of a first max is. */
function hintOf({ run }: RunWords, step: PlayedStep, searches: boolean): string | null {
  if (step.isMax) return run("Run.Max.Hint");
  if (step.added?.how === "retry") return run("Run.Failed.RetryHint");
  if (step.added?.how === "lowered") return run("Run.Failed.LowerHint");
  if (!searches || step.kind !== "set") return null;
  if (step.added?.moreKg) return run("Run.Search.Added", runNumber(step.added.moreKg));
  return run(step.searchAdds ? "Run.Search.First" : "Run.Search.Warmup");
}

/** A retry that fails again, or a lighter load that does, offers no retry. */
function adviceOf({ run }: RunWords, { added }: PlayedStep, loadKg: Decimal, barKg: Decimal): RunAdvice {
  const isTried = added !== null;
  const load = runNumber(loadKg);
  return {
    title: run("Run.Failed.Attempt", load),
    text: run(isTried ? "Run.Failed.AdviceRetried" : "Run.Failed.Advice"),
    retry: isTried ? null : run("Run.Failed.Retry", load),
    lower: prAttemptsLowerings(loadKg, barKg).map((option) => ({
      loadKg: option.loadKg,
      text: run("Run.Failed.Lower", runNumber(option.loadKg), runNumber(option.percent)),
    })),
    stop: run("Run.Failed.Stop"),
  };
}

/** What the timer of the step shows: "1:30", or the seconds alone while getting ready; null for a step without one. */
export function runTimerText(plan: RunPlan, progress: RunProgress, now: number): string | null {
  const part = progress.parts[progress.part];
  if (!part) return null;
  const step = runSteps(plan, progress)[part.step];
  if (!step?.seconds) return null;
  const left = runSecondsLeft(part, now) ?? step.maxSeconds ?? step.seconds;
  if (part.preparing) return String(left);
  return partTextDuration(step.clock ? wodClockShown(step.clock, left) : left);
}

/** « Intervalle 4 sur 10 », or « Tour 2 sur 3 » of an AMRAP done several times. */
export interface RunInterval {
  readonly what: "interval" | "round";
  /** From 1. */
  readonly at: number;
  readonly of: number;
}

/** Where the clock of the step is; null for a step without intervals. */
export function runInterval(plan: RunPlan, progress: RunProgress, now: number): RunInterval | null {
  const part = progress.parts[progress.part];
  if (!part) return null;
  const clock = runSteps(plan, progress)[part.step]?.clock;
  if (!clock?.intervals) return null;
  const left = part.preparing ? null : runSecondsLeft(part, now);
  const isEmom = plan.parts[progress.part]?.part.type === "emom";
  return {
    what: isEmom ? "interval" : "round",
    at: wodClockAt(clock, left ?? clock.seconds).interval,
    of: clock.intervals.length,
  };
}
