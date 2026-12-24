import { expect, it } from "vitest";
import { runPause } from "../../src/rules/run-progress";
import { runCatchUp, runTimeline } from "../../src/rules/run-timeline";
import { amrap, emom, freeForm, line, set, strength } from "../comparison/made-up";
import { Runner, runOf, superset } from "./runs";

const burpees = [line("Burpee", [10])];
/** Its steps, each with its seconds from now. */
const steps = ({ plan, progress, now }: Runner) =>
  runTimeline(plan, progress, now).map(({ at, progress: { screen, part, parts } }) => [
    (at - now) / 1000,
    screen === "step" ? `${part}.${parts[part]?.step}` : screen,
  ]);

it("what a run does by itself stops at what waits for the athlete", () => {
  const run = Runner.begin(runOf([superset(2)]));
  expect(steps(run)).toEqual([[0, "0.0"]]);
  run.main();
  run.main();
  // The countdown, the hold, the rest, then the row.
  expect(steps(run)).toEqual([
    [0, "0.1"],
    [3, "0.1"],
    [33, "0.2"],
    [123, "0.3"],
  ]);
});

it("the end of a WOD leads to the rest before the next part, or to its score", () => {
  const run = Runner.begin(runOf([emom(60, 4, burpees), freeForm("Mobilité")]));
  run.main();
  run.wait(3);
  run.wait(70);
  expect(steps(run)).toEqual([
    [0, "0.0"],
    [170, "0.1"],
    [290, "1.0"],
  ]);
  const last = Runner.begin(runOf([amrap(600, burpees)]));
  last.main();
  expect(steps(last)).toEqual([
    [0, "0.0"],
    [3, "0.0"],
    [603, "score"],
  ]);
});

it("a paused run waits", () => {
  const run = Runner.begin(
    runOf([strength([set("Back squat", 5, 85), set("Back squat", 5, 85)]), freeForm("Mobilité")]),
  );
  run.to(1);
  run.main();
  run.wait(48);
  expect(steps(run)).toHaveLength(2);
  run.do((_, progress, now) => runPause(progress, now));
  expect(steps(run)).toHaveLength(1);
  expect(runCatchUp(run.plan, run.progress, run.now + 3_600_000)).toBe(run.progress);
});

it("the app that wakes up late is where one that looked at each instant is", () => {
  const plan = runOf([superset(2)]);
  const run = Runner.begin(plan);
  run.main();
  run.main();
  const { progress, now } = run;
  for (const seconds of [0, 2, 3, 20, 33, 100, 123, 3_600]) {
    const awake = Runner.begin(plan);
    awake.progress = progress;
    awake.now = now;
    for (let i = 0; i < seconds; i++) awake.wait(1);
    expect(runCatchUp(plan, progress, now + seconds * 1000), `${seconds} s`).toEqual(awake.progress);
  }
});
