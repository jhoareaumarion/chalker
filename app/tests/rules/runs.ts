import { Decimal } from "../../src/rules/decimal";
import { renfoPlannerSkillsets } from "../../src/rules/renfo-planner-rules";
import { type RunAdjustment, runBlocks } from "../../src/rules/run-model";
import { type RunPlan, type RunSettings, runPlanOf } from "../../src/rules/run-plan";
import {
  newRunProgress,
  type RunProgress,
  runBegin,
  runCurrent,
  runMain,
  runReserve,
  runTick,
} from "../../src/rules/run-progress";
import type { SessionPart } from "../../src/rules/session";
import {
  accessory,
  line,
  movementCatalogue,
  movements,
  quantity,
  restLine,
  session,
  set,
  skillCatalogue,
  strength,
} from "../comparison/made-up";
import { runWords } from "./run-words";

// Made-up plans to run, and an athlete to run them.

export const SETTINGS: RunSettings = { countdownSeconds: 3, barKg: 20, boxCm: Decimal.of(60) };

/** The run of a plan of these parts, 2 min apart. */
export function runOf(
  parts: readonly SessionPart[],
  {
    settings = SETTINGS,
    adjustment = null,
    skills = [],
  }: { settings?: RunSettings; adjustment?: RunAdjustment | null; skills?: readonly string[] } = {},
): RunPlan {
  const blocks = runBlocks(session("2026-12-05", parts, { isPlanned: true }), movements, 120, movementCatalogue);
  const skillsets = renfoPlannerSkillsets(skills, skillCatalogue, movementCatalogue);
  return runPlanOf(blocks, movements, settings, adjustment, skillsets, runWords);
}

const warm = { isWarmup: true };

/** The attempts of a PR session. */
export const attempts = () =>
  strength([
    set("Back squat", 5, 50, warm),
    set("Back squat", 3, 70, warm),
    set("Back squat", 1, 100),
    set("Back squat", 1, 105),
    set("Back squat", 1, "107.5"),
  ]);

/** The search of a first max, on a press. */
export const search = () =>
  strength([set("Bench press", 10, 20, warm), set("Bench press", 3, 25)], { firstPrSearch: true });

/** A row, a hold of 30 s and a rest of 1:30, `times` times. */
export const superset = (times = 2) =>
  accessory(
    [line("Pendlay row", [12], [quantity("kg", 50)]), line("Plank", [null], [quantity("second", 30)]), restLine(90)],
    { times },
  );

/** An instant that does not matter, in ms. */
export const START = Date.parse("2026-12-05T18:05:00.000Z");

/** An athlete who runs a plan, `now` being their clock. */
export class Runner {
  progress: RunProgress;
  now = START;
  readonly plan: RunPlan;

  constructor(plan: RunPlan) {
    this.plan = plan;
    this.progress = newRunProgress(plan);
  }

  /** Begins the run. */
  static begin(plan: RunPlan): Runner {
    return new Runner(plan).do(runBegin);
  }

  /** Makes a move that takes the time. */
  do(move: (plan: RunPlan, progress: RunProgress, now: number) => RunProgress): this {
    this.progress = move(this.plan, this.progress, this.now);
    return this;
  }

  /** The main button. */
  main(): boolean {
    const { progress, starts } = runMain(this.plan, this.progress, this.now);
    this.progress = progress;
    return starts;
  }

  /** Lets time go by, then looks at the timer once, as an app opened again does. */
  wait(seconds: number): boolean {
    this.now += seconds * 1000;
    const { progress, starts } = runTick(this.plan, this.progress, this.now);
    this.progress = progress;
    return starts;
  }

  /** Says the reps left after a set of a search. */
  reserve(reserve: number): this {
    this.main();
    return this.do((plan, progress, now) => runReserve(plan, progress, reserve, now));
  }

  get part() {
    const part = this.progress.parts[this.progress.part];
    if (!part) throw new Error("The run has no part");
    return part;
  }

  get current() {
    return runCurrent(this.plan, this.progress);
  }

  /** Passes the rests and does the sets until this step of the part, from 0. */
  to(step: number): this {
    const { part } = this.progress;
    while (this.progress.part === part && this.progress.screen === "step" && this.part.step < step) this.passed();
    return this;
  }

  /** Does all that is left. */
  toTheEnd(): this {
    while (this.progress.screen === "step") this.passed();
    return this;
  }

  private passed() {
    const { kind, seconds, maxSeconds } = this.current.step;
    if (kind === "rest" && seconds) this.wait(seconds);
    else {
      this.main();
      if (kind === "wod") {
        this.wait(this.plan.settings.countdownSeconds);
        this.main();
      } else if (kind === "timed") {
        this.wait(this.plan.settings.countdownSeconds);
        this.wait(maxSeconds ?? seconds ?? 0);
      }
    }
  }
}
