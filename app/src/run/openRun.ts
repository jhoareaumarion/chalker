import { catalogues } from "../catalogues";
import { timeZone } from "../clock";
import { type DraftKeeper, draftKeeper, forgotten, runDraft } from "../data/sessionDrafts";
import { allRecords } from "../data/shared";
import { isOnScreen } from "../onScreen";
import type { Athlete } from "../rules/athlete";
import { automaticPrsApply } from "../rules/automatic-prs";
import type { Decimal } from "../rules/decimal";
import { isHeavyDay, type Rise, risesHeld } from "../rules/heavy-day";
import type { Movements } from "../rules/movement";
import { renfoPlannerSkillsets } from "../rules/renfo-planner-rules";
import type { RepMaxRecord } from "../rules/rep-max-record";
import {
  type AdjustedRun,
  type RunAdjustment,
  type RunBlock,
  type RunProblem,
  type RunScore,
  runAdjust,
  runBlocks,
  runSave,
} from "../rules/run-model";
import { type RunPlan, runPlanOf, runProgressKey } from "../rules/run-plan";
import {
  newRunProgress,
  type RatedSet,
  type RunProgress,
  type RunStopped,
  type RunTimer,
  runBegin,
  runChangeLoad,
  runChangeReps,
  runCheckScores,
  runChooseBar,
  runCurrent,
  runEndLift,
  runFail,
  runHome,
  runLower,
  runMain,
  runMore,
  runMoveClock,
  runOpen,
  runPause,
  runRate,
  runReserve,
  runResults,
  runResume,
  runRetry,
  runScale,
  runSkip,
  runStopSearch,
  runTick,
  runTimer,
  runTimerSound,
  runToDuration,
  runToScores,
  runToSummary,
  runTypeDuration,
  runTypeScore,
  runUndo,
  runUnscale,
} from "../rules/run-progress";
import { runStepView } from "../rules/run-screen";
import { runCatchUp } from "../rules/run-timeline";
import type { Session } from "../rules/session";
import { type Workout, workoutLink } from "../rules/workout";
import { sessionInProgress } from "../sessionInProgress";
import { type Database, type Logbook, remove, save } from "../storage/database";
import { newId } from "../storage/ids";
import { type Feeling, records, sessionFeelings, sessions, workouts } from "../storage/tables";
import { type Store, store } from "../store";
import { cardKey, runCards } from "./cards";
import { isOld, readRun, restoredRun, writeRun } from "./kept";
import { type CardPressed, leaveCards, onCardPressed, showCards } from "./phone";
import { keepScreenOn } from "./screenOn";
import { sounds, unlockSounds, vibrate } from "./sounds";
import { runWords } from "./words";

// The run that is open, outside React: the only source of its step, of the end of its timer and of what can be done. The
// screens draw it and press its buttons. So does its notification (#1122): at each change it is given what it shows and
// when it rings from now on (cards.ts), and its buttons come back here. With the app off screen, the phone rings; the app
// that wakes up catches up with it by the same rule (run-timeline.ts).

export interface RunSource {
  readonly data: Database;
  /** The plan. */
  readonly session: Session;
  readonly movements: Movements;
  readonly athlete: Athlete;
  /** The draft of its run; null when there is none. */
  readonly draft: string | null;
  /** The phone went on with it while the page was not there. */
  readonly isFollowed: boolean;
  /** What a heavy day holds back: `risesOf` the plan. */
  readonly rises: readonly Rise[];
}

/** The plan of the run, once adjusted or not. */
export interface RunSetup {
  readonly adjustment: RunAdjustment | null;
  readonly adjusted: AdjustedRun;
  /** The lines that a heavy day holds at the last time. */
  readonly held: readonly Rise[];
  readonly blocks: readonly RunBlock[];
  readonly plan: RunPlan;
  readonly key: string;
}

export interface RunState extends RunSetup {
  readonly progress: RunProgress;
  /** What went on, or ended, while the app was stopped: until the athlete does something. */
  readonly stopped: RunStopped | null;
  /** Why the progress that was kept is not there. */
  readonly lost: "changed" | "unreadable" | null;
  readonly rpe: number | null;
  /** What was answered before the run; null when nothing was (ADR 0070). A heavy day holds the rise (ADR 0075). */
  readonly feeling: Feeling | null;
  /** The athlete keeps the plan as it is on a heavy day. */
  readonly keepsPlan: boolean;
}

/** What the athlete can do, by the button. */
export type RunPress =
  | "begin"
  | "home"
  | "pause"
  | "more"
  | "main"
  | "skip"
  | "undo"
  | "fail"
  | "retry"
  | "endLift"
  | "stopSearch"
  | "easier"
  | "harder"
  | "unscale"
  | "lessReps"
  | "moreReps"
  | "lessLoad"
  | "moreLoad"
  | "duration"
  | "summary"
  | "score"
  | "scored"
  | { readonly open: number }
  | { readonly lower: Decimal }
  | { readonly reserve: number }
  /** The reps in reserve of a movement that ended; null takes the answer back. */
  | { readonly answer: number | null; readonly of: Pick<RatedSet, "part" | "index"> }
  | { readonly bar: number }
  | { readonly minutes: number }
  /** What is typed of a score, `of` being the position of its part. */
  | { readonly score: Partial<RunScore>; readonly of: number };

/** Those that lead elsewhere: the second tap of a finger that bounced would act on what comes after. */
const MOVES: readonly RunPress[] = [
  "main",
  "pause",
  "skip",
  "undo",
  "fail",
  "retry",
  "endLift",
  "stopSearch",
  "score",
  "scored",
];
const isMove = (press: RunPress) =>
  MOVES.includes(press) || (typeof press === "object" && ("lower" in press || "reserve" in press));

/** The least time between two of them, in ms. */
const BOUNCE = 400;

/** A timer seen so long after its end, in ms, rang for nobody: Android had frozen the app. */
const LATE = 5_000;

/** A beep seen so long after its instant, in ms, was the phone's, which rings while the app is not on screen. */
const RUNG = 300;

export const theRun = store<OpenRun | null>(null);

export type RunSaved =
  | { readonly session: Session; readonly added: readonly RepMaxRecord[]; readonly problem: null }
  | { readonly problem: RunProblem | "gone"; readonly scores: readonly string[] };

export class OpenRun {
  readonly source: RunSource;
  /** The one that the session is in. */
  readonly #logbook: Logbook;
  readonly #state: Store<RunState>;
  readonly state: Pick<Store<RunState>, "get" | "subscribe">;
  /** Moves about ten times a second while the run is on screen: what is drawn of the time follows it. */
  readonly ticks: Pick<Store<number>, "get" | "subscribe">;
  readonly #ticks = store(0);
  readonly #keeper: DraftKeeper;
  #clock = Date.now();
  #moved = Number.NEGATIVE_INFINITY;
  #heard = "";
  #timer: ReturnType<typeof setInterval> | undefined;
  #over = false;
  #endedAt: number | null = null;
  /** The phone plays the cards of the run. */
  #followed: boolean;
  /** The run as the athlete last left it, and when: what came by itself since is worked out again from there. */
  #acted: { progress: RunProgress; at: number };
  #shown = "";
  #unlisten = () => {};

  constructor(source: RunSource) {
    this.source = source;
    this.#logbook = source.data.logbook.get();
    this.#followed = source.isFollowed;
    const { state, acted } = opened(source, Date.now());
    this.#state = store(state);
    this.#acted = acted;
    this.state = this.#state;
    this.ticks = this.#ticks;
    // A progress that could not be written is written with the next step.
    this.#keeper = draftKeeper(source.data, runDraft(source.session.id), source.draft !== null, () => {});
  }

  /** While the page of the run is on screen. */
  start() {
    theRun.set(this);
    sessionInProgress.set(this.source.session.id);
    keepScreenOn(true);
    // A run opened again beeps though nothing was touched: the WebView of the app allows it, a browser does not.
    unlockSounds();
    this.#timer = setInterval(this.#look, 100);
    document.addEventListener("visibilitychange", this.#look);
    addEventListener("pagehide", this.#look);
    this.#unlisten = onCardPressed(this.#pressCard);
    this.#show();
    // What ended while the app was stopped is kept as it was told.
    if (this.#state.get().stopped) this.#keep();
  }

  stop() {
    clearInterval(this.#timer);
    document.removeEventListener("visibilitychange", this.#look);
    removeEventListener("pagehide", this.#look);
    this.#unlisten();
    this.#hide();
    keepScreenOn(false);
    sessionInProgress.set(null);
    if (theRun.get() === this) theRun.set(null);
    // The athlete was told that what was kept is of no use, and leaves without beginning again.
    if (!this.#over && this.#state.get().lost) {
      void this.source.data.writeIn(this.#logbook, forgotten(runDraft(this.source.session.id))).catch(() => {});
    }
  }

  /** Saved or left, or its logbook was replaced by another one. */
  #isOver(): boolean {
    return this.#over || this.source.data.logbook.get() !== this.#logbook;
  }

  /** The timer that runs, with the instant it ends; null when none does. */
  timer(): RunTimer | null {
    const { plan, progress } = this.#state.get();
    return runTimer(plan, progress);
  }

  /** Shows the notification of the run, again when it was swiped away or was not allowed. */
  show() {
    this.#show(true);
  }

  #show(again = false) {
    const { plan, progress } = this.#state.get();
    if (this.#isOver() || progress.startedAt === null) return;
    const cards = runCards(plan, progress, this.#clock);
    // What is typed of a score changes nothing of it.
    const shown = JSON.stringify([cards.cards.map(({ at, ...card }) => card), cards.rings]);
    if (!again && shown === this.#shown) return;
    this.#shown = shown;
    void showCards(this.source.session.id, cards, again).then((followed) => {
      this.#followed = followed;
    });
  }

  #hide() {
    this.#shown = "";
    this.#followed = false;
    leaveCards();
  }

  /**
   * A button of the notification: the press of the screen, at its instant, if its card was then the one of the run. The
   * page may hear of it late, after it caught up with what followed: a pause pressed in a rest is still a pause.
   */
  readonly #pressCard = ({ run, key, press, at }: CardPressed) => {
    if (this.#isOver() || run !== this.source.session.id) return;
    this.#followClock();
    const now = this.#clock;
    const when = Math.min(at, now);
    const { plan } = this.#state.get();
    const { progress, at: since } = this.#acted;
    const caught = runCatchUp(plan, progress, when);
    if (when >= since && cardKey(caught) === key) {
      const pressed = press === "main" ? runMain(plan, caught, when).progress : after(press, plan, caught, when);
      this.#acted = { progress: pressed, at: when };
      this.#pass(runCatchUp(plan, pressed, now));
      // The app opens on it: the finger that pressed it is not for the button that is there.
      this.#moved = now;
    } else this.#look();
  };

  /** « Alléger la séance », or its undoing: before the run begins. */
  adjust(kind: RunAdjustment | null) {
    if (this.#state.get().progress.startedAt !== null || this.isBouncing()) return;
    this.#setUp({ adjustment: kind });
  }

  /** « Garder la séance prévue » on a heavy day, or its undoing: before the run begins. */
  keepPlan(keepsPlan: boolean) {
    if (this.#state.get().progress.startedAt !== null || this.isBouncing()) return;
    this.#setUp({ keepsPlan });
  }

  /** The run that has not begun, made again from what the athlete chose before it. */
  #setUp(chosen: Partial<Pick<RunState, "adjustment" | "feeling" | "keepsPlan">>) {
    const state = { ...this.#state.get(), ...chosen };
    const setup = setupOf(
      this.source,
      state.adjustment,
      runHoldsRise(state) && !state.keepsPlan ? this.source.rises : [],
    );
    const progress = newRunProgress(setup.plan);
    this.#acted = { progress, at: this.#clock };
    this.#state.set({ ...state, ...setup, progress });
  }

  /** Fatigue and soreness, before the run begins: kept with its progress from then on. */
  feel({ fatigue, soreness }: Pick<Feeling, "fatigue" | "soreness">) {
    if (this.#state.get().progress.startedAt !== null) return;
    const answered = fatigue !== null || soreness !== null;
    const feeling = answered ? { fatigue, soreness, ratedAt: new Date().toISOString() } : null;
    this.#setUp({ feeling, keepsPlan: isHeavyDay(feeling) && this.#state.get().keepsPlan });
  }

  /** Another screen has taken the place of the one that was tapped. */
  turn() {
    this.#moved = Date.now();
  }

  rate(rpe: number | null) {
    this.#state.set({ ...this.#state.get(), rpe });
    this.#keep();
  }

  press(press: RunPress) {
    if (this.#isOver()) return;
    unlockSounds();
    this.#followClock();
    const now = this.#clock;
    // « Commencer » is where the button of the screen before was.
    if ((isMove(press) || press === "begin") && this.isBouncing()) return;
    if (isMove(press)) this.#moved = now;
    const { plan, progress } = this.#state.get();
    if (press === "main") {
      const { kind } = runCurrent(plan, progress).step;
      const move = runMain(plan, progress, now);
      if (move.starts) {
        if (kind === "rest") vibrate();
        sounds.go();
      }
      this.#go(move.progress);
    } else if (typeof press === "object" && "score" in press) {
      // What had ended while the app was stopped is still said: a field does not move under the finger that types in it.
      this.#go(runTypeScore(progress, press.of, press.score), this.#state.get().stopped);
    } else this.#go(after(press, plan, progress, now));
    // « Reprendre » on « Ta séance ».
    if (press === "begin") this.show();
  }

  /** Whether another screen or step came so little ago that a tap was meant for the one before. */
  isBouncing(): boolean {
    const since = Date.now() - this.#moved;
    return since >= 0 && since < BOUNCE;
  }

  /** What the athlete did. */
  #go(progress: RunProgress, stopped: RunStopped | null = null) {
    this.#acted = { progress, at: this.#clock };
    this.#pass(progress, stopped);
  }

  /** What came by itself. */
  #pass(progress: RunProgress, stopped: RunStopped | null = null) {
    if (progress === this.#state.get().progress) return;
    this.#endedAt = null;
    this.#state.set({ ...this.#state.get(), progress, stopped, lost: null });
    this.#keep();
    this.#show();
  }

  /** At once: the app may be stopped at any moment. */
  #keep() {
    const { progress, adjustment, held, key, rpe, feeling } = this.#state.get();
    if (this.#isOver() || progress.startedAt === null) return;
    const plannedAt = this.source.session.updatedAt;
    this.#keeper.keep(writeRun({ plannedAt, key, adjustment, held, progress, rpe, feeling, at: this.#clock }));
    this.#keeper.flush();
  }

  /** The time never goes back: when the clock of the phone does, the timer goes back with it. */
  #followClock() {
    const now = Date.now();
    const back = now - this.#clock;
    this.#clock = now;
    if (back >= 0) return;
    this.#moved += back;
    const state = this.#state.get();
    this.#state.set({ ...state, progress: runMoveClock(state.progress, back) });
    this.#acted = { progress: runMoveClock(this.#acted.progress, back), at: this.#acted.at + back };
    this.#keep();
    this.#show();
  }

  readonly #look = () => {
    this.#followClock();
    const now = this.#clock;
    const { plan, progress } = this.#state.get();
    const timer = runTimer(plan, progress);
    if (timer) {
      if (this.#followed && now >= timer.endsAt) {
        // What followed has begun at its instant, seen or not: the phone rang for it.
        if (this.#isHeard(now - timer.endsAt)) {
          vibrate();
          sounds.go();
        }
        this.#pass(runCatchUp(plan, progress, now));
        this.#moved = now;
      } else if (now - timer.endsAt > LATE) {
        const { progress: next, stopped } = runResume(plan, progress, now, true);
        this.#go(next, stopped);
        this.#moved = now;
      } else {
        this.#sound(timer, now);
        const { progress: next, starts } = runTick(plan, progress, now);
        if (starts) {
          vibrate();
          sounds.go();
          this.#go(next);
          // A tap meant for the button that was there a moment ago is not for the one in its place.
          this.#moved = now;
        }
      }
    }
    this.#ticks.set(this.#ticks.get() + 1);
  };

  /** Whether the page sounds what came so many ms ago. The phone does when the app is not on screen, never both. */
  #isHeard(late: number): boolean {
    return !this.#followed || (isOnScreen() && late < RUNG);
  }

  /** Each second once. The end has its own, with what it starts. */
  #sound(timer: RunTimer, now: number) {
    const left = Math.max(0, Math.ceil((timer.endsAt - now) / 1000));
    const second = `${timer.endsAt}:${left}`;
    if (left === 0 || second === this.#heard) return;
    this.#heard = second;
    if (!this.#isHeard(left * 1000 - (timer.endsAt - now))) return;
    const sound = runTimerSound(timer, left);
    // A new interval of a WOD.
    if (sound === "go") vibrate();
    if (sound) sounds[sound]();
  }

  /** « Quitter sans enregistrer »: the progress goes, the session stays planned. */
  async leave() {
    this.#over = true;
    try {
      await this.#keeper.stop();
      await this.source.data.writeIn(this.#logbook, forgotten(runDraft(this.source.session.id)));
      this.#hide();
    } catch (error) {
      this.#over = false;
      throw error;
    }
  }

  /**
   * Saves the session with its PRs and its workout, and the progress goes in the same transaction. When it is refused, or
   * when nothing could be written, the run is still there.
   */
  async save(workout: Workout | null): Promise<RunSaved> {
    const { data, athlete, movements, session } = this.source;
    const { plan, progress, adjustment, held, rpe, feeling } = this.#state.get();
    // A second try does not make the session longer.
    this.#endedAt ??= Date.now();
    const now = new Date().toISOString();
    const planned = await data.find(sessions, session.id);
    if (!planned) return { problem: "gone", scores: [] };
    const saved = runSave(
      planned,
      {
        plannedAt: session.updatedAt,
        startedAt: progress.startedAt,
        endedAt: this.#endedAt,
        results: runResults(plan, progress),
        scores: new Map(Object.entries(progress.scores).map(([position, score]) => [Number(position), score])),
        rpe,
        durationMinutes: progress.durationMinutes,
        adjustment,
        held,
      },
      now,
      { zone: timeZone(), boxCm: athlete.defaultBoxCm },
      movements,
      runWords,
      newId,
    );
    if (saved.problem) return saved;
    const lifts = new Set([...movements.values()].filter(({ isLift }) => isLift).map(({ id }) => id));
    const prs = automaticPrsApply(saved.session, await allRecords(data), now, lifts, newId);
    const linked = workout && workoutLink(workout, session.id);
    this.#over = true;
    try {
      await this.#keeper.stop();
      const written = await data.writeIn(
        this.#logbook,
        save(sessions, saved.session),
        ...(feeling ? [save(sessionFeelings, { id: session.id, ...feeling })] : []),
        ...prs.removed.map(({ id }) => remove(records, id)),
        ...prs.added.map((record) => save(records, record)),
        ...(linked ? [save(workouts, linked)] : []),
        forgotten(runDraft(session.id)),
        // What was typed of its validation, before it was run.
        forgotten(session.id),
      );
      if (!written) return { problem: "gone", scores: [] };
    } catch (error) {
      this.#over = false;
      throw error;
    }
    this.#hide();
    return { session: saved.session, added: prs.added, problem: null };
  }
}

/** Whether the day is a heavy one, of a session whose loads the nights did not lighten: the two do not add up. */
export const runHoldsRise = ({ feeling, adjustment }: Pick<RunState, "feeling" | "adjustment">) =>
  isHeavyDay(feeling) && (adjustment === null || adjustment === "lightenWod");

function setupOf(
  { session: planned, movements, athlete }: RunSource,
  adjustment: RunAdjustment | null,
  held: readonly Rise[],
): RunSetup {
  const session = risesHeld(planned, held);
  const adjusted = adjustment
    ? runAdjust(session, adjustment, movements, runWords, newId)
    : { session, changes: [], replaced: [] };
  const blocks = runBlocks(adjusted.session, movements, athlete.partRestSeconds, catalogues.movements);
  const settings = { countdownSeconds: athlete.countdownSeconds, barKg: athlete.barKg, boxCm: athlete.defaultBoxCm };
  const skillsets = renfoPlannerSkillsets(session.plannedSkills, catalogues.skills, catalogues.movements);
  return {
    adjustment,
    adjusted,
    held,
    blocks,
    plan: runPlanOf(blocks, movements, settings, adjustment, skillsets, runWords),
    key: runProgressKey(session, blocks, adjustment, held.length > 0),
  };
}

function opened(source: RunSource, now: number): { state: RunState; acted: { progress: RunProgress; at: number } } {
  const kept = readRun(source.draft);
  const fresh = (lost: RunState["lost"]) => {
    const setup = setupOf(source, null, []);
    const progress = newRunProgress(setup.plan);
    return {
      state: { ...setup, progress, stopped: null, lost, rpe: null, feeling: null, keepsPlan: false },
      acted: { progress, at: now },
    };
  };
  if (!kept) return fresh(source.draft === null ? null : "unreadable");
  if (kept.plannedAt !== source.session.updatedAt) return fresh("changed");
  const setup = setupOf(source, kept.adjustment, kept.held ?? []);
  const progress = restoredRun(kept, setup.key, setup.plan, (drawn) => {
    if (drawn.screen === "step") runStepView(runWords, setup.plan, drawn);
    else {
      runResults(setup.plan, drawn);
      runCheckScores(setup.plan, drawn, newId);
    }
  });
  if (!progress) return fresh("unreadable");
  // The clock of the phone went back while the app was stopped: what was left when it was kept is left.
  const at = now < kept.at ? runMoveClock(progress, now - kept.at) : progress;
  const resumed = source.isFollowed
    ? { progress: runCatchUp(setup.plan, at, now), stopped: null }
    : runResume(setup.plan, at, now);
  const old = isOld(at, now) && { progress: runHome(resumed.progress, now), stopped: null };
  const state: RunState = {
    ...setup,
    ...resumed,
    ...old,
    lost: null,
    rpe: kept.rpe,
    feeling: kept.feeling ?? null,
    keepsPlan: false,
  };
  const acted =
    source.isFollowed && !old ? { progress: at, at: Math.min(kept.at, now) } : { progress: state.progress, at: now };
  return { state, acted };
}

type Followed = Exclude<RunPress, "main" | { readonly score: unknown }>;

function after(press: Followed, plan: RunPlan, progress: RunProgress, now: number): RunProgress {
  if (typeof press === "object") {
    if ("open" in press) return runOpen(plan, progress, press.open, now);
    if ("lower" in press) return runLower(plan, progress, press.lower, now);
    if ("reserve" in press) return runReserve(plan, progress, press.reserve, now);
    if ("answer" in press) return runRate(progress, press.of, press.answer);
    if ("bar" in press) return runChooseBar(progress, press.bar);
    return runTypeDuration(progress, press.minutes);
  }
  switch (press) {
    case "begin":
      return runBegin(plan, progress, now);
    case "home":
      return runHome(progress, now);
    case "pause":
      return runPause(progress, now);
    case "more":
      return runMore(progress, now);
    case "skip":
      return runSkip(plan, progress, now);
    case "undo":
      return runUndo(plan, progress);
    case "fail":
      return runFail(plan, progress, now);
    case "retry":
      return runRetry(plan, progress, now);
    case "endLift":
      return runEndLift(plan, progress, now);
    case "stopSearch":
      return runStopSearch(plan, progress, now);
    case "easier":
      return runScale(plan, progress, -1);
    case "harder":
      return runScale(plan, progress, 1);
    case "unscale":
      return runUnscale(progress);
    case "lessReps":
      return runChangeReps(plan, progress, -1);
    case "moreReps":
      return runChangeReps(plan, progress, 1);
    case "lessLoad":
      return runChangeLoad(plan, progress, -1);
    case "moreLoad":
      return runChangeLoad(plan, progress, 1);
    case "duration":
      return runToDuration(progress);
    case "summary":
      return runToSummary(progress);
    case "score":
      return runToScores(progress);
    case "scored":
      return runCheckScores(plan, progress, newId).length > 0 ? progress : runToSummary(progress);
  }
}
