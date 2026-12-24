import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import {
  newRunProgress,
  type RunProgress,
  runBarKg,
  runBegin,
  runChangeLoad,
  runChangeReps,
  runCheckScores,
  runChooseBar,
  runEndLift,
  runFail,
  runGauge,
  runHome,
  runIsChanged,
  runIsDone,
  runLower,
  runMinutes,
  runMore,
  runMoveClock,
  runOpen,
  runPause,
  runReserve,
  runRestore,
  runResults,
  runResume,
  runRetry,
  runScale,
  runScoredParts,
  runScoreExtra,
  runScoreTime,
  runSecondsLeft,
  runSets,
  runSkip,
  runSteps,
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
} from "../../src/rules/run-progress";
import { runTimerText } from "../../src/rules/run-screen";
import type { SessionPart } from "../../src/rules/session";
import {
  accessory,
  amrap,
  emom,
  forTime,
  freeForm,
  line,
  newId,
  quantity,
  rest,
  restLine,
  set,
  strength,
} from "../comparison/made-up";
import { attempts, Runner, runOf, START, search, superset } from "./runs";

// The rules of assets/run.js, which has no unit tests: these follow its browser tests (RunSessionTests.cs,
// FailedSetRunTests.cs, FirstPrSearchRunTests.cs, ScaleMovementRunTests.cs, RunWodTests.cs).

const begin = (...parts: readonly SessionPart[]) => Runner.begin(runOf(parts));

const wod = () => amrap(720, [line("Burpee", [10]), line("Row erg", [null], [quantity("cal", 15)])]);

/** The steps of the part being done: "5 × 50", "rest 90". */
const steps = ({ plan, progress }: Runner) =>
  runSets(plan, progress).map(({ step, reps, loadKg }) =>
    step.kind === "rest" ? `rest ${step.seconds}` : `${reps} × ${loadKg}`,
  );

const results = ({ plan, progress }: Runner) => runResults(plan, progress);

// --- From a step to the next ---

it("a run goes through a superset: a set, a hold after its countdown, a rest that starts by itself", () => {
  const run = begin(superset());
  expect(run.progress).toMatchObject({ screen: "step", part: 0, startedAt: START });
  expect(run.main()).toBe(false);

  // The hold waits for the athlete, then counts down, then runs.
  expect(run.part).toMatchObject({ step: 1, leftSeconds: null, endsAt: null, preparing: false });
  expect(run.main()).toBe(false);
  expect(run.part).toMatchObject({ preparing: true, endsAt: START + 3000 });
  expect(run.wait(2.9)).toBe(false);
  expect(run.wait(0.1)).toBe(true);
  expect(run.part).toMatchObject({ step: 1, preparing: false, endsAt: run.now + 30_000 });

  // The rest begins as it ends.
  expect(run.wait(30)).toBe(true);
  expect(run.part).toMatchObject({ step: 2, endsAt: run.now + 90_000 });
  expect(run.wait(90)).toBe(true);
  expect(run.part).toMatchObject({ step: 3, leftSeconds: null, endsAt: null });

  run.toTheEnd();
  expect(run.progress.screen).toBe("end");
  expect(results(run).map((r) => r.step)).toEqual([0, 1, 3, 4]);
});

it("the main button cuts a countdown short, ends an effort, and passes a rest by its countdown", () => {
  const run = begin(superset()).to(1);
  run.main();
  expect(run.main()).toBe(true);
  expect(run.part).toMatchObject({ preparing: false, endsAt: run.now + 30_000 });
  run.wait(10);
  expect(run.main()).toBe(false);
  expect(run.part).toMatchObject({ step: 2, endsAt: run.now + 90_000 });

  expect(run.main()).toBe(false);
  expect(run.part).toMatchObject({ step: 2, endsAt: run.now + 3000 });
  expect(run.main()).toBe(true);
  expect(run.part.step).toBe(3);
});

it("a rest leads straight to an effort, but not when the parts change", () => {
  const plank = () => accessory([line("Plank", [null], [quantity("second", 30)]), restLine(60)], { times: 2 });
  const run = begin(plank(), plank()).to(1);
  run.wait(60);
  expect(run.part).toMatchObject({ step: 2, preparing: false, endsAt: run.now + 30_000 });

  run.wait(30);
  expect(run.current.step).toMatchObject({ kind: "rest", betweenParts: true, seconds: 120 });
  expect(run.progress.part).toBe(0);
  run.wait(120);
  expect(run.progress.part).toBe(1);
  expect(run.part).toMatchObject({ step: 0, endsAt: null });
});

it("a rest without a length is passed by hand", () => {
  const run = begin(accessory([line("Push-up", [12]), line("Rest", [null]), line("Plank", [null])]));
  run.main();
  expect(run.current.step).toMatchObject({ kind: "rest", seconds: null });
  expect(run.wait(3600)).toBe(false);
  expect(run.main()).toBe(true);
  expect(run.part.step).toBe(2);
});

it("a timer is kept as its end: the app can be stopped and opened again", () => {
  const run = begin(superset()).to(2);
  const kept: RunProgress = run.progress;
  const again = runRestore(run.plan, kept);
  expect(again).toBe(kept);
  expect(runSecondsLeft(run.part, run.now + 40_000)).toBe(50);
  // The last second is a whole one: 0 is said at the end only.
  expect(runSecondsLeft(run.part, run.now + 89_001)).toBe(1);
  expect(runSecondsLeft(run.part, run.now + 90_000)).toBe(0);
  expect(runSecondsLeft(run.part, run.now + 500_000)).toBe(0);

  // It ran out long ago: what follows it starts now, once.
  const later = run.now + 600_000;
  const { progress, starts } = runTick(run.plan, again, later);
  expect([starts, progress.parts[0]?.step]).toEqual([true, 3]);
  expect(runTick(run.plan, progress, later)).toEqual({ progress, starts: false });
});

it("nothing ticks out of a step", () => {
  const run = begin(superset()).to(2);
  const home = runHome(run.progress, run.now);
  expect(runTick(run.plan, home, run.now + 500_000)).toEqual({ progress: home, starts: false });
  const { plan, progress, now } = begin(freeForm("Mobilité")).toTheEnd();
  expect(runTick(plan, progress, now)).toEqual({ progress, starts: false });
});

it("a pause keeps what is left of the timer", () => {
  const run = begin(superset()).to(2);
  run.wait(30.4);
  run.do((_, progress, now) => runPause(progress, now));
  expect(run.part).toMatchObject({ leftSeconds: 59.6, endsAt: null, paused: true });
  expect(runSecondsLeft(run.part, run.now)).toBe(60);
  expect(run.wait(1000)).toBe(false);
  run.do((_, progress, now) => runPause(progress, now));
  expect(run.part).toMatchObject({ endsAt: run.now + 59_600, paused: false });
});

it("a pause during a set only says that the athlete is away, and the set ends it", () => {
  const run = begin(superset()).do((_, progress, now) => runPause(progress, now));
  expect(run.part).toMatchObject({ leftSeconds: null, endsAt: null, paused: true });
  run.do((_, progress, now) => runPause(progress, now));
  expect(run.part.paused).toBe(false);
  run.do((_, progress, now) => runPause(progress, now)).main();
  expect(run.part).toMatchObject({ step: 1, paused: false });
});

it("a rest takes 15 seconds more, paused or not", () => {
  const more = (_: unknown, progress: RunProgress, now: number) => runMore(progress, now);
  const run = begin(superset()).to(2);
  run.wait(10);
  expect(run.do(more).part.endsAt).toBe(run.now + 95_000);
  run.do((_, progress, now) => runPause(progress, now)).do(more);
  expect(run.part).toMatchObject({ leftSeconds: 110, endsAt: null, paused: true });
});

it("the timer in the background is told its end and its sounds", () => {
  const run = begin(superset()).to(1);
  expect(runTimer(run.plan, run.progress)).toBeNull();
  run.main();
  expect(runTimer(run.plan, run.progress)).toEqual({
    endsAt: run.now + 3000,
    seconds: 3,
    countdownSeconds: 3,
    bonusAt: null,
    clock: null,
  });
  run.wait(3);
  const timer = runTimer(run.plan, run.progress);
  expect(timer).toEqual({ endsAt: run.now + 30_000, seconds: 30, countdownSeconds: 3, bonusAt: null, clock: null });
  const heard = [30, 11, 10, 9, 4, 3, 2, 1, 0].map((left) => timer && runTimerSound(timer, left));
  expect(heard).toEqual([null, null, "warn", null, null, "count", "count", "count", "go"]);
  expect(runTimer(run.plan, runHome(run.progress, run.now))).toBeNull();
});

it("a timer of 10 seconds does not warn as it starts", () => {
  const timer = { endsAt: 0, seconds: 10, countdownSeconds: 3, bonusAt: null, clock: null };
  expect(runTimerSound(timer, 10)).toBeNull();
  expect(runTimerSound({ ...timer, seconds: 11 }, 10)).toBe("warn");
});

it("a loaded hold runs up to its longest, and how long it was held is noted", () => {
  const holds = accessory([line("Farmer carry", [null, null, null, null])]);
  const run = begin(holds);
  const { seconds, maxSeconds } = run.current.step;
  if (!seconds || !maxSeconds) throw new Error("It is not a loaded hold");
  expect(maxSeconds).toBeGreaterThan(seconds);
  const prepare = () => {
    run.main();
    run.wait(3);
  };

  prepare();
  const timer = runTimer(run.plan, run.progress);
  expect(timer).toMatchObject({ seconds: maxSeconds, bonusAt: maxSeconds - seconds });
  expect(timer && runTimerSound(timer, maxSeconds - seconds)).toBe("warn");
  run.wait(20);
  run.main();
  prepare();
  run.wait(maxSeconds);
  // Skipped, it was not held; ended during its countdown, neither.
  prepare();
  run.do(runSkip);
  run.main();
  run.do(runSkip);
  expect(run.progress.parts[0]?.steps.map((s) => s.heldSeconds)).toEqual([20, maxSeconds, null, null]);
  expect(results(run).map((r) => r.seconds)).toEqual([20, maxSeconds]);
});

// --- Parts ---

it("parts are opened in any order, each where it was left", () => {
  const run = begin(superset(), superset(1), freeForm("Mobilité")).to(2);
  run.wait(30);
  run.do((plan, progress, now) => runOpen(plan, progress, 2, now));
  expect(run.progress.part).toBe(2);
  expect(run.progress.parts[0]).toMatchObject({ step: 2, leftSeconds: 60, endsAt: null, paused: true });

  // The last part leads to the summary only when nothing follows it: the ones left before it are not looked for.
  run.main();
  expect(run.progress.screen).toBe("end");
  run.do((_, progress, now) => runHome(progress, now));
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now));
  expect(run.part).toMatchObject({ step: 2, leftSeconds: 60, paused: true });
});

it("no rest is taken before a part when all that follow are done", () => {
  const run = begin(superset(1), freeForm("Mobilité"));
  run.do((plan, progress, now) => runOpen(plan, progress, 1, now)).main();
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now)).to(1);
  run.main();
  run.wait(3);
  run.wait(30);
  expect(run.progress.screen).toBe("end");
  expect(run.progress.parts.map(runIsDone)).toEqual([true, true]);
});

it("a done part opens at its last set, and stays done when it is left as it was", () => {
  const run = begin(superset(1), superset(1));
  run.do((plan, progress, now) => runOpen(plan, progress, 1, now)).toTheEnd();
  run.do((plan, progress, now) => runOpen(plan, progress, 1, now));
  expect(run.part).toMatchObject({ step: 1, reopened: true });
  run.do((_, progress, now) => runHome(progress, now));
  expect(run.progress.parts[1]).toMatchObject({ step: 2, reopened: false });

  run.do((plan, progress, now) => runOpen(plan, progress, 1, now)).do(runSkip);
  expect(run.progress.parts[1]).toMatchObject({ step: 2, reopened: false });
  expect(run.progress.parts[1]?.steps.map((s) => s.skipped)).toEqual([false, true]);
});

it("opening a part keeps the start of the run, and leaves a done part that was opened as it was", () => {
  const run = begin(superset(1), superset(1)).to(1);
  run.main();
  run.wait(3);
  run.wait(30);
  run.wait(120);
  const open = (i: number) => run.do((plan, progress, now) => runOpen(plan, progress, i, now));
  open(0);
  expect(run.part.reopened).toBe(true);
  open(1);
  expect(run.progress.startedAt).toBe(START);
  expect(run.progress.parts[0]).toMatchObject({ reopened: false });
  expect(run.progress.parts.map(runIsDone)).toEqual([true, false]);
});

it("a run begun again goes to the first part not done, then to the end", () => {
  const run = begin(freeForm("Mobilité"), freeForm("Souplesse"));
  run.main();
  run.wait(120);
  run.do((_, progress, now) => runHome(progress, now));
  const again = Runner.begin(run.plan);
  again.progress = run.progress;
  again.now = START + 1_000_000;
  expect(again.do(runBegin).progress).toMatchObject({ screen: "step", part: 1, startedAt: START });
  again.main();
  again.do((_, progress, now) => runHome(progress, now)).do(runBegin);
  expect(again.progress.screen).toBe("end");
});

it("a progress that does not fit the plan is another run", () => {
  const run = begin(superset(), freeForm("Mobilité")).to(1);
  const other = runOf([superset(3), freeForm("Mobilité")]);
  expect(runRestore(run.plan, null)).toEqual(newRunProgress(run.plan));
  expect(runRestore(other, run.progress)).toEqual(newRunProgress(other));
  expect(runRestore(runOf([superset()]), run.progress).screen).toBe("start");
  expect(runRestore(run.plan, run.progress)).toBe(run.progress);
  // After a refused save it opens on the first screen, nothing lost.
  expect(runRestore(run.plan, run.progress, true)).toEqual({ ...run.progress, screen: "start" });
});

it("the sets a run added do not make its progress another run's, and a done part opens on the first screen", () => {
  const run = begin(attempts()).to(4).do(runFail).do(runRetry);
  expect(runRestore(run.plan, run.progress)).toBe(run.progress);
  const done = begin(freeForm("Mobilité"));
  done.main();
  expect(runRestore(done.plan, { ...done.progress, screen: "step" }).screen).toBe("start");
  expect(runRestore(done.plan, done.progress).screen).toBe("end");
});

// --- Corrections ---

it("a set takes other reps, never under 0", () => {
  const run = begin(accessory([line("Push-up", [1])]));
  const less = (plan: Runner["plan"], progress: RunProgress) => runChangeReps(plan, progress, -1);
  expect(run.do(less).current.reps).toBe(0);
  expect(run.do(less).current.reps).toBe(0);
  run.do((plan, progress) => runChangeReps(plan, progress, 1)).do((plan, progress) => runChangeReps(plan, progress, 1));
  expect(run.current.reps).toBe(2);
  const text = begin(freeForm("Mobilité"));
  expect(runChangeReps(text.plan, text.progress, 1)).toBe(text.progress);
});

it("a load moves by 2.5 kg, never under 0, and holds for the later sets of the movement", () => {
  const lift = (reps: number, name = "Deadlift") => set(name, reps, 80);
  const run = begin(strength([lift(5), lift(4), lift(3), lift(2), lift(5, "Bench press")]));
  run.main();
  run.wait(1000);
  run.do((plan, progress) => runChangeLoad(plan, progress, 1));
  const loads = () =>
    runSets(run.plan, run.progress).flatMap(({ step, loadKg }) => (step.kind === "rest" ? [] : [`${loadKg}`]));
  expect(loads()).toEqual(["80", "82.5", "82.5", "82.5", "80"]);

  // The last load changed is the one that holds.
  run.main();
  run.do((plan, progress) => runChangeLoad(plan, progress, 1));
  expect(loads()).toEqual(["80", "82.5", "85", "85", "80"]);

  const light = begin(strength([set("Deadlift", 5, 2)]));
  expect(light.do((plan, progress) => runChangeLoad(plan, progress, -1)).current.loadKg?.toString()).toBe("0");
});

it("a set without a load starts at 12.5 kg, and a hold of the bar at the empty bar", () => {
  const loaded = (name: string, barKg?: number) => {
    const run = begin(accessory([line(name, [null])]));
    if (barKg) run.do((_, progress) => runChooseBar(progress, barKg));
    return run.do((plan, progress) => runChangeLoad(plan, progress, 1)).current.loadKg?.toString();
  };
  expect(loaded("Farmer carry")).toBe("12.5");
  expect(loaded("Front rack hold")).toBe("20");
  expect(loaded("Front rack hold", 15)).toBe("15");
});

it("the bar is the one chosen, else the one of the athlete", () => {
  const { plan, progress } = begin(freeForm("Mobilité"));
  expect(runBarKg(plan, progress)).toBe(20);
  expect(runBarKg(plan, runChooseBar(progress, 15))).toBe(15);
});

it("a skipped set is not done, and undoing takes it back over the rest", () => {
  const run = begin(superset()).to(1).do(runSkip);
  expect(run.part).toMatchObject({ step: 2 });
  expect(results(run).map((r) => r.step)).toEqual([0]);
  run.do(runUndo);
  expect(run.part).toMatchObject({ step: 1, leftSeconds: null, endsAt: null });
  expect(run.part.steps[1]?.skipped).toBe(false);
  run.do(runUndo);
  expect(run.part.step).toBe(0);
  expect(run.do(runUndo).part.step).toBe(0);
});

it("undoing keeps the reps and the load that were corrected", () => {
  const run = begin(superset()).do((plan, progress) => runChangeReps(plan, progress, 1));
  run.main();
  expect(run.do(runUndo).current.reps).toBe(13);
});

it("a set goes up and down its ladder, and back to the plan", () => {
  const run = begin(accessory([line("Push-up", [12]), line("Row erg", [null], [quantity("m", 500)])]));
  const scale = (by: -1 | 1) => run.do((plan, progress) => runScale(plan, progress, by)).current;
  const planned = run.current;
  expect(planned.isVariant).toBe(false);
  const harder = scale(1);
  expect(harder).toMatchObject({ isVariant: true, rung: (planned.rung ?? 0) + 1, boxCm: null });
  expect(scale(-1)).toEqual(planned);
  expect(run.part.steps[0]?.rung).toBeNull();

  expect(scale(1).name).not.toBe("Push-up");
  scale(1);
  expect(run.current).toMatchObject({ name: "Box pike push-up", boxCm: Decimal.of(60) });
  expect(run.do((_, progress) => runUnscale(progress)).current).toEqual(planned);

  // The easiest rung has none under it; a set without a ladder has none at all.
  for (let i = 0; i < 9; i++) scale(-1);
  expect(run.current).toMatchObject({ name: "Knee push-up", rung: 0 });
  run.main();
  expect(results(run)).toMatchObject([{ movement: "Knee push-up", reps: 12, loadKg: null }]);
  expect(runScale(run.plan, run.progress, 1)).toBe(run.progress);
});

// --- Failed sets ---

it("a failed warm-up is only noted, a failed attempt asks what to do", () => {
  const run = begin(attempts()).do(runFail);
  expect(run.part).toMatchObject({ step: 1, asks: null });
  expect(run.part.steps[0]?.failed).toBe(true);
  run.do(runUndo);
  expect(run.part.steps[0]?.failed).toBe(false);

  run.to(6).do(runFail);
  expect(run.part).toMatchObject({ step: 6, asks: "advice" });
  // Not failed after all.
  run.do(runUndo);
  expect(run.part).toMatchObject({ step: 6, asks: null });
  expect(run.part.steps[6]?.failed).toBe(false);
});

it("a failed set of an ordinary Force part goes on", () => {
  const run = begin(strength([set("Deadlift", 5, 80), set("Deadlift", 5, 80)])).do(runFail);
  expect(run.part).toMatchObject({ step: 1, asks: null });
});

it("a retry comes after 3 minutes, before the attempts planned after it", () => {
  const run = begin(attempts()).to(6).do(runFail).do(runRetry);
  expect(steps(run).slice(6)).toEqual(["1 × 105", "rest 180", "1 × 105", "rest 180", "1 × 107.5"]);
  expect(run.part).toMatchObject({ step: 7, asks: null, cut: null, endsAt: run.now + 180_000 });
  run.toTheEnd();
  expect(results(run).map((r) => [r.step, r.extra, r.loadKg?.toString(), r.failed])).toEqual([
    [0, false, "50", false],
    [1, false, "70", false],
    [2, false, "100", false],
    [3, false, "105", true],
    [3, true, "105", false],
    [4, false, "107.5", false],
  ]);
});

it("a lighter load ends the lift", () => {
  const run = begin(attempts()).to(6).do(runFail).do(runRetry).to(8).do(runFail);
  run.do((plan, progress, now) => runLower(plan, progress, Decimal.of("102.5"), now));
  expect(run.part.cut).toBe(11);
  run.toTheEnd();
  expect(run.progress.screen).toBe("end");
  expect(results(run).map((r) => `${r.loadKg}${r.failed ? " failed" : ""}`)).toEqual([
    "50",
    "70",
    "100",
    "105 failed",
    "105 failed",
    "102.5",
  ]);
});

it("the lift can end with the failed set, and undoing gives the attempts after it back", () => {
  const run = begin(attempts()).to(4).do(runFail).do(runEndLift);
  expect(run.progress.screen).toBe("end");
  expect(run.progress.parts[0]).toMatchObject({ step: 5, cut: 5 });
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now));
  expect(run.part).toMatchObject({ step: 4, reopened: true });
  run.do(runUndo);
  expect(run.part).toMatchObject({ step: 2, cut: null });
  expect(run.part.steps[4]?.failed).toBe(false);
  expect(steps(run)).toHaveLength(9);
});

it("undoing the set that was retried takes the retry back", () => {
  const run = begin(attempts()).to(4).do(runFail).do(runRetry);
  expect(steps(run)).toHaveLength(11);
  run.do(runUndo);
  expect(run.part.step).toBe(4);
  expect(steps(run)).toHaveLength(9);
});

it("a set corrected in a part done answers in place of what it led to before", () => {
  const run = begin(attempts()).to(4).do(runFail).do(runEndLift);
  run
    .do((plan, progress, now) => runOpen(plan, progress, 0, now))
    .do(runFail)
    .do(runRetry);
  expect(run.part.cut).toBeNull();
  expect(steps(run).slice(4)).toEqual([
    "1 × 100",
    "rest 180",
    "1 × 100",
    "rest 180",
    "1 × 105",
    "rest 180",
    "1 × 107.5",
  ]);
  expect(run.part).toMatchObject({ step: 5, reopened: false });
});

it("the load changed on a retry does not hold for the attempts planned after it", () => {
  const run = begin(attempts()).to(6).do(runFail).do(runRetry).to(8);
  run.do((plan, progress) => runChangeLoad(plan, progress, -1));
  expect(steps(run).slice(8)).toEqual(["1 × 102.5", "rest 180", "1 × 107.5"]);
});

it("a set that ends says the athlete is back, even when it asks something", () => {
  const away = (run: Runner) => run.do((_, progress, now) => runPause(progress, now));
  expect(away(begin(attempts()).to(4)).do(runFail).part).toMatchObject({ asks: "advice", paused: false });
  const searching = away(begin(search()).to(2));
  searching.main();
  expect(searching.part).toMatchObject({ asks: "reserve", paused: false });
});

// --- The search of a first max ---

const at = (run: Runner) => [steps(run)[run.part.step], steps(run)[run.part.step + 1]];

it("each answer gives the rest and the load that come next", () => {
  const run = begin(search()).to(2);
  run.main();
  expect(run.part).toMatchObject({ step: 2, asks: "reserve" });
  run.do(runUndo);
  expect(run.part).toMatchObject({ step: 2, asks: null });

  run.reserve(5);
  expect(at(run)).toEqual(["rest 120", "3 × 30"]);
  run.wait(120);
  run.reserve(3);
  expect(at(run)).toEqual(["rest 180", "3 × 32.5"]);
  // The answer was wrong.
  run.do(runUndo);
  expect(steps(run).at(-1)).toBe("3 × 30");
  expect(run.current.progress.reserve).toBeNull();
  run.reserve(0);
  expect(run.progress.screen).toBe("end");
  expect(results(run).map((r) => [r.step, r.extra, r.loadKg?.toString(), r.reserve])).toEqual([
    [0, false, "20", null],
    [1, false, "25", 5],
    [1, true, "30", 0],
  ]);
});

it("a search ends at a failed set, or when the bar holds no more", () => {
  const failed = begin(search()).to(2).reserve(5);
  failed.wait(120);
  failed.do(runFail);
  expect(failed.progress.screen).toBe("end");
  expect(results(failed).at(-1)).toMatchObject({ extra: true, failed: true, reserve: null });

  const heavy = (loadKg: number | string) =>
    begin(strength([set("Bench press", 3, loadKg)], { firstPrSearch: true })).reserve(3);
  expect(heavy(498).progress.screen).toBe("end");
  expect(at(heavy("497.5"))).toEqual(["rest 180", "3 × 500"]);
});

it("a stopped search keeps what was done, and goes on when its last set is undone", () => {
  const run = begin(search()).to(2).reserve(5).do(runStopSearch);
  expect(run.progress.screen).toBe("end");
  expect(run.progress.parts[0]).toMatchObject({ step: 3, cut: 3 });
  expect(results(run)).toHaveLength(2);
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now));
  expect(run.part).toMatchObject({ step: 2, reopened: true });
});

it("another answer to a set takes the place of what the first one added", () => {
  const run = begin(search()).to(2).reserve(5).do(runStopSearch);
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now)).reserve(3);
  expect(steps(run).slice(2)).toEqual(["3 × 25", "rest 180", "3 × 27.5"]);
  expect(run.part.cut).toBeNull();
});

it("a search goes on from the load that was corrected, and a failed set ends it whatever was planned after", () => {
  const run = begin(search()).to(2);
  run.do((plan, progress) => runChangeLoad(plan, progress, 1)).reserve(5);
  expect(steps(run).at(-1)).toBe("3 × 32.5");

  const longer = strength([set("Bench press", 3, 25), set("Bench press", 3, 30)], { firstPrSearch: true });
  const failed = begin(longer).do(runFail);
  expect(failed.progress.screen).toBe("end");
  expect(failed.progress.parts[0]?.cut).toBe(1);
});

it("a search stopped before its first set goes on when its part is opened", () => {
  const plan = runOf([strength([set("Bench press", 3, 25)], { firstPrSearch: true })]);
  const run = Runner.begin(plan).do(runStopSearch);
  expect(run.progress.screen).toBe("end");
  run.do((p, progress, now) => runOpen(p, progress, 0, now));
  expect(run.part).toMatchObject({ step: 0, cut: null, reopened: false });
});

it("an answer that is not one changes nothing", () => {
  const run = begin(search()).to(2);
  expect(run.do((plan, progress, now) => runReserve(plan, progress, 6, now)).part.step).toBe(2);
});

// --- Changed or not ---

it("a part is changed by any correction, not by its rests", () => {
  const changed = (run: Runner) => runIsChanged(run.plan, run.progress, 0);
  expect(changed(begin(superset()).toTheEnd())).toBe(false);
  expect(changed(begin(superset()).do(runSkip))).toBe(true);
  expect(changed(begin(superset()).do((plan, progress) => runChangeReps(plan, progress, 1)))).toBe(true);
  expect(changed(begin(superset()).do((plan, progress) => runChangeLoad(plan, progress, 1)))).toBe(true);
  expect(changed(begin(attempts()).do(runFail))).toBe(true);
  expect(changed(begin(search()).to(2).do(runStopSearch))).toBe(true);
  const back = begin(superset()).do((plan, progress) => runChangeLoad(plan, progress, 1));
  expect(changed(back.do((plan, progress) => runChangeLoad(plan, progress, -1)))).toBe(false);
  const scaled = begin(accessory([line("Push-up", [12])]));
  expect(changed(scaled.do((plan, progress) => runScale(plan, progress, 1)))).toBe(true);
});

// --- Scores and summary ---

it("a WOD done asks its score, one skipped does not", () => {
  const run = begin(wod(), freeForm("Mobilité")).toTheEnd();
  expect(run.progress.screen).toBe("score");
  expect(runScoredParts(run.plan, run.progress)).toEqual([0]);
  const skipped = begin(wod()).do(runSkip);
  expect(skipped.progress.screen).toBe("end");
  expect(runScoredParts(skipped.plan, skipped.progress)).toEqual([]);
});

it("a score starts with what its type asks", () => {
  const maxReps = amrap(120, [line("Burpee", [null])]);
  const sets = amrap(720, [line("Burpee", [10, 10, 10])]);
  const big = emom(60, 100, [line("Burpee", [999]), line("Wall ball", [999])]);
  const start = (part: SessionPart) => begin(part).progress.scores[0];
  const none = {
    rounds: null,
    extraReps: null,
    lastRoundState: null,
    lastRound: [],
    outcome: null,
    timeMinutes: null,
    timeSeconds: null,
    repsMissing: null,
    totalReps: null,
  };
  expect(start(forTime(600, [line("Burpee", [50])]))).toEqual({ ...none, outcome: "finished" });
  expect(start(emom(60, 10, [line("Burpee", [5]), line("Wall ball", [6])]))).toEqual({ ...none, totalReps: "11" });
  expect(start(emom(60, 10, [], { description: "5 burpees" }))).toEqual({ ...none, totalReps: "" });
  const far = line("Run", [null], [quantity("m", 60_000)]);
  expect(start(emom(60, 10, [far, far]))).toMatchObject({ totalReps: "" });
  expect(start(big)).toMatchObject({ totalReps: "1998" });
  expect(start(maxReps)).toEqual({ ...none, rounds: "0", extraReps: "" });
  expect(start(wod())).toEqual({ ...none, rounds: "", lastRoundState: "partial", lastRound: [null, null] });
  expect(start(amrap(720, [], { description: "10 burpees" }))).toEqual({ ...none, rounds: "", extraReps: "" });
  expect(start(sets)).toMatchObject({ rounds: "3" });
});

it("a score is typed and checked, the first error of each WOD", () => {
  const run = begin(wod(), forTime(600, [line("Burpee", [50])])).toTheEnd();
  const errors = () => runCheckScores(run.plan, run.progress, newId).map(({ part, error }) => [part, error.code]);
  expect(errors()).toEqual([
    [0, "scoreRequired"],
    [1, "timeRequired"],
  ]);
  run.do((_, progress) => runTypeScore(progress, 0, { rounds: "6", lastRound: ["4", null] }));
  expect(run.progress.scores[0]).toMatchObject({ rounds: "6", lastRoundState: "partial" });
  run.do((_, progress) => runTypeScore(progress, 1, runScoreTime("8:20")));
  expect(errors()).toEqual([]);
});

it("a time is typed as digits", () => {
  expect(runScoreTime("13:42")).toEqual({ timeMinutes: "13", timeSeconds: "42" });
  expect(runScoreTime("0:09")).toEqual({ timeMinutes: "0", timeSeconds: "9" });
  expect(runScoreTime("")).toEqual({ timeMinutes: "", timeSeconds: "" });
});

it("the last round is summed from its tiles", () => {
  const asked = begin(wod()).plan.parts[0]?.wod;
  const score = begin(wod()).progress.scores[0];
  if (!asked || !score) throw new Error("It has no score");
  const extra = (lastRound: (string | null)[], more = {}) => runScoreExtra({ ...score, lastRound, ...more }, asked);
  expect(extra(["4", " 7 "])).toBe(11);
  expect(extra(["4", null])).toBe(4);
  expect(extra(["4", "x"])).toBe(0);
  expect(extra(["4", "123456"])).toBe(0);
  expect(extra(["4", "7"], { lastRoundState: "full" })).toBe(0);
  // A movement that counts nothing has no tile.
  const uncounted = asked.tiles.map((tile, i) => (i === 1 ? { ...tile, count: 0 } : tile));
  expect(runScoreExtra({ ...score, lastRound: ["4", "7"] }, { ...asked, tiles: uncounted })).toBe(4);
});

it("the screens of the end lead to one another, and a duration can be typed", () => {
  const { progress } = begin(wod()).toTheEnd();
  expect(runToSummary(progress).screen).toBe("end");
  expect(runToScores(runToSummary(progress)).screen).toBe("score");
  expect(runToDuration(progress).screen).toBe("duration");
  expect(runTypeDuration(progress, 55)).toMatchObject({ screen: "end", durationMinutes: 55 });
  expect(runTypeDuration(progress, null)).toMatchObject({ screen: "end", durationMinutes: null });
});

it("the minutes of a run are rounded, from 1 to a day", () => {
  const { progress } = begin(freeForm("Mobilité"));
  const minutes = (seconds: number) => runMinutes(progress, START + seconds * 1000);
  expect([29, 30, 90, 1440 * 60 + 29, 1440 * 60 + 30].map(minutes)).toEqual([null, 1, 2, 1440, null]);
  expect(runMinutes({ ...progress, startedAt: null }, START)).toBeNull();
});

it("the rests between parts and between Force sets are not steps of the session", () => {
  const run = begin(attempts(), rest(75), superset(1)).toTheEnd();
  const kinds = runSteps(run.plan, run.progress, 0).map((s) => s.kind);
  expect(kinds.filter((kind) => kind === "rest")).toHaveLength(5);
  expect(results(run).map((r) => r.step)).toEqual([0, 1, 2, 3, 4, 5, 6]);
});

// --- The time of the whole run ---

it("the gauge counts the planned seconds, those of the timer included", () => {
  const run = begin(superset());
  const gauge = () => runGauge(run.plan, run.progress, run.now);
  // Two rounds of 45 s and 30 s, and the rest between them.
  expect(gauge()).toEqual({ spent: 0, total: 240, endsAt: START + 240_000 });
  run.to(2);
  expect(gauge()).toMatchObject({ spent: 75 });
  run.wait(40);
  expect(gauge()).toEqual({ spent: 115, total: 240, endsAt: run.now + 125_000 });
  // A rest made longer does not go back.
  run.do((_, progress, now) => runMore(progress, now)).do((_, progress, now) => runMore(progress, now));
  run.do((_, progress, now) => runMore(progress, now));
  expect(gauge()).toMatchObject({ spent: 75 });
});

it("a hold held longer counts what was planned, and a countdown nothing", () => {
  const run = begin(accessory([line("Farmer carry", [null])]));
  run.main();
  expect(runGauge(run.plan, run.progress, run.now + 2000)).toMatchObject({ spent: 0 });
  run.wait(3);
  expect(runGauge(run.plan, run.progress, run.now + 20_000)).toMatchObject({ spent: 20 });
  expect(runGauge(run.plan, run.progress, run.now + 40_000)).toMatchObject({ spent: 30, total: 30 });
});

it("a search has no end until it is over, a lift ended early costs less, and words cost nothing", () => {
  const run = begin(search());
  expect(runGauge(run.plan, run.progress, run.now)).toMatchObject({ total: null, endsAt: null });
  run.to(2).do(runStopSearch);
  expect(runGauge(run.plan, run.progress, run.now)?.total).toBeGreaterThan(0);

  const lift = begin(attempts());
  const total = () => runGauge(lift.plan, lift.progress, lift.now)?.total ?? 0;
  const planned = total();
  lift.to(4).do(runFail).do(runEndLift);
  expect(total()).toBeLessThan(planned);

  const words = begin(freeForm("Mobilité"));
  expect(runGauge(words.plan, words.progress, words.now)).toBeNull();
});

// --- After the app was stopped (#1121) ---

/** The app opens again `seconds` later. */
const resumed = (run: Runner, seconds: number) => {
  run.now += seconds * 1000;
  const { progress, stopped } = runResume(run.plan, run.progress, run.now);
  run.progress = progress;
  return stopped;
};

it("a rest goes on while the app is stopped, or is over, and the hold after it waits", () => {
  const run = begin(
    accessory([line("Pendlay row", [12]), restLine(90), line("Plank", [null], [quantity("second", 30)])]),
  );
  expect(resumed(run, 60)).toBeNull();
  run.main();
  expect(resumed(run, 30)).toEqual({ what: "restGoesOn", name: null });
  expect(runTimerText(run.plan, run.progress, run.now)).toBe("1:00");
  expect(resumed(run, 3600)).toEqual({ what: "restOver", name: null });
  expect(run.current.step.kind).toBe("timed");
  expect(run.part.endsAt).toBeNull();
  // It starts with its countdown, as any other.
  run.main();
  expect(resumed(run, 3600)).toEqual({ what: "countdownOver", name: null });
  expect([run.current.step.kind, run.part.endsAt]).toEqual(["timed", null]);
});

it("a hold goes on while the app is stopped, or counts as done, and the rest after it waits in full", () => {
  const run = begin(superset()).to(1);
  run.main();
  run.wait(3);
  expect(resumed(run, 10)).toEqual({ what: "effortGoesOn", name: "Plank" });
  expect(resumed(run, 3600)).toEqual({ what: "effortOver", name: "Plank" });
  expect(run.current.step.kind).toBe("rest");
  expect(runTimerText(run.plan, run.progress, run.now + 60_000)).toBe("1:30");
  expect(resumed(run, 3600)).toBeNull();
  expect(results(run).at(-1)).toMatchObject({ step: 1 });
});

it("a clock that is set back moves the timer and the start with it", () => {
  const run = begin(superset()).to(2);
  const moved = runMoveClock(run.progress, -3_600_000);
  expect(runTimerText(run.plan, moved, run.now - 3_600_000)).toBe(runTimerText(run.plan, run.progress, run.now));
  expect(moved.startedAt).toBe(START - 3_600_000);
  const still = runBegin(run.plan, new Runner(run.plan).progress, START);
  expect(runTimer(run.plan, runMoveClock(still, 1000))).toBeNull();
});
