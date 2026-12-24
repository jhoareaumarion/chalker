import { expect, it } from "vitest";
import {
  type RunProgress,
  runGauge,
  runHome,
  runOpen,
  runPause,
  runRestore,
  runResults,
  runResume,
  runScoreTime,
  runTimer,
  runTimerSound,
  runToScores,
  runTypeScore,
  runUndo,
} from "../../src/rules/run-progress";
import { runInterval, runStepView, runTimerText } from "../../src/rules/run-screen";
import type { SessionPart } from "../../src/rules/session";
import { wodClockAt, wodClockLine, wodClockOf, wodClockScore, wodClockShown } from "../../src/rules/wod-clock";
import { amrap, emom, forTime, freeForm, line, restLine } from "../comparison/made-up";
import { runWords } from "./run-words";
import { Runner, runOf } from "./runs";

// The clock of a WOD, which the site has not (#1115, decision A).

const burpees = [line("Burpee", [10])];
const lasting = (seconds: number | null) => line("Burpee", [10], [], { intervalSeconds: seconds });

/** A run whose first part has its clock running from now. */
const launched = (...parts: SessionPart[]) => {
  const run = Runner.begin(runOf(parts));
  run.main();
  run.wait(3);
  return run;
};
const pause = (_: unknown, progress: RunProgress, now: number) => runPause(progress, now);
const open = (part: number) => (plan: Runner["plan"], progress: RunProgress, now: number) =>
  runOpen(plan, progress, part, now);
const shown = ({ plan, progress, now }: Runner) => runTimerText(plan, progress, now);
const interval = ({ plan, progress, now }: Runner) => {
  const place = runInterval(plan, progress, now);
  return place && `${place.what} ${place.at}/${place.of}`;
};
const time = ({ progress }: Runner, position = 0) => {
  const { outcome, timeMinutes, timeSeconds } = progress.scores[position] ?? {};
  return [outcome, timeMinutes, timeSeconds];
};

it("an AMRAP counts its duration down, one done several times each time in turn", () => {
  expect(wodClockOf(amrap(840, burpees))).toEqual({ seconds: 840, counts: "down", intervals: null, isOpen: false });
  expect(wodClockOf(amrap(300, burpees, { times: 3 }))).toMatchObject({ seconds: 900, intervals: [300, 300, 300] });
});

it("a For Time counts up to its cap, or as long as a time can be", () => {
  expect(wodClockOf(forTime(720, burpees))).toEqual({ seconds: 720, counts: "up", intervals: null, isOpen: false });
  expect(wodClockOf(forTime(720, burpees, { times: 2 })).seconds).toBe(1440);
  expect(wodClockOf(forTime(null, burpees))).toMatchObject({ seconds: 35_999, isOpen: true });
});

it("an EMOM has its intervals, those of its movements when they are done in turn", () => {
  const of = (part: Parameters<typeof wodClockOf>[0]) => wodClockOf(part).intervals;
  expect(of(emom(90, 3, burpees))).toEqual([90, 90, 90]);
  expect(of(emom(60, 1, [], { description: "5 burpees" }))).toEqual([60]);
  expect(of(emom(60, 2, burpees, { times: 2 }))).toEqual([60, 60, 60, 60]);
  // A last one longer, then one cut short by the total, and a rest that takes its turn.
  expect(of(emom(60, 4, [lasting(60), lasting(60), lasting(120)]))).toEqual([60, 60, 120]);
  expect(of(emom(60, 5, [lasting(60), lasting(120)]))).toEqual([60, 120, 60, 60]);
  expect(of(emom(60, 2, [lasting(40), restLine(20)]))).toEqual([40, 20, 40, 20]);
  expect(of(emom(60, 3, [lasting(60), lasting(null)]))).toEqual([60, 60, 60]);
});

it("an interval starts at the second the one before it ends, and the last one ends at 0", () => {
  const clock = wodClockOf(emom(60, 4, [lasting(60), lasting(60), lasting(120)]));
  const at = [240, 239, 181, 180, 121, 120, 1, 0].map((left) => wodClockAt(clock, left));
  expect(at.map((place) => [place.interval, place.left])).toEqual([
    [1, 60],
    [1, 59],
    [1, 1],
    [2, 60],
    [2, 1],
    [3, 120],
    [3, 1],
    [3, 0],
  ]);
  expect(wodClockShown(wodClockOf(forTime(720, burpees)), 720)).toBe(0);
  expect(wodClockShown(wodClockOf(forTime(720, burpees)), 0)).toBe(720);
});

it("the clock says the time of a For Time or its cap, never a time that the score cannot hold", () => {
  const capped = forTime(720, burpees);
  const finished = (timeMinutes: string, timeSeconds: string) => ({ outcome: "finished", timeMinutes, timeSeconds });
  expect(wodClockScore(capped, 402)).toEqual(finished("6", "42"));
  expect(wodClockScore(capped, 719)).toEqual(finished("11", "59"));
  expect(wodClockScore(capped, 720)).toEqual({ outcome: "capped", timeMinutes: "", timeSeconds: "" });
  expect(wodClockScore(capped, 0)).toEqual(finished("", ""));
  expect(wodClockScore(forTime(null, burpees), 35_999)).toEqual(finished("599", "59"));
  const twice = forTime(720, burpees, { times: 2 });
  expect(wodClockScore(twice, 720)).toEqual(finished("12", "0"));
  expect(wodClockScore(twice, 721)).toEqual(finished("", ""));
  expect(wodClockScore(twice, 1440).outcome).toBe("capped");
  expect(wodClockScore(amrap(720, burpees), 720)).toEqual({});
});

it("the clock is launched, counts down, runs and leads to the score at its last second", () => {
  const run = Runner.begin(runOf([amrap(840, burpees)]));
  expect([shown(run), run.wait(1000)]).toEqual(["14:00", false]);
  expect(run.main()).toBe(false);
  expect([shown(run), run.part.preparing]).toEqual(["3", true]);
  // Seen 0.4 s late, the clock has run since the end of its countdown.
  expect(run.wait(3.4)).toBe(true);
  expect(run.part.endsAt).toBe(run.now - 400 + 840_000);
  run.wait(287.6);
  expect(shown(run)).toBe("9:12");
  expect(run.wait(551.9)).toBe(false);
  expect(shown(run)).toBe("0:01");
  expect(run.wait(0.1)).toBe(true);
  expect(run.progress.screen).toBe("score");
  expect(runResults(run.plan, run.progress)).toMatchObject([{ step: 0, seconds: null, reps: null }]);
});

it("the countdown can be cut short, or paused", () => {
  const run = Runner.begin(runOf([forTime(600, burpees)]));
  run.main();
  run.wait(1);
  run.do(pause);
  expect([run.wait(60), shown(run), run.part.preparing]).toEqual([false, "2", true]);
  expect(run.main()).toBe(true);
  expect([shown(run), run.part.paused]).toEqual(["0:00", false]);
});

it("a For Time notes its time to the second, its pauses taken out", () => {
  const run = launched(forTime(720, burpees));
  run.wait(100.7);
  run.do(pause);
  expect([run.wait(500), shown(run)]).toEqual([false, "1:40"]);
  run.do(pause);
  run.wait(100.7);
  run.do(pause).do(pause);
  run.wait(200.6);
  // 402.0 s: three pauses lose nothing.
  expect(shown(run)).toBe("6:42");
  run.main();
  expect(run.progress.screen).toBe("score");
  expect(time(run)).toEqual(["finished", "6", "42"]);
});

it("at the cap the score is the cap, and a second before it is a time", () => {
  const capped = launched(forTime(720, burpees));
  capped.wait(720);
  expect(capped.progress.screen).toBe("score");
  expect(time(capped)).toEqual(["capped", "", ""]);
  const finished = launched(forTime(720, burpees));
  finished.wait(719.9);
  finished.main();
  expect(time(finished)).toEqual(["finished", "11", "59"]);
});

it("the phone locked for minutes shows the right interval at once", () => {
  const run = launched(emom(60, 10, burpees));
  expect([interval(run), shown(run)]).toEqual(["interval 1/10", "1:00"]);
  run.wait(202);
  expect([interval(run), shown(run)]).toEqual(["interval 4/10", "0:38"]);
  const several = launched(amrap(300, burpees, { times: 2 }));
  several.wait(300);
  expect([interval(several), shown(several)]).toEqual(["round 2/2", "5:00"]);
  expect(interval(launched(amrap(300, burpees)))).toBeNull();
});

it("each interval sounds as a timer, its start included, and a For Time without a cap is silent", () => {
  const run = launched(emom(60, 2, burpees));
  const timer = runTimer(run.plan, run.progress);
  if (!timer) throw new Error("The clock does not run");
  expect(timer.endsAt).toBe(run.now + 120_000);
  const heard = [120, 119, 70, 63, 62, 61, 60, 59, 10, 3, 0].map((left) => runTimerSound(timer, left));
  expect(heard).toEqual([null, null, "warn", "count", "count", "count", "go", null, "warn", "count", "go"]);
  const open = launched(forTime(null, burpees));
  const silent = runTimer(open.plan, open.progress);
  expect([35_999, 10, 1].map((left) => silent && runTimerSound(silent, left))).toEqual([null, null, null]);
});

it("a WOD left for another part or for the parts is paused where it was", () => {
  const run = launched(amrap(600, burpees), freeForm("Mobilité"));
  run.wait(60);
  run.do(open(1));
  run.wait(300);
  run.do(open(0));
  expect([shown(run), run.part.paused]).toEqual(["9:00", true]);
  run.do(pause);
  run.wait(60);
  run.do((_, progress, now) => runHome(progress, now));
  run.wait(300);
  run.do(open(0));
  expect(shown(run)).toBe("8:00");
});

it("a WOD said done too soon goes on from there, undone or opened again", () => {
  const early = (rest: number) => {
    const run = launched(forTime(600, burpees), freeForm("Mobilité"));
    run.wait(90);
    run.main();
    run.wait(rest);
    return run;
  };
  for (const run of [early(5).do(runUndo), early(120).do(open(0))]) {
    expect([shown(run), run.part.paused]).toEqual(["1:30", true]);
    run.do(pause);
    run.wait(30);
    // It is not done any more.
    run.do((_, progress, now) => runHome(progress, now));
    expect(run.part.step).toBe(0);
    run.do(open(0)).main();
    expect(time(run)).toEqual(["finished", "2", "0"]);
  }
  const left = early(120)
    .do(open(0))
    .do((_, progress, now) => runHome(progress, now));
  expect(left.progress.parts[0]?.step).toBe(left.progress.parts[0]?.steps.length);
});

it("a WOD whose clock ran out can be opened again, and leads back to the score that was corrected", () => {
  const run = launched(forTime(600, burpees));
  run.wait(600);
  run.do((_, progress) => runTypeScore(progress, 0, { outcome: "finished", ...runScoreTime("9:58") }));
  run.do(open(0));
  expect(run.wait(60)).toBe(false);
  expect(runStepView(runWords, run.plan, run.progress)).toMatchObject({
    phase: "Terminée",
    clock: null,
    main: { text: "Terminé" },
  });
  run.main();
  expect(run.progress.screen).toBe("score");
  expect(time(run)).toEqual(["finished", "9", "58"]);
});

it("a WOD done again after its clock ran out is timed anew", () => {
  const run = launched(forTime(600, burpees), freeForm("Mobilité"));
  run.wait(600);
  run.do(runUndo);
  expect(run.part).toMatchObject({ step: 0, leftSeconds: null });
  run.main();
  run.wait(3);
  run.wait(60);
  run.main();
  expect(time(run)).toEqual(["finished", "1", "0"]);
});

it("the app stopped during a WOD finds it at the right time, or over with the next rest waiting", () => {
  const run = launched(amrap(600, burpees), freeForm("Mobilité"));
  const { plan, progress, now } = run;
  const goesOn = runResume(plan, progress, now + 599_000);
  expect(goesOn).toEqual({ progress, stopped: { what: "wodGoesOn", name: "amrap" } });
  const over = runResume(plan, progress, now + 600_000);
  expect(over.stopped).toEqual({ what: "wodOver", name: "amrap" });
  expect(over.progress.parts[0]).toMatchObject({ step: 1, paused: true, leftSeconds: 120, endsAt: null });
  const capped = launched(forTime(600, burpees));
  const score = runResume(capped.plan, capped.progress, capped.now + 3_600_000);
  expect([score.progress.screen, score.progress.scores[0]?.outcome]).toEqual(["score", "capped"]);
});

it("the phone locked during the countdown does not hold the WOD back; the app stopped then does", () => {
  const run = Runner.begin(runOf([amrap(600, burpees)]));
  run.main();
  const { plan, progress, now } = run;
  const asleep = runResume(plan, progress, now + 63_000, true);
  expect(asleep.stopped).toEqual({ what: "wodGoesOn", name: "amrap" });
  expect(runTimerText(plan, asleep.progress, now + 63_000)).toBe("9:00");
  expect(runResume(plan, progress, now + 700_000, true)).toMatchObject({
    progress: { screen: "score" },
    stopped: { what: "wodOver" },
  });
  const stopped = runResume(plan, progress, now + 63_000);
  expect(stopped.stopped?.what).toBe("countdownOver");
  expect(stopped.progress.parts[0]).toMatchObject({ step: 0, leftSeconds: null, endsAt: null });
});

it("the gauge follows the clock, and a For Time without a cap has no planned time", () => {
  const run = launched(amrap(600, burpees), freeForm("Mobilité"));
  run.wait(60);
  expect(runGauge(run.plan, run.progress, run.now)).toMatchObject({ spent: 60, total: 720 });
  const open = launched(forTime(null, burpees), freeForm("Mobilité"));
  open.wait(300);
  expect(runGauge(open.plan, open.progress, open.now)).toMatchObject({ spent: 0, total: 120 });
});

it("a progress kept before the clocks is still read", () => {
  const run = launched(forTime(600, burpees), freeForm("Mobilité"));
  const { progress } = run.toTheEnd();
  const before = structuredClone(progress) as unknown as { parts: { steps: { clockSeconds?: unknown }[] }[] };
  for (const part of before.parts) for (const step of part.steps) delete step.clockSeconds;
  run.progress = runToScores(runRestore(run.plan, before as unknown as RunProgress));
  run.do(open(0));
  expect(run.part).toMatchObject({ step: 0, leftSeconds: null, reopened: true });
  expect(shown(run)).toBe("0:00");
});

it("an interval of an EMOM done in turn has its line, its rests too, and starts again each time the part does", () => {
  const minute = { intervalSeconds: 60 };
  // 4 min: a minute of burpees, 30 s of rest, and the last burpees cut to their minute.
  const inTurn = emom(60, 4, [line("Burpee", [10], [], minute), restLine(30)], { times: 2 });
  const clock = wodClockOf(inTurn as Parameters<typeof wodClockOf>[0]);
  expect(clock.intervals).toEqual([60, 30, 60, 30, 60, 60, 30, 60, 30, 60]);
  const lines = clock.intervals?.map((_, i) => wodClockLine(inTurn as Parameters<typeof wodClockLine>[0], i + 1));
  expect(lines).toEqual([0, 1, 0, 1, 0, 0, 1, 0, 1, 0]);
  expect(wodClockLine(emom(60, 4, burpees) as Parameters<typeof wodClockLine>[0], 2)).toBeNull();
});
